// Instalator i deinstalator ClipEx. Kompilowany narzędziem wbudowanym w Windows (.NET Framework 4.8),
// więc działa bez dodatkowych składników. Ten sam kod bez dołączonej paczki to Odinstaluj.exe. Okno jest w Okno.cs.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalator ClipEx")]
[assembly: AssemblyProduct("ClipEx")]
[assembly: AssemblyVersion("1.5.0.0")]
// Bez tego .NET Framework włącza zgodność ze starymi wersjami i nie skaluje okna osobno na każdym monitorze.
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

static class Program
{
    public const string Version = "1.5.0", ListFile = "pliki.txt";
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\ClipEx";
    // Poprzednia nazwa programu (do wersji 1.2.0).
    const string OldName = "Klipo", OldKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Klipo";
    static readonly string Self = Assembly.GetExecutingAssembly().Location;

    public static string DefaultDir
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(UninstallKey))
            {
                var d = k == null ? null : k.GetValue("InstallLocation") as string;
                return string.IsNullOrEmpty(d) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\ClipEx") : d;
            }
        }
    }
    static string StartLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "ClipEx.lnk"); } }
    static string DesktopLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "ClipEx.lnk"); } }
    public static bool AutostartOn { get { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && (k.GetValue("ClipEx") != null || k.GetValue(OldName) != null); } }
    static string OldDir
    {
        get
        {
            using (var k = Registry.CurrentUser.OpenSubKey(OldKey))
            {
                var d = k == null ? null : k.GetValue("InstallLocation") as string;
                return d != null && File.Exists(Path.Combine(d, "Odinstaluj.exe")) ? d.TrimEnd('\\') : null;
            }
        }
    }

    static bool _polish = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "pl";
    /// <summary>Tekst w języku Windows albo wybranym parametrem /LANG=pl lub /LANG=en.</summary>
    public static string T(string pl, string en) { return _polish ? pl : en; }
    public static string LicenceFile { get { return _polish ? "LICENCJA.txt" : "LICENSE.en.txt"; } }

    static string Arg(string[] a, string name)
    {
        var x = a.FirstOrDefault(s => s.StartsWith(name + "=", StringComparison.OrdinalIgnoreCase));
        return x == null ? null : x.Substring(name.Length + 1).Trim('"');
    }

    [STAThread]
    static int Main(string[] args)
    {
        var lang = Arg(args, "/LANG");
        if (lang != null) _polish = string.Equals(lang, "pl", StringComparison.OrdinalIgnoreCase);
        bool silent = args.Contains("/S", StringComparer.OrdinalIgnoreCase);
        try
        {
            if (Assembly.GetExecutingAssembly().GetManifestResourceInfo("paczka.zip") == null) return Uninstall(args, silent);
            if (silent)
            {
                // Tryb cichy oznacza zgodę na licencję – opisane w instrukcji.
                var dir = Arg(args, "/D") ?? DefaultDir;
                Install(dir, null);
                Register(dir, args.Contains("/PULPIT") || args.Contains("/DESKTOP"), args.Contains("/AUTOSTART") ? true : (bool?)null);
                return 0;
            }
            SetupWindow.Run(null);
            return 0;
        }
        catch (Exception e)
        {
            if (silent) Console.Error.WriteLine(e.Message); else System.Windows.MessageBox.Show(e.Message, "ClipEx", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            return 1;
        }
    }

    public static string Resource(string name)
    {
        using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name), Encoding.UTF8)) return r.ReadToEnd();
    }

    public static void Install(string dir, Action<double> progress)
    {
        dir = Path.GetFullPath(dir);
        var list = Path.Combine(dir, ListFile);
        if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any() && !File.Exists(list))
            throw new InvalidOperationException(T("Folder " + dir + " nie jest pusty i nie zawiera ClipEx. Wybierz inny.", "The folder " + dir + " is not empty and does not contain ClipEx. Choose another one."));
        var old = OldDir;
        if (old != null)
        {
            if (string.Equals(old, dir.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException(Program.T("W tym folderze jest Klipo. Wybierz inny, a Klipo zostanie usunięte automatycznie.", "This folder contains Klipo. Choose another one and Klipo will be removed automatically."));
            CloseApp(Path.Combine(old, "Klipo.exe"));
        }
        CloseApp(Path.Combine(dir, "ClipEx.exe"));
        RemoveListed(dir);
        Directory.CreateDirectory(dir);
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("paczka.zip"))
        using (var zip = new ZipArchive(s, ZipArchiveMode.Read))
        {
            var files = zip.Entries.Where(e => e.Name.Length > 0).ToList();
            // Lista powstaje najpierw: przerwaną instalację da się dokończyć lub odinstalować.
            File.WriteAllLines(list, files.Select(f => f.FullName.Replace('/', '\\')), Encoding.UTF8);
            long total = files.Sum(f => f.Length), written = 0;
            foreach (var f in files)
            {
                var path = Path.Combine(dir, f.FullName.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                f.ExtractToFile(path, true);
                written += f.Length;
                if (progress != null) progress((double)written / total);
            }
        }
    }

    public static void Register(string dir, bool desktop, bool? autostart)
    {
        dir = Path.GetFullPath(dir);
        var exe = Path.Combine(dir, "ClipEx.exe");
        if (OldDir != null)
        {
            if (autostart == null && AutostartOn) autostart = true;
            desktop |= File.Exists(Path.Combine(Path.GetDirectoryName(DesktopLink), OldName + ".lnk"));
            RemoveOld();
        }
        Shortcut(StartLink, exe);
        if (desktop) Shortcut(DesktopLink, exe);
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (autostart == true) k.SetValue("ClipEx", "\"" + exe + "\"");
            else if (autostart == false) k.DeleteValue("ClipEx", false);
        }
        using (var k = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            var un = "\"" + Path.Combine(dir, "Odinstaluj.exe") + "\"";
            k.SetValue("DisplayName", "ClipEx");
            k.SetValue("DisplayVersion", Version);
            k.SetValue("DisplayIcon", exe);
            k.SetValue("Publisher", "ClipEx");
            k.SetValue("InstallLocation", dir);
            k.SetValue("UninstallString", un);
            k.SetValue("QuietUninstallString", un + " /S");
            k.SetValue("EstimatedSize", (int)(new DirectoryInfo(dir).EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) / 1024), RegistryValueKind.DWord);
            k.SetValue("NoModify", 1, RegistryValueKind.DWord);
            k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
    }

    /// <summary>Uruchamia deinstalator Klipo. Historii nie rusza – ClipEx przejmie ją przy pierwszym starcie.</summary>
    static void RemoveOld()
    {
        Process.Start(new ProcessStartInfo(Path.Combine(OldDir, "Odinstaluj.exe"), "/S") { UseShellExecute = false }).WaitForExit(10000);
        for (int i = 0; i < 200; i++)
        {
            using (var k = Registry.CurrentUser.OpenSubKey(OldKey)) if (k == null) return;
            Thread.Sleep(100);
        }
        throw new InvalidOperationException(Program.T("ClipEx jest zainstalowany, ale nie udało się usunąć Klipo. Usuń je w Ustawieniach Windows → Aplikacje.", "ClipEx is installed, but Klipo could not be removed. Remove it in Windows Settings → Apps."));
    }

    static void Shortcut(string link, string exe)
    {
        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
        dynamic s = shell.CreateShortcut(link);
        s.TargetPath = exe;
        s.WorkingDirectory = Path.GetDirectoryName(exe);
        s.Description = Program.T("Historia schowka", "Clipboard history");
        s.Save();
    }

    static List<Process> Running(string exe)
    {
        return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)).Where(p =>
        {
            try { return string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }).ToList();
    }

    /// <summary>Prosi działający program o zamknięcie, żeby zdążył zapisać historię.</summary>
    static void CloseApp(string exe)
    {
        if (!File.Exists(exe) || Running(exe).Count == 0) return;
        Process.Start(new ProcessStartInfo(exe, "--zamknij") { UseShellExecute = false }).WaitForExit(10000);
        for (int i = 0; i < 100 && Running(exe).Count > 0; i++) Thread.Sleep(100);
        if (Running(exe).Count > 0) throw new InvalidOperationException(Path.GetFileNameWithoutExtension(exe) + Program.T(" nadal działa. Zamknij go z menu ikony przy zegarze i spróbuj ponownie.", " is still running. Close it from its tray icon menu and try again."));
    }

    /// <summary>Usuwa tylko pliki, które zapisał instalator. Cudze pliki w folderze zostają.</summary>
    static void RemoveListed(string dir)
    {
        var list = Path.Combine(dir, ListFile);
        if (!File.Exists(list)) return;
        var root = dir.TrimEnd('\\') + "\\";
        var dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var line in File.ReadAllLines(list, Encoding.UTF8))
        {
            var path = Path.GetFullPath(Path.Combine(dir, line));
            if (line.Length == 0 || !path.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
            for (int i = 0; ; i++)
            {
                try { File.Delete(path); break; }
                catch (DirectoryNotFoundException) { break; }
                catch (Exception e)
                {
                    if (!(e is IOException || e is UnauthorizedAccessException) || i >= 30) throw;
                    Thread.Sleep(100);
                }
            }
            for (var d = Path.GetDirectoryName(path); d.Length >= root.Length; d = Path.GetDirectoryName(d)) dirs.Add(d);
        }
        File.Delete(list);
        foreach (var d in dirs.OrderByDescending(d => d.Length)) if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d);
        if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
    }

    static int Uninstall(string[] args, bool silent)
    {
        var dir = Arg(args, "/Z");
        if (dir == null)
        {
            // Program nie może usunąć samego siebie, więc pracuje kopia w folderze tymczasowym.
            dir = Path.GetDirectoryName(Self);
            if (!File.Exists(Path.Combine(dir, ListFile))) throw new InvalidOperationException(Program.T("Nie znaleziono instalacji ClipEx w tym folderze.", "No ClipEx installation was found in this folder."));
            var tmp = Path.Combine(Path.GetTempPath(), "ClipEx-odinstaluj.exe");
            File.Copy(Self, tmp, true);
            Process.Start(new ProcessStartInfo(tmp, "\"/Z=" + dir + "\"" + (silent ? " /S" : "") + (_polish ? " /LANG=pl" : " /LANG=en")) { UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
            return 0;
        }
        if (silent) Remove(dir, false); else SetupWindow.Run(dir);
        return 0;
    }

    public static void Remove(string dir, bool data)
    {
        var exe = Path.Combine(dir, "ClipEx.exe");
        CloseApp(exe);
        RemoveListed(dir);
        using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            var run = k.GetValue("ClipEx") as string;
            if (run != null && string.Equals(run.Trim('"'), exe, StringComparison.OrdinalIgnoreCase)) k.DeleteValue("ClipEx");
        }
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        File.Delete(StartLink);
        File.Delete(DesktopLink);
        if (data)
        {
            var d = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipEx");
            if (Directory.Exists(d)) Directory.Delete(d, true);
        }
    }
}
