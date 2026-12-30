// Okno instalatora i deinstalatora (WPF z .NET Framework 4.8). Wygląd jest w Okno.xaml.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

class SetupWindow
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    // Te same kolory co w programie (src/Theme.cs) oraz kolory samego instalatora.
    static readonly string[] Keys = { "Bg", "Side", "Line", "Fg", "Muted", "Accent", "Sel", "Hover", "OnAccent", "AccentHover", "ErrBg", "Err" };
    static readonly string[] Light = { "#FCFDFC", "#F2F5F4", "#DCE3E1", "#17211F", "#5C6B67", "#0F7A69", "#D5EBE6", "#EBF1EF", "#FFFFFF", "#0B6557", "#FBE6E4", "#8F1D14" };
    static readonly string[] Dark = { "#1C2221", "#161B1A", "#323B39", "#EAF0EE", "#98A8A4", "#5FCBB6", "#24463F", "#273130", "#0C1F1B", "#7ADBC8", "#46211E", "#FFC2BB" };

    const double NarrowBelow = 700, LicenceMin = 130;
    readonly Window _w;
    readonly string _uninstallDir;
    readonly Button _go, _cancel;
    readonly TextBox _folder;
    readonly CheckBox _accept, _auto, _desktop;
    readonly FrameworkElement _licence;
    bool _busy, _done;

    T El<T>(string name) where T : class { return (T)_w.FindName(name); }
    void Text(string name, string text) { El<TextBlock>(name).Text = text; }
    void Show(string name, bool visible) { El<UIElement>(name).Visibility = visible ? Visibility.Visible : Visibility.Collapsed; }

    /// <param name="uninstallDir">Folder do odinstalowania albo null, gdy to instalacja.</param>
    public static void Run(string uninstallDir) { new Application().Run(new SetupWindow(uninstallDir)._w); }

    SetupWindow(string uninstallDir)
    {
        _uninstallDir = uninstallDir;
        using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Okno.xaml")) _w = (Window)XamlReader.Load(s);
        _go = El<Button>("Go"); _cancel = El<Button>("Cancel"); _folder = El<TextBox>("Folder");
        _accept = El<CheckBox>("Accept"); _auto = El<CheckBox>("Auto"); _desktop = El<CheckBox>("Desktop"); _licence = El<FrameworkElement>("Licence");
        ApplyColors();
        FillTexts();

        // Na małym ekranie albo przy dużej skali okno nie może być większe niż miejsce nad paskiem zadań.
        var area = SystemParameters.WorkArea;
        if (uninstallDir != null) { _w.Width = 720; _w.Height = 430; _w.MinHeight = 340; }
        _w.MinWidth = Math.Min(_w.MinWidth, area.Width); _w.MinHeight = Math.Min(_w.MinHeight, area.Height);
        _w.Width = Math.Min(_w.Width, area.Width); _w.Height = Math.Min(_w.Height, area.Height);

        _w.SizeChanged += (s, e) => Arrange();
        _w.LayoutUpdated += (s, e) => FitPage();
        _w.Closing += (s, e) => { if (_busy) e.Cancel = true; };
        _w.Loaded += (s, e) => { if (_uninstallDir == null) _accept.Focus(); else _cancel.Focus(); };
        RoutedEventHandler accept = (s, e) => _go.IsEnabled = _accept.IsChecked == true;
        _accept.Checked += accept; _accept.Unchecked += accept;
        _go.Click += Go;
        _cancel.Click += (s, e) => _w.Close();
        El<Button>("Browse").Click += Browse;
    }

    void ApplyColors()
    {
        bool dark = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) as int? == 0;
        for (int i = 0; i < Keys.Length; i++) _w.Resources[Keys[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString((dark ? Dark : Light)[i]));
        if (SystemParameters.HighContrast)
        {
            Brush[] system = { SystemColors.WindowBrush, SystemColors.WindowBrush, SystemColors.WindowTextBrush, SystemColors.WindowTextBrush, SystemColors.WindowTextBrush, SystemColors.HighlightBrush, SystemColors.WindowBrush, SystemColors.WindowBrush, SystemColors.HighlightTextBrush, SystemColors.HighlightBrush, SystemColors.WindowBrush, SystemColors.WindowTextBrush };
            for (int i = 0; i < Keys.Length; i++) _w.Resources[Keys[i]] = system[i];
        }
        else if (dark) _w.SourceInitialized += (s, e) => { int on = 1; DwmSetWindowAttribute(new WindowInteropHelper(_w).Handle, 20, ref on, 4); };
    }

    static void Label(CheckBox box, string text)
    {
        box.Content = new AccessText { Text = text, TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetName(box, text.Replace("_", ""));
    }

    void FillTexts()
    {
        var icon = BitmapDecoder.Create(Assembly.GetExecutingAssembly().GetManifestResourceStream("clipex.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        El<Image>("Logo").Source = El<Image>("Logo2").Source = icon.Frames.OrderBy(f => f.PixelWidth).Last();
        _w.Icon = icon.Frames.First(f => f.PixelWidth == 32);
        Text("SideSub", Program.T("Menedżer schowka dla Windows", "Clipboard manager for Windows"));
        Text("TopSub", Program.T("Menedżer schowka dla Windows", "Clipboard manager for Windows"));
        string[] features = {
            Program.T("Pamięta teksty, obrazy i pliki", "Remembers text, images and files"),
            Program.T("Wkleja z klawiatury", "Pastes from the keyboard"),
            Program.T("Szyfruje historię na dysku", "Encrypts the history on disk") };
        foreach (var f in features)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 9) };
            row.Children.Add(new TextBlock { Text = "✓", Foreground = Brushes.White, Width = 20 });
            row.Children.Add(new TextBlock { Text = f, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap });
            El<Panel>("Features").Children.Add(row);
        }
        _cancel.Content = Program.T("_Anuluj", "_Cancel");

        if (_uninstallDir != null)
        {
            _w.Title = Program.T("Odinstaluj ClipEx", "Uninstall ClipEx");
            Text("Head", Program.T("Odinstalować ClipEx?", "Uninstall ClipEx?"));
            Text("Sub", Program.T("Program zostanie usunięty z Twojego konta. Historia i ustawienia zostaną na dysku, jeśli nie zaznaczysz ich poniżej.", "The program will be removed from your account. Your history and settings stay on the disk unless you select them below."));
            Label(_accept, Program.T("_Usuń też historię schowka, wpisy stałe i ustawienia", "_Also delete the clipboard history, pinned entries and settings"));
            _go.Content = Program.T("_Odinstaluj", "_Uninstall");
            _go.IsDefault = false;
            Show("Licence", false); Show("Options", false); Show("Features", false);
            return;
        }
        _w.Title = Program.T("Instalacja ClipEx ", "ClipEx setup ") + Program.Version;
        Text("Head", Program.T("Zainstaluj ClipEx ", "Install ClipEx ") + Program.Version);
        Text("Sub", Program.T("Darmowy, także w firmie. Instaluje się tylko na Twoim koncie, bez uprawnień administratora.", "Free, also at work. Installs for your account only, without administrator rights."));
        // Plik licencji ma stałe łamanie wierszy. Tutaj tekst sam dopasowuje się do szerokości okna.
        var licence = Regex.Replace(Program.Resource(Program.LicenceFile).Replace("\r", "").Trim(), @"(?<!\n)\n(?!\n) *", " ");
        Text("LicenceText", licence);
        AutomationProperties.SetName(El<UIElement>("LicenceScroll"), Program.T("Licencja", "Licence"));
        Label(_accept, Program.T("_Akceptuję warunki licencji", "I _accept the licence terms"));
        Text("PathLabel", Program.T("Folder instalacji", "Installation folder"));
        AutomationProperties.SetName(_folder, Program.T("Folder instalacji", "Installation folder"));
        _folder.Text = Program.DefaultDir;
        El<Button>("Browse").Content = Program.T("Z_mień…", "C_hange…");
        Label(_auto, Program.T("_Uruchamiaj razem z Windows", "_Start with Windows"));
        Label(_desktop, Program.T("_Skrót na pulpicie", "_Desktop shortcut"));
        _auto.IsChecked = Program.AutostartOn;
        _go.Content = Program.T("_Zainstaluj", "_Install");
        _go.IsEnabled = false;
    }

    /// <summary>Szerokie okno ma panel z lewej, wąskie – pasek u góry. Ozdoby znikają, gdy brakuje wysokości.</summary>
    void Arrange()
    {
        var root = (FrameworkElement)_w.Content;
        bool narrow = root.ActualWidth < NarrowBelow - 20;
        Show("Side", !narrow); Show("Top", narrow);
        Show("Art", root.ActualHeight >= (_uninstallDir == null ? 480 : 340));
        El<FrameworkElement>("Page").Margin = narrow ? new Thickness(20, 16, 20, 12) : new Thickness(28, 24, 28, 16);
        El<Border>("Footer").Padding = narrow ? new Thickness(20, 12, 20, 12) : new Thickness(28, 14, 28, 14);
    }

    /// <summary>Licencja zajmuje wolne miejsce. Gdy go brakuje, przewija się cała strona, a przyciski zostają widoczne.</summary>
    void FitPage()
    {
        var page = El<Grid>("Page"); var scroll = El<ScrollViewer>("Scroll");
        if (_licence.Visibility != Visibility.Visible) { if (!double.IsNaN(_licence.Height)) _licence.Height = double.NaN; return; }
        double rest = page.Children.Cast<UIElement>().Where(c => c != _licence).Sum(c => c.DesiredSize.Height) + page.Margin.Top + page.Margin.Bottom;
        double height = Math.Floor(Math.Max(LicenceMin, scroll.ActualHeight - rest));
        if (double.IsNaN(_licence.Height) || Math.Abs(_licence.Height - height) > 1) _licence.Height = height;
    }

    void Browse(object sender, RoutedEventArgs e)
    {
        using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = Program.T("ClipEx zostanie zainstalowany w podfolderze ClipEx.", "ClipEx will be installed in a ClipEx subfolder.") })
        {
            var owner = new System.Windows.Forms.NativeWindow();
            owner.AssignHandle(new WindowInteropHelper(_w).Handle);
            try { if (d.ShowDialog(owner) == System.Windows.Forms.DialogResult.OK) _folder.Text = Path.Combine(d.SelectedPath, "ClipEx"); }
            finally { owner.ReleaseHandle(); }
        }
    }

    /// <summary>Praca w tle, żeby okno nie zamierało. Skróty Windows wymagają wątku STA.</summary>
    static Task Background(Action work)
    {
        var result = new TaskCompletionSource<bool>();
        var t = new Thread(() => { try { work(); result.SetResult(true); } catch (Exception e) { result.SetException(e); } });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        return result.Task;
    }

    async void Go(object sender, RoutedEventArgs e)
    {
        var dir = _folder.Text.Trim();
        if (_done)
        {
            try { Process.Start(new ProcessStartInfo(Path.Combine(dir, "ClipEx.exe")) { WorkingDirectory = dir }); }
            catch (Exception x) { ShowError(x.Message); return; }
            _w.Close();
            return;
        }
        bool install = _uninstallDir == null, first = _accept.IsChecked == true, auto = _auto.IsChecked == true, desktop = _desktop.IsChecked == true;
        var bar = El<ProgressBar>("Progress");
        UIElement[] inputs = { _go, _cancel, _accept, El<UIElement>("Options") };
        _busy = true;
        foreach (var c in inputs) c.IsEnabled = false;
        Show("Error", false); Show("Work", true);
        bar.Value = 0; bar.Visibility = install ? Visibility.Visible : Visibility.Collapsed;
        Text("Status", install ? Program.T("Instaluję…", "Installing…") : Program.T("Odinstalowuję…", "Uninstalling…"));
        try
        {
            if (install)
                await Background(() =>
                {
                    Program.Install(dir, p => _w.Dispatcher.BeginInvoke(new Action(() => bar.Value = p)));
                    Program.Register(dir, desktop, auto);
                });
            else await Background(() => Program.Remove(_uninstallDir, first));
            _busy = false;
            Finish(first);
        }
        catch (Exception x)
        {
            _busy = false;
            Show("Work", false);
            foreach (var c in inputs) c.IsEnabled = true;
            ShowError(x.Message);
        }
    }

    void ShowError(string message)
    {
        Text("ErrorText", message);
        Show("Error", true);
        El<ScrollViewer>("Scroll").ScrollToTop();
    }

    void Finish(bool dataRemoved)
    {
        Show("Work", false); Show("Licence", false); Show("Accept", false); Show("Options", false); Show("Sub", false); Show("Done", true);
        _cancel.Content = Program.T("_Zamknij", "_Close");
        _cancel.IsEnabled = true;
        if (_uninstallDir != null)
        {
            Text("Head", Program.T("ClipEx został odinstalowany", "ClipEx has been uninstalled"));
            Text("DoneText", dataRemoved ? Program.T("Historia i ustawienia też zostały usunięte.", "Your history and settings have been deleted too.") : Program.T("Historia i ustawienia zostały na dysku.", "Your history and settings were kept on the disk."));
            Show("Keys", false); Show("Go", false);
            _cancel.Focus();
            return;
        }
        _done = true;
        Text("Head", Program.T("ClipEx jest gotowy", "ClipEx is ready"));
        Text("DoneText", Program.T("Uruchom program, a potem w dowolnym miejscu naciśnij ten skrót, żeby otworzyć historię schowka:", "Run the program, then press this shortcut anywhere to open the clipboard history:"));
        _go.Content = Program.T("_Uruchom", "_Run");
        _go.IsEnabled = true;
        _go.Focus();
    }
}
