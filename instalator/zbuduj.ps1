# Buduje wydanie\ClipEx-<wersja>-instalator.exe. Wymaga .NET 10 SDK.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$work = Join-Path ([IO.Path]::GetTempPath()) ("clipex-" + [guid]::NewGuid().ToString('N'))
$version = ([xml](Get-Content "$root\src\ClipEx.csproj" -Raw)).Project.PropertyGroup.Version | Where-Object { $_ }
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = 'System.dll','System.Core.dll','System.Xaml.dll','WPF\WindowsBase.dll','WPF\PresentationCore.dll','WPF\PresentationFramework.dll','System.Windows.Forms.dll','System.IO.Compression.dll','System.IO.Compression.FileSystem.dll','Microsoft.CSharp.dll' | ForEach-Object { "/r:$(Split-Path $csc)\$_" }
$common = @('/nologo','/target:winexe','/platform:x64','/optimize+','/codepage:65001',"/win32icon:$root\src\clipex.ico","/win32manifest:$PSScriptRoot\instalator.manifest","/resource:$PSScriptRoot\Okno.xaml,Okno.xaml","/resource:$root\src\clipex.ico,clipex.ico") + $refs
if (-not (Select-String -Path "$PSScriptRoot\Instalator.cs" -SimpleMatch "Version = `"$version`"" -Quiet)) { throw "Wersja w Instalator.cs różni się od $version." }

# Prosta zamiana instrukcji na HTML: nagłówki, tabele, listy, akapity, pogrubienie i kod.
function ConvertTo-Html5([string]$file, [string]$lang) {
    function Inline($t) {
        $t = [Net.WebUtility]::HtmlEncode($t)
        $t = $t -replace '`([^`]+)`', '<code>$1</code>'
        $t -replace '\*\*([^*]+)\*\*', '<strong>$1</strong>'
    }
    $html = New-Object Text.StringBuilder; $mode = ''; $title = ''
    foreach ($l in [IO.File]::ReadAllLines($file) + '') {
        $next = if ($l -match '^\|') { 'table' } elseif ($l -match '^- ') { 'ul' } else { '' }
        if ($mode -and $mode -ne $next) { [void]$html.AppendLine("</$mode>") }
        $head = $mode -ne $next -and $next -eq 'table'
        if ($next -and $mode -ne $next) { [void]$html.AppendLine("<$next>") }
        $mode = $next
        if ($l -match '^\|[-|]+$') { continue }
        elseif ($next -eq 'table') { $c = if ($head) { 'th' } else { 'td' }; [void]$html.AppendLine('<tr>' + (($l.Trim('|') -split '\|' | ForEach-Object { "<$c>$(Inline $_.Trim())</$c>" }) -join '') + '</tr>') }
        elseif ($next -eq 'ul') { [void]$html.AppendLine("<li>$(Inline $l.Substring(2))</li>") }
        elseif ($l -match '^(#+) (.+)$') { $n = $Matches[1].Length; $x = Inline $Matches[2]; if ($n -eq 1) { $title = $x }; [void]$html.AppendLine("<h$n>$x</h$n>") }
        elseif ($l) { [void]$html.AppendLine("<p>$(Inline $l)</p>") }
    }
    $css = ':root{color-scheme:light dark}body{font:16px/1.6 "Segoe UI",sans-serif;max-width:760px;margin:40px auto;padding:0 20px}h1,h2{line-height:1.25}h2{margin-top:2em}table{border-collapse:collapse;width:100%}th,td{text-align:left;vertical-align:top;padding:7px 12px 7px 0;border-bottom:1px solid #8885}code{font:.92em "Cascadia Mono",Consolas,monospace;background:#8882;padding:1px 5px;border-radius:4px}'
    "<!DOCTYPE html>`n<html lang=`"$lang`"><head><meta charset=`"utf-8`"><meta name=`"viewport`" content=`"width=device-width`"><title>$title</title><style>$css</style></head><body>`n$html</body></html>"
}

try {
    # Bez PublishSingleFile: taka wersja zawieszała się przy starcie.
    dotnet publish "$root\src" -c Release -r win-x64 --self-contained true -p:DebugType=none -o "$work\app" -v q --nologo
    if ($LASTEXITCODE) { throw 'Kompilacja programu nie powiodła się.' }
    [IO.File]::WriteAllText("$root\docs\instrukcja.html", (ConvertTo-Html5 "$root\docs\instrukcja.md" 'pl'), (New-Object Text.UTF8Encoding $false))
    [IO.File]::WriteAllText("$work\app\Manual.html", (ConvertTo-Html5 "$root\docs\manual.en.md" 'en'), (New-Object Text.UTF8Encoding $false))
    Copy-Item "$root\LICENCJA.txt","$root\LICENSE.en.txt","$root\CHANGELOG.md" "$work\app"
    Copy-Item "$root\docs\instrukcja.html" "$work\app\Instrukcja.html"
    $packs = if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { "$env:USERPROFILE\.nuget\packages" }
    $pack = Get-ChildItem "$packs\microsoft.netcore.app.runtime.win-x64" -Directory | Sort-Object { [version]$_.Name } | Select-Object -Last 1
    Copy-Item "$($pack.FullName)\LICENSE.TXT" "$work\app\NET-LICENSE.txt"
    Copy-Item "$($pack.FullName)\THIRD-PARTY-NOTICES.TXT" "$work\app\NET-THIRD-PARTY-NOTICES.txt"
    & $csc $common "/out:$work\app\Odinstaluj.exe" "$PSScriptRoot\Instalator.cs" "$PSScriptRoot\Okno.cs"
    if ($LASTEXITCODE) { throw 'Kompilacja deinstalatora nie powiodła się.' }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::CreateFromDirectory("$work\app", "$work\paczka.zip")
    New-Item -ItemType Directory -Force "$root\wydanie" | Out-Null
    $out = "$root\wydanie\ClipEx-$version-instalator.exe"
    & $csc $common "/resource:$work\paczka.zip,paczka.zip" "/resource:$root\LICENCJA.txt,LICENCJA.txt" "/resource:$root\LICENSE.en.txt,LICENSE.en.txt" "/out:$out" "$PSScriptRoot\Instalator.cs" "$PSScriptRoot\Okno.cs"
    if ($LASTEXITCODE) { throw 'Kompilacja instalatora nie powiodła się.' }
    "{0}  {1:N1} MB  SHA256 {2}" -f $out, ((Get-Item $out).Length / 1MB), (Get-FileHash $out).Hash
}
finally { if (Test-Path $work) { Remove-Item $work -Recurse -Force } }
