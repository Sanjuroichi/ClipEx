using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using WinForms = System.Windows.Forms;

namespace ClipEx;

public partial class App : Application
{
    Mutex? _mutex;
    EventWaitHandle? _signal, _quit;
    HwndSource _hwnd = null!;
    WinForms.NotifyIcon _tray = null!;
    WinForms.ToolStripMenuItem _pauseItem = null!;
    PopupWindow _popup = null!;
    SettingsWindow? _settingsWindow;
    string _dir = "";

    public static new App Current => (App)Application.Current;
    public Settings Settings { get; private set; } = new();
    public HistoryStore Store { get; private set; } = null!;
    public ClipboardService Clip { get; private set; } = null!;
    public Hotkeys Hotkeys { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        int i = Array.IndexOf(e.Args, "--dane");
        _dir = i >= 0 && i + 1 < e.Args.Length ? Path.GetFullPath(e.Args[i + 1])
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ClipEx");
        int from = Array.IndexOf(e.Args, "--przenies-z");
        MoveOldData(from >= 0 && from + 1 < e.Args.Length ? Path.GetFullPath(e.Args[from + 1])
            : i < 0 ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Klipo") : null);
        Directory.CreateDirectory(_dir);

        // Jedna kopia na folder danych; drugie uruchomienie tylko otwiera okno historii w pierwszej.
        var name = "ClipEx-" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(_dir.ToLowerInvariant())))[..16];
        _mutex = new Mutex(true, name, out bool first);
        _signal = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-pokaz");
        _quit = new EventWaitHandle(false, EventResetMode.AutoReset, name + "-zamknij");
        if (e.Args.Contains("--zamknij")) { if (!first) _quit.Set(); Shutdown(); return; } // używa tego instalator
        if (!first) { Native.AllowSetForegroundWindow(-1); _signal.Set(); Shutdown(); return; }

        DispatcherUnhandledException += (_, x) => { Log(x.Exception); x.Handled = true; };
        SessionEnding += (_, _) => Store.SaveNow();

        Settings = Settings.Load(SettingsFile);
        Lang.Apply(Settings.Language);
        Store = new HistoryStore(_dir, Settings.HistoryLimit, Settings.SaveHistory);
        Clip = new ClipboardService(Store, () => Settings);
        Theme.Apply(Settings.Theme);

        _hwnd = new HwndSource(new HwndSourceParameters("ClipEx.Komunikaty") { Width = 0, Height = 0, WindowStyle = 0 });
        _hwnd.AddHook(WndProc);
        Native.AddClipboardFormatListener(_hwnd.Handle);
        Hotkeys = new Hotkeys(_hwnd.Handle);

        _popup = new PopupWindow();
        new WindowInteropHelper(_popup).EnsureHandle();
        CreateTray();
        ThreadPool.RegisterWaitForSingleObject(_signal, (_, _) => Dispatcher.BeginInvoke(() => _popup.Open(false)), null, -1, false);

        ThreadPool.RegisterWaitForSingleObject(_quit, (_, _) => Dispatcher.BeginInvoke(() => Shutdown()), null, -1, true);

