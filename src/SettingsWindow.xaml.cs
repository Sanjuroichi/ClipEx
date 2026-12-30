using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace ClipEx;

public partial class SettingsWindow : Window
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    readonly App _app = App.Current;

    public SettingsWindow()
    {
        InitializeComponent();
        var s = _app.Settings;
        ThemeMode = Theme.Mode(s);
        KPopup.Text = s.HotkeyPopup; KPopup2.Text = s.HotkeyPopup2; KFind.Text = s.HotkeyFind; KPlain.Text = s.HotkeyPlain; KSearch.Text = s.HotkeySearch; KUrl.Text = s.HotkeyUrl;
        KPrevious.Text = s.HotkeyPrevious; KPop.Text = s.HotkeyPop; KAll.Text = s.HotkeyAll;
        Numbers.SelectedIndex = Math.Max(0, Array.IndexOf(NumberOptions, s.NumberModifiers));
        Second.IsChecked = s.StartAtSecond;
        foreach (var k in KeyBoxes) { k.IsReadOnly = true; k.PreviewKeyDown += CaptureKey; }
        Limit.Text = s.HistoryLimit.ToString();
        Save.IsChecked = s.SaveHistory; Images.IsChecked = s.CaptureImages; Files.IsChecked = s.CaptureFiles;
        Excluded.Text = string.Join(Environment.NewLine, s.ExcludedApps);
        Paste.IsChecked = s.AutoPaste; PreviewBox.IsChecked = s.ShowPreview;
        Position.SelectedIndex = (int)s.Position; ThemeBox.SelectedIndex = (int)s.Theme; LanguageBox.SelectedIndex = (int)s.Language;
        SearchUrl.Text = s.SearchUrl;
        ThemeBox.SelectionChanged += (_, _) => DrawSkins();
        DrawSkins();
        Skins.SelectedIndex = (int)s.Skin;
        using var run = Registry.CurrentUser.OpenSubKey(RunKey);
        Autostart.IsChecked = run?.GetValue("ClipEx") != null;
        _app.Hotkeys.Clear(); // żeby dało się nacisnąć obecne skróty; wracają po zamknięciu okna
    }

    /// <summary>Miniatury kolorów pokazują wybraną jasność, więc po jej zmianie rysują się od nowa.</summary>
    void DrawSkins()
    {
        int selected = Skins.SelectedIndex;
        Skins.Items.Clear();
        foreach (var skin in Enum.GetValues<AppSkin>())
        {
            var tile = new StackPanel { Width = 122 };
            tile.Children.Add(new Border { Height = 59, CornerRadius = new CornerRadius(6), Background = new ImageBrush(SkinArt.Tile(skin, Theme.IsDark(skin, (AppTheme)ThemeBox.SelectedIndex))) { Stretch = Stretch.UniformToFill } });
            tile.Children.Add(new TextBlock { Text = Theme.Name(skin), FontSize = 12, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
            var item = new ListBoxItem { Content = tile };
            AutomationProperties.SetName(item, Theme.Name(skin));
            Skins.Items.Add(item);
        }
        Skins.SelectedIndex = selected;
    }

    void Skins_SelectionChanged(object sender, SelectionChangedEventArgs e) => ThemeBox.IsEnabled = !Theme.HasArt((AppSkin)Math.Max(0, Skins.SelectedIndex));

    static readonly string[] NumberOptions = ["", "Win", "Ctrl+Win", "Ctrl+Alt"];
    TextBox[] KeyBoxes => [KPopup, KPopup2, KFind, KPlain, KSearch, KUrl, KPrevious, KPop, KAll];

    void CaptureKey(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        var m = Keyboard.Modifiers;
        if (key is Key.Tab or Key.Escape or Key.Enter && m is ModifierKeys.None or ModifierKeys.Shift) return;
        e.Handled = true;
        var box = (TextBox)sender;
        if (key is Key.Back or Key.Delete && m == ModifierKeys.None) { box.Text = ""; return; }
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin) return;
        bool ctrl = m.HasFlag(ModifierKeys.Control), alt = m.HasFlag(ModifierKeys.Alt), win = Keyboard.IsKeyDown(Key.LWin) || Keyboard.IsKeyDown(Key.RWin);
        if (!ctrl && !alt && !win && key != Key.Oem3 && key is < Key.F1 or > Key.F24) { Error.Text = Lang.T("Skrót musi zawierać Ctrl, Alt lub Win.", "A shortcut must include Ctrl, Alt or Win."); return; }
        Error.Text = "";
        box.Text = Hotkeys.Format(ctrl, alt, m.HasFlag(ModifierKeys.Shift), win, key);
    }

    void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    void Save_Click(object sender, RoutedEventArgs e)
    {
        if (!int.TryParse(Limit.Text, out int limit) || limit is < 10 or > 5000) { Error.Text = Lang.T("Liczba wpisów musi być od 10 do 5000.", "The number of entries must be between 10 and 5000."); Limit.Focus(); return; }
        var keys = KeyBoxes.Select(k => k.Text).Where(k => k.Length > 0).ToList();
        if (keys.Distinct().Count() < keys.Count) { Error.Text = Lang.T("Dwa pola mają ten sam skrót.", "Two fields have the same shortcut."); return; }
        var url = SearchUrl.Text.Trim();
        if (!url.StartsWith("https://") && !url.StartsWith("http://") || !url.Contains("{0}")) { Error.Text = Lang.T("Adres wyszukiwarki musi zaczynać się od https:// i zawierać {0}.", "The search engine address must start with https:// and contain {0}."); return; }
        int over = _app.Store.Items.Count(i => !i.Pinned) - limit;
        if (over > 0 && MessageBox.Show(this, Lang.T($"Nowy limit usunie najstarsze wpisy: {over}. Kontynuować?", $"The new limit will remove the oldest entries: {over}. Continue?"), "ClipEx", MessageBoxButton.OKCancel, MessageBoxImage.Warning) != MessageBoxResult.OK) return;

        var s = _app.Settings.Clone();
        s.HotkeyPopup2 = KPopup2.Text; s.HotkeyFind = KFind.Text; s.HotkeyPrevious = KPrevious.Text; s.HotkeyPop = KPop.Text; s.HotkeyAll = KAll.Text;
        s.NumberModifiers = NumberOptions[Numbers.SelectedIndex]; s.StartAtSecond = Second.IsChecked == true;
        s.HotkeyPopup = KPopup.Text; s.HotkeyPlain = KPlain.Text; s.HotkeySearch = KSearch.Text; s.HotkeyUrl = KUrl.Text;
        s.HistoryLimit = limit;
        s.SaveHistory = Save.IsChecked == true; s.CaptureImages = Images.IsChecked == true; s.CaptureFiles = Files.IsChecked == true;
        s.ExcludedApps = [.. Excluded.Text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? x[..^4] : x)];
        s.AutoPaste = Paste.IsChecked == true; s.ShowPreview = PreviewBox.IsChecked == true;
        s.Position = (PopupPosition)Position.SelectedIndex; s.Theme = (AppTheme)ThemeBox.SelectedIndex; s.Skin = (AppSkin)Skins.SelectedIndex; s.Language = (AppLanguage)LanguageBox.SelectedIndex;
        s.SearchUrl = url;

        using (var run = Registry.CurrentUser.CreateSubKey(RunKey))
        {
            if (Autostart.IsChecked == true) run.SetValue("ClipEx", $"\"{Environment.ProcessPath}\"");
            else run.DeleteValue("ClipEx", false);
        }
        var failed = _app.ApplySettings(s);
        if (failed.Count > 0) { Error.Text = Lang.T("Zajęte przez inny program: ", "Used by another program: ") + string.Join(", ", failed); _app.Hotkeys.Clear(); return; }
        Close();
    }
}
