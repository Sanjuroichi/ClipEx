// Instalator i deinstalator ClipEx. Kompilowany narzędziem wbudowanym w Windows (.NET Framework 4.8),
// więc działa bez dodatkowych składników. Ten sam kod bez dołączonej paczki to Odinstaluj.exe.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Instalator ClipEx")]
[assembly: AssemblyProduct("ClipEx")]
[assembly: AssemblyVersion("1.4.0.0")]

static class Program
{
    public const string Version = "1.4.0", ListFile = "pliki.txt";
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
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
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
                Install(dir);
                Register(dir, args.Contains("/PULPIT") || args.Contains("/DESKTOP"), args.Contains("/AUTOSTART") ? true : (bool?)null);
                return 0;
            }
            Application.Run(new SetupForm());
            return 0;
        }
        catch (Exception e)
        {
            if (silent) Console.Error.WriteLine(e.Message); else MessageBox.Show(e.Message, "ClipEx", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }

    public static string Resource(string name)
    {
        using (var r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name), Encoding.UTF8)) return r.ReadToEnd();
    }

    public static void Install(string dir)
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
            foreach (var f in files)
            {
                var path = Path.Combine(dir, f.FullName.Replace('/', '\\'));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                f.ExtractToFile(path, true);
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
        bool data = false;
        if (!silent)
            using (var f = new UninstallForm())
            {
                if (f.ShowDialog() != DialogResult.OK) return 0;
                data = f.RemoveData;
            }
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
        if (!silent) MessageBox.Show(Program.T("ClipEx został odinstalowany.", "ClipEx has been uninstalled.") + (data ? "" : Program.T("\n\nHistoria i ustawienia zostały na dysku.", "\n\nThe history and settings were kept on the disk.")), "ClipEx");
        return 0;
    }
}

class SetupForm : Form
{
    readonly CheckBox _accept = new CheckBox { Text = Program.T("&Akceptuję warunki licencji", "I &accept the licence terms"), AutoSize = true, Margin = new Padding(0, 8, 0, 8) };
    readonly CheckBox _auto = new CheckBox { Text = Program.T("&Uruchamiaj razem z Windows", "&Start with Windows"), AutoSize = true };
    readonly CheckBox _desktop = new CheckBox { Text = Program.T("&Skrót na pulpicie", "&Desktop shortcut"), AutoSize = true };
    readonly TextBox _path = new TextBox { Dock = DockStyle.Fill };
    readonly Button _browse = new Button { Text = Program.T("&Zmień…", "&Change…"), AutoSize = true };
    readonly Button _go = new Button { Text = Program.T("&Zainstaluj", "&Install"), AutoSize = true, MinimumSize = new Size(120, 32), Enabled = false };
    readonly Button _cancel = new Button { Text = Program.T("Anuluj", "Cancel"), AutoSize = true, MinimumSize = new Size(100, 32) };
    readonly Label _status = new Label { AutoSize = true, Margin = new Padding(0, 10, 0, 0) };
    bool _busy, _done;