        var failed = RegisterHotkeys();
        if (failed.Count > 0) Notify(Lang.T("Zajęte skróty: ", "Shortcuts already in use: ") + string.Join(", ", failed) + Lang.T(". Zmień je w ustawieniach.", ". Change them in the settings."));
        else if (!File.Exists(SettingsFile)) Notify(Lang.T($"Działam w tle. Historia schowka: {Settings.HotkeyPopup}", $"Running in the background. Clipboard history: {Settings.HotkeyPopup}"));
        if (!File.Exists(SettingsFile)) Settings.Save(SettingsFile);
    }

    /// <summary>Do wersji 1.2.0 program nazywał się Klipo – przejmujemy jego historię i ustawienia.</summary>
    void MoveOldData(string? old)
    {
        if (old == null || Directory.Exists(_dir) || !Directory.Exists(old)) return;
        try { Directory.Move(old, _dir); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(Lang.T("Nie udało się przenieść historii z Klipo. Zamknij Klipo i uruchom ClipEx ponownie.\n\n", "Could not move the history from Klipo. Close Klipo and start ClipEx again.\n\n") + e.Message, "ClipEx");
            Environment.Exit(1); // bez tego powstałby pusty folder i historia nie przeniosłaby się już nigdy
        }
    }

    string SettingsFile => Path.Combine(_dir, "ustawienia.json");

    IntPtr WndProc(IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
    {
        if (msg == Native.WM_CLIPBOARDUPDATE) { Clip.OnClipboardUpdate(); handled = true; }
        else if (msg == Native.WM_HOTKEY) { Hotkeys.Fire(w.ToInt32()); handled = true; }
        return IntPtr.Zero;
    }

    public List<string> RegisterHotkeys()
    {
        Hotkeys.Clear();
        var failed = new List<string>();
        void Add(string key, Action a) { if (!Hotkeys.Register(key, a)) failed.Add(key); }
        void Toggle() { if (_popup.IsVisible) _popup.Hide(); else _popup.Open(true); }
        Add(Settings.HotkeyPopup, Toggle);
        Add(Settings.HotkeyPopup2, Toggle);
        Add(Settings.HotkeyFind, () => { _popup.Open(true); _popup.StartSearch(); });
        Add(Settings.HotkeyPrevious, () => PasteDirect(() => Store.Items.Skip(1).Take(1).ToList(), false));
        Add(Settings.HotkeyPop, () => PasteDirect(() => Store.Items.Take(1).ToList(), true));
        Add(Settings.HotkeyAll, () => PasteDirect(() => Store.Items.Where(i => i.Kind != ClipKind.Image).Reverse().ToList(), false));
        if (Settings.NumberModifiers.Length > 0)
            for (int n = 0; n < 10; n++)
            {
                int index = (n + 9) % 10; // 1 = pierwszy wpis, 0 = dziesiąty
                Add($"{Settings.NumberModifiers}+NumPad{n}", () => PasteDirect(() => Store.Items.Skip(index).Take(1).ToList(), false));
            }
        Add(Settings.HotkeyPlain, async () =>
        {
            if (await ClipboardService.CurrentTextAsync() is { Length: > 0 } t && await Clip.PutTextAsync(t)) await Native.SendPasteAsync();
        });
        Add(Settings.HotkeySearch, async () => { if (await ClipboardService.CurrentTextAsync() is { } t) SearchWeb(t); });
        Add(Settings.HotkeyUrl, async () =>
        {
            var t = await ClipboardService.CurrentTextAsync();
            if (t != null && new ClipItem { Excerpt = t, Length = t.Length }.Url is { } u) Shell(u);
            else Notify(Lang.T("W schowku nie ma adresu strony.", "There is no web address in the clipboard."));
        });
        return failed;
    }

    bool _pasting;
    /// <summary>Wkleja bez otwierania okna. Z remove działa jak stos: wkleja, usuwa i podstawia następny wpis.</summary>
    async void PasteDirect(Func<List<ClipItem>> choose, bool remove)
    {
        if (_pasting) return;
        _pasting = true;
        try
        {
            var items = choose();
            if (items.Count == 0 || !await Clip.PutAsync(items, false)) return;
            await Native.SendPasteAsync();
            if (!remove) { if (items.Count == 1) Store.MoveToTop(items); return; }
            await Task.Delay(250); // program docelowy musi zdążyć odczytać schowek
            Store.Remove(items);
            if (Store.Items.Count > 0) await Clip.PutAsync([Store.Items[0]], false);
        }
        finally { _pasting = false; }
    }

    void CreateTray()
    {
        var menu = new WinForms.ContextMenuStrip();
        menu.Items.Add(Lang.T("Pokaż historię", "Show history"), null, (_, _) => _popup.Open(false));
        menu.Items.Add(Lang.T("Nowy wpis stały…", "New pinned entry…"), null, (_, _) => EditItem(null));
        _pauseItem = new WinForms.ToolStripMenuItem(Lang.T("Wstrzymaj zapamiętywanie", "Pause recording"), null, (_, _) => TogglePause());
        menu.Items.Add(_pauseItem);
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(Lang.T("Eksportuj historię…", "Export history…"), null, (_, _) => Export());
        menu.Items.Add(Lang.T("Importuj historię…", "Import history…"), null, (_, _) => Import());
        menu.Items.Add(Lang.T("Wyczyść historię…", "Clear history…"), null, (_, _) => ClearHistory());
        menu.Items.Add(new WinForms.ToolStripSeparator());
        menu.Items.Add(Lang.T("Ustawienia…", "Settings…"), null, (_, _) => OpenSettings());
        menu.Items.Add(Lang.T("Zakończ", "Exit"), null, (_, _) => Shutdown());
        using var ico = GetResourceStream(new Uri("pack://application:,,,/clipex.ico")).Stream;
        _tray = new WinForms.NotifyIcon
        {
            Icon = new System.Drawing.Icon(ico, WinForms.SystemInformation.SmallIconSize),
            Text = "ClipEx – Clipboard Extended", ContextMenuStrip = menu, Visible = true
        };
        ShowPause();
        _tray.MouseClick += (_, a) => { if (a.Button == WinForms.MouseButtons.Left) _popup.Open(false); };
    }

    void TogglePause()
    {
        Clip.Paused = !Clip.Paused;
        ShowPause();
    }

    void ShowPause()
    {
        _pauseItem.Checked = Clip.Paused;
        _tray.Text = Clip.Paused ? Lang.T("ClipEx – wstrzymane", "ClipEx – paused") : "ClipEx – Clipboard Extended";
    }

    public void Notify(string text) => _tray.ShowBalloonTip(4000, "ClipEx", text, WinForms.ToolTipIcon.None);

    public void OpenSettings()
    {
        if (_settingsWindow != null) { _settingsWindow.Activate(); return; }
        _settingsWindow = new SettingsWindow();
        _settingsWindow.Closed += (_, _) => { _settingsWindow = null; RegisterHotkeys(); };
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    /// <summary>Zapisuje ustawienia i zwraca skróty, których nie udało się zająć.</summary>
    public List<string> ApplySettings(Settings s)
    {
        Settings = s;
        s.Save(SettingsFile);
        Store.Limit = s.HistoryLimit;
        Store.Trim();
        Store.SetPersist(s.SaveHistory);
        Theme.Apply(s.Theme);
        if (Lang.Apply(s.Language))
        {
            // Teksty okna i menu powstają przy tworzeniu, więc po zmianie języka budujemy je od nowa.
            _popup.Discard();
            _popup = new PopupWindow();
            new WindowInteropHelper(_popup).EnsureHandle();
            _tray.Dispose();
            CreateTray();
        }
        return RegisterHotkeys();
    }

    public void EditItem(ClipItem? item)
    {
        var w = new EditorWindow(item);
        w.Show();
        w.Activate();
    }

    public void ClearHistory()
    {
        if (MessageBox.Show(Lang.T("Usunąć całą historię? Wpisy stałe zostaną. Tej operacji nie można cofnąć.", "Delete the whole history? Pinned entries will stay. This cannot be undone."), "ClipEx",
            MessageBoxButton.OKCancel, MessageBoxImage.Warning, MessageBoxResult.Cancel) == MessageBoxResult.OK) Store.Clear();
    }

    void Export()
    {
        var d = new Microsoft.Win32.SaveFileDialog { Filter = Lang.T("Historia ClipEx|*.clipex", "ClipEx history|*.clipex"), FileName = Lang.T($"schowek {DateTime.Now:yyyy-MM-dd}.clipex", $"clipboard {DateTime.Now:yyyy-MM-dd}.clipex"), Title = Lang.T("Eksport (plik nie będzie zaszyfrowany)", "Export (the file will not be encrypted)") };
        if (d.ShowDialog() != true) return;
        try { Store.Export(d.FileName); Notify(Lang.T("Zapisano. Plik nie jest zaszyfrowany – przechowuj go ostrożnie.", "Saved. The file is not encrypted, so store it carefully.")); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Notify(Lang.T("Nie udało się zapisać pliku: ", "Could not save the file: ") + e.Message); }
    }

    void Import()
    {
        var d = new Microsoft.Win32.OpenFileDialog { Filter = Lang.T("Historia ClipEx|*.clipex;*.klipo", "ClipEx history|*.clipex;*.klipo") };
        if (d.ShowDialog() != true) return;
        try { Notify(Lang.T("Wczytano wpisy: ", "Entries imported: ") + Store.Import(d.FileName)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidDataException) { Notify(Lang.T("To nie jest poprawny plik historii ClipEx.", "This is not a valid ClipEx history file.")); }
    }

    public void SearchWeb(string text)
    {
        text = text.Trim();
        if (text.Length == 0) return;
        if (text.Length > 1000) text = text[..1000];
        Shell(Settings.SearchUrl.Replace("{0}", Uri.EscapeDataString(text)));
    }

    public static void Shell(string url)
    {
        // Tylko strony WWW – treść schowka nigdy nie może uruchomić programu.
        if (Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme is "http" or "https")
            Process.Start(new ProcessStartInfo(u.AbsoluteUri) { UseShellExecute = true });
    }

    void Log(Exception e)
    {
        try { File.AppendAllText(Path.Combine(_dir, "bledy.log"), $"{DateTime.Now:s} {e}\n\n"); } catch (IOException) { }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Store != null)
        {
            Store.SaveNow();
            Hotkeys.Clear();
            Native.RemoveClipboardFormatListener(_hwnd.Handle);
            _tray.Dispose();
        }
        base.OnExit(e);
    }
}