    public SetupForm()
    {
        Text = Program.T("Instalacja ClipEx ", "ClipEx setup ") + Program.Version;
        Font = new Font("Segoe UI", 9.75f);
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(620, 580);
        MinimumSize = new Size(520, 480);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        BackColor = SystemColors.Window;

        var title = new Label { Text = "ClipEx – Clipboard Extended", Font = new Font("Segoe UI Semibold", 15f), AutoSize = true };
        var sub = new Label { Text = Program.T("Darmowy menedżer schowka, także do firmy. Instalacja tylko dla Twojego konta, bez uprawnień administratora.", "A free clipboard manager, also for work. Installs for your account only, without administrator rights."), AutoSize = true, Margin = new Padding(3, 2, 3, 10) };
        var lic = new TextBox { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Window, Text = Program.Resource(Program.LicenceFile).Replace("\r\n", "\n").Replace("\n", "\r\n"), AccessibleName = Program.T("Licencja", "Licence") };
        var pathRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, Margin = new Padding(0, 0, 0, 6) };
        pathRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100)); pathRow.ColumnStyles.Add(new ColumnStyle());
        pathRow.Controls.Add(_path); pathRow.Controls.Add(_browse);
        _path.Text = Program.DefaultDir; _path.AccessibleName = Program.T("Folder instalacji", "Installation folder"); _path.Margin = new Padding(3, 5, 3, 3);
        _auto.Checked = Program.AutostartOn;
        var buttons = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill, AutoSize = true };
        buttons.Controls.Add(_cancel); buttons.Controls.Add(_go);

        var t = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20, 16, 20, 14), ColumnCount = 1 };
        Control[] rows = { title, sub, lic, _accept, pathRow, _auto, _desktop, _status, buttons };
        foreach (var c in rows) { t.RowStyles.Add(c == lic ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize)); t.Controls.Add(c); }
        Controls.Add(t);
        CancelButton = _cancel;

        _accept.CheckedChanged += (s, e) => { _go.Enabled = _accept.Checked; };
        _cancel.Click += (s, e) => Close();
        _browse.Click += (s, e) =>
        {
            using (var d = new FolderBrowserDialog { Description = Program.T("ClipEx zostanie zainstalowany w podfolderze ClipEx.", "ClipEx will be installed in a ClipEx subfolder.") })
                if (d.ShowDialog(this) == DialogResult.OK) _path.Text = Path.Combine(d.SelectedPath, "ClipEx");
        };
        _go.Click += Go;
        FormClosing += (s, e) => { if (_busy) e.Cancel = true; };
        Shown += (s, e) => _accept.Focus();
    }

    async void Go(object sender, EventArgs e)
    {
        var dir = _path.Text.Trim();
        if (_done)
        {
            Process.Start(new ProcessStartInfo(Path.Combine(dir, "ClipEx.exe")) { WorkingDirectory = dir });
            Close();
            return;
        }
        _busy = true;
        Control[] inputs = { _go, _cancel, _accept, _path, _browse, _auto, _desktop };
        foreach (var c in inputs) c.Enabled = false;
        _status.Text = Program.T("Instaluję…", "Installing…");
        try
        {
            await Task.Run(() => Program.Install(dir));
            Program.Register(dir, _desktop.Checked, _auto.Checked);
            _done = true;
            _status.Text = Program.T("Gotowe. Historię schowka otwiera Ctrl+Shift+V.", "Done. Ctrl+Shift+V opens the clipboard history.");
            _go.Text = Program.T("&Uruchom", "&Run"); _cancel.Text = Program.T("&Zamknij", "&Close");
            _go.Enabled = _cancel.Enabled = true;
            _go.Focus();
        }
        catch (Exception x)
        {
            _status.Text = Program.T("Nie udało się zainstalować.", "Installation failed.");
            foreach (var c in inputs) c.Enabled = true;
            MessageBox.Show(this, x.Message, "ClipEx", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { _busy = false; }
    }
}

class UninstallForm : Form
{
    readonly CheckBox _data = new CheckBox { Text = Program.T("&Usuń też historię schowka, wpisy stałe i ustawienia", "&Also delete the clipboard history, pinned entries and settings"), AutoSize = true, Margin = new Padding(3, 10, 3, 14) };
    public bool RemoveData { get { return _data.Checked; } }

    public UninstallForm()
    {
        Text = Program.T("Odinstaluj ClipEx", "Uninstall ClipEx");
        Font = new Font("Segoe UI", 9.75f);
        AutoScaleMode = AutoScaleMode.Font;
        FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = SystemColors.Window;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var ok = new Button { Text = Program.T("&Odinstaluj", "&Uninstall"), AutoSize = true, MinimumSize = new Size(110, 32), DialogResult = DialogResult.OK };
        var no = new Button { Text = Program.T("Anuluj", "Cancel"), AutoSize = true, MinimumSize = new Size(100, 32), DialogResult = DialogResult.Cancel };
        var b = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight };
        b.Controls.Add(ok); b.Controls.Add(no);
        var t = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, Padding = new Padding(20) };
        t.Controls.Add(new Label { Text = Program.T("Odinstalować ClipEx z tego komputera?", "Uninstall ClipEx from this computer?"), AutoSize = true });
        t.Controls.Add(_data); t.Controls.Add(b);
        Controls.Add(t);
        CancelButton = no;
    }
}
