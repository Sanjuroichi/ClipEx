using System.ComponentModel;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace ClipEx;

/// <summary>Wiersz listy.</summary>
public sealed class Row(ClipItem item, int index)
{
    public ClipItem Item => item;
    public string Number => index < 9 ? (index + 1).ToString() : index == 9 ? "0" : "";
    public string Title => item.Display;
    public string Icon => item.ColorCode != null ? "" : item.Kind switch
    {
        ClipKind.Image => "\uEB9F", ClipKind.Files => "\uE8B7", _ => item.Url != null ? "\uE71B" : "\uE8D2"
    };
    public Brush? Swatch => item.ColorCode is { } c ? new SolidColorBrush((Color)ColorConverter.ConvertFromString(c)) : null;
    public Visibility SwatchVisible => item.ColorCode != null ? Visibility.Visible : Visibility.Collapsed;
    public bool Pinned => item.Pinned;
    public double PinAngle => item.Pinned ? 0 : -90;
    public string PinHint => item.Pinned ? Lang.T("Odepnij", "Unpin") : Lang.T("Przypnij jako stały", "Pin");
    public ImageSource? Thumb => item.Kind == ClipKind.Image && App.Current.Store.GetThumb(item) is { } b ? ClipboardService.Decode(b) : null;
    public string Meta => string.Join(" · ", new[] { Ago(item.Time), item.Source, Size() }.Where(x => !string.IsNullOrEmpty(x)));

    string Size() => item.Kind switch
    {
        ClipKind.Text => Lang.T($"{item.Length:N0} zn.", $"{item.Length:N0} chars"),
        ClipKind.Files => Lang.T($"plików: {item.Length}", $"files: {item.Length}"),
        _ => item.Title != null ? $"{item.Width} × {item.Height}" : ""
    };

    static string Ago(DateTime t)
    {
        var d = DateTime.Now - t;
        if (d.TotalMinutes < 1) return Lang.T("przed chwilą", "just now");
        if (d.TotalMinutes < 60) return Lang.T($"{(int)d.TotalMinutes} min temu", $"{(int)d.TotalMinutes} min ago");
        if (t.Date == DateTime.Today) return Lang.T($"dziś {t:HH:mm}", $"today {t:HH:mm}");
        return t.Date == DateTime.Today.AddDays(-1) ? Lang.T($"wczoraj {t:HH:mm}", $"yesterday {t:HH:mm}") : Lang.T($"{t:dd.MM.yyyy HH:mm}", $"{t:yyyy-MM-dd HH:mm}");
    }
}

public partial class PopupWindow : Window
{
    static string Hints => Lang.T("Enter wklej   Shift+Enter bez formatowania   Ctrl+Enter tylko kopiuj   F1 skróty", "Enter paste   Shift+Enter no formatting   Ctrl+Enter copy only   F1 shortcuts");
    static (string Key, string Text)[] Shortcuts =>
    [
        ("1–9, 0", Lang.T("wklej wpis o tym numerze", "paste the entry with this number")), (Lang.T("litery", "letters"), Lang.T("szukaj (bez polskich znaków też działa)", "search (accents are optional)")),
        (Lang.T("Ctrl+F lub /", "Ctrl+F or /"), Lang.T("szukaj frazy zaczynającej się cyfrą", "search for a phrase starting with a digit")), ("Alt+1–9, 0", Lang.T("wklej numer w trakcie szukania", "paste by number while searching")),
        ("↑ ↓ PgUp PgDn", Lang.T("zmień wpis", "move between entries")), ("Shift+↑ ↓", Lang.T("zaznacz kilka wpisów", "select several entries")),
        ("Enter", Lang.T("wklej (kilka łączy w wiersze)", "paste (several are joined as lines)")), ("Shift+Enter", Lang.T("wklej bez formatowania", "paste without formatting")),
        ("Ctrl+Enter", Lang.T("skopiuj bez wklejania", "copy without pasting")), ("Tab", Lang.T("następna zakładka", "next tab")),
        ("Delete", Lang.T("usuń wpis", "delete the entry")), ("Ctrl+Z", Lang.T("przywróć usunięte", "restore deleted entries")),
        ("Ctrl+P", Lang.T("przypnij jako stały / odepnij", "pin / unpin")), ("F2", Lang.T("edytuj treść i nazwę", "edit text and name")),
        ("Ctrl+N", Lang.T("nowy wpis stały", "new pinned entry")), ("Ctrl+O", Lang.T("otwórz stronę lub folder pliku", "open the web page or file's folder")),
        ("Ctrl+G", Lang.T("szukaj tekstu w internecie", "search the web for the text")), ("F3", Lang.T("pokaż lub ukryj podgląd", "show or hide the preview")),
        ("Ctrl+Delete", Lang.T("wyczyść historię", "clear the history")), ("Esc", Lang.T("wyczyść szukanie / zamknij", "clear the search / close")),
    ];

    readonly App _app = App.Current;
    IntPtr _target;
    bool _searchMode, _opening;
    int _cursor, _anchor, _previewVersion;

    public PopupWindow()
    {
        InitializeComponent();
        _app.Store.Changed += StoreChanged;
        Deactivated += (_, _) => { if (!_opening) Hide(); };
        foreach (var (k, t) in Shortcuts)
        {
            var b = new TextBlock { Margin = new Thickness(0, 5, 12, 5), TextWrapping = TextWrapping.Wrap };
            b.SetResourceReference(TextBlock.ForegroundProperty, "Muted");
            var key = new Run(k + "   ") { FontWeight = FontWeights.SemiBold };
            key.SetResourceReference(TextElement.ForegroundProperty, "Fg");
            b.Inlines.Add(key);
            b.Inlines.Add(new Run(t));
            HelpGrid.Children.Add(b);
        }
    }

    void StoreChanged() { if (IsVisible) Refresh(true); }
    bool _discarded;
    protected override void OnClosing(CancelEventArgs e) { if (_discarded) return; e.Cancel = true; Hide(); }

    /// <summary>Zamyka okno na dobre, gdy zastępuje je nowe w innym języku.</summary>
    public void Discard()
    {
        _app.Store.Changed -= StoreChanged;
        _discarded = true;
        Close();
    }

    /// <param name="paste">true – po wyborze wklej do okna, które było aktywne; false – tylko skopiuj.</param>
    public void Open(bool paste)
    {
        if (IsVisible) { Activate(); return; }
        var s = _app.Settings;
        _target = paste ? Native.GetForegroundWindow() : IntPtr.Zero;
        Theme.Apply(s);
        _searchMode = false;
        Search.Text = "";
        Help.Visibility = Visibility.Collapsed;
        ((RadioButton)Tabs.Children[0]).IsChecked = true;
        ApplyPreview();
        Refresh(false);
        if (paste && s.StartAtSecond && Rows.Count > 1) MoveTo(1, false);

        var at = (paste && s.Position == PopupPosition.Caret ? Native.Caret(_target) : null) ?? Native.Cursor();
        var (work, k) = Native.MonitorAt(at);
        ApplySkin((work.Bottom - work.Top) / k);
        int w = (int)(Width * k), h = (int)(Height * k), m = (int)(16 * k);
        int x = at.X - m, y = at.Y - m + (int)(6 * k);
        if (s.Position == PopupPosition.Center) { x = (work.Left + work.Right - w) / 2; y = (work.Top + work.Bottom - h) / 2; }
        x = Math.Max(work.Left - m / 2, Math.Min(x, work.Right - w + m / 2));
        y = Math.Max(work.Top - m / 2, Math.Min(y, work.Bottom - h + m / 2));

        var hwnd = new WindowInteropHelper(this).Handle;
        _opening = true;
        Native.Place(hwnd, x, y, w, h);
        Show();
        Native.Place(hwnd, x, y, w, h); // drugi raz, bo zmiana monitora mogła przeskalować okno
        Activate();
        Native.SetForegroundWindow(hwnd);
        Search.Focus();
        _opening = false;
    }

    /// <summary>Skórka z rysunkiem dodaje pasek u góry. Na niskim ekranie okno nie rośnie, tylko lista jest krótsza.</summary>
    void ApplySkin(double room)
    {
        var skin = _app.Settings.Skin;
        bool art = Theme.HasArt(skin);
        Banner.Visibility = art ? Visibility.Visible : Visibility.Collapsed;
        BannerImage.ImageSource = art ? SkinArt.Banner(skin) : null;
        Height = art ? Math.Max(560, Math.Min(560 + SkinArt.Height, room)) : 560;
        FontFamily = new FontFamily(skin == AppSkin.Matrix ? "Cascadia Mono, Consolas" : "Segoe UI");
    }

    void ApplyPreview()
    {
        bool on = _app.Settings.ShowPreview;
        Preview.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        PreviewCol.Width = new GridLength(on ? 350 : 0);
        Width = on ? 832 : 512;
    }

    List<Row> Rows => (List<Row>?)List.ItemsSource ?? [];
    List<ClipItem> Selected => [.. Rows.Where(r => List.SelectedItems.Contains(r)).Select(r => r.Item)];

    void Refresh(bool keep)
    {
        int tab = Tabs.Children.OfType<RadioButton>().ToList().FindIndex(r => r.IsChecked == true);
        var words = ClipItem.Fold(Search.Text).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var rows = _app.Store.Items
            .Where(i => tab switch { 1 => i.Kind == ClipKind.Text, 2 => i.Kind == ClipKind.Image, 3 => i.Kind == ClipKind.Files, 4 => i.Pinned, _ => true })
            .Where(i => words.All(w => i.Folded.Contains(w, StringComparison.Ordinal)))
            .Select((i, n) => new Row(i, n)).ToList();
        var scroll = keep ? Descendant<ScrollViewer>(List) : null;
        double offset = scroll?.VerticalOffset ?? 0;
        List.ItemsSource = rows;
        Count.Text = rows.Count == _app.Store.Items.Count ? Lang.T($"Wpisy: {rows.Count}", $"Entries: {rows.Count}") : Lang.T($"Wpisy: {rows.Count} z {_app.Store.Items.Count}", $"Entries: {rows.Count} of {_app.Store.Items.Count}");
        Status.Text = _app.Clip.Paused ? Lang.T("Zapamiętywanie jest wstrzymane", "Recording is paused") : Hints;
        Empty.Text = rows.Count > 0 ? "" : words.Length > 0 ? Lang.T("Nic nie pasuje do szukanej frazy.", "Nothing matches your search.") :
            tab == 4 ? Lang.T("Brak wpisów stałych. Ctrl+P przypina zaznaczony wpis, Ctrl+N tworzy nowy.", "No pinned entries. Ctrl+P pins the selected entry, Ctrl+N creates a new one.") : Lang.T("Skopiuj coś, a pojawi się tutaj.", "Copy something and it will appear here.");
        MoveTo(keep ? _cursor : 0, false);
        if (scroll == null) return;
        List.UpdateLayout();
        scroll.ScrollToVerticalOffset(offset); // lista nie skacze po przypięciu lub usunięciu
    }

    static T? Descendant<T>(DependencyObject root) where T : DependencyObject
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var c = VisualTreeHelper.GetChild(root, i);
            if ((c as T ?? Descendant<T>(c)) is { } found) return found;
        }
        return null;
    }

    static bool OnPin(RoutedEventArgs e)
    {
        for (var d = e.OriginalSource as DependencyObject; d is Visual; d = VisualTreeHelper.GetParent(d)) if (d is Button) return true;
        return false;
    }

    void Pin_Click(object sender, RoutedEventArgs e)
    {
        if (((FrameworkElement)sender).DataContext is Row r) _app.Store.TogglePin([r.Item]);
    }

    void MoveTo(int index, bool extend)
    {
        var rows = Rows;
        if (rows.Count == 0) { ShowPreview(null); return; }
        _cursor = Math.Clamp(index, 0, rows.Count - 1);
        if (!extend) _anchor = _cursor;
        _anchor = Math.Clamp(_anchor, 0, rows.Count - 1);
        List.SelectedItems.Clear();
        for (int i = Math.Min(_anchor, _cursor); i <= Math.Max(_anchor, _cursor); i++) List.SelectedItems.Add(rows[i]);
        List.ScrollIntoView(rows[_cursor]);
        ShowPreview(rows[_cursor].Item);
    }

    async void ShowPreview(ClipItem? item)
    {
        int version = ++_previewVersion;
        if (!_app.Settings.ShowPreview) return;
        PreviewImage.Source = null;
        PreviewText.Text = "";
        if (item == null) return;
        if (item.Kind == ClipKind.Image)
        {
            int max = Math.Min(item.Width, 900);
            var img = await Task.Run(() => _app.Store.GetPayload(item)?.Png is { } b ? ClipboardService.Decode(b, max) : null);
            if (version == _previewVersion) PreviewImage.Source = img;
        }
        else
        {
            PreviewText.Text = item.Excerpt + (item.Kind == ClipKind.Text && item.Length > item.Excerpt.Length ? Lang.T("\n\n[…] dalszy ciąg zostanie wklejony w całości", "\n\n[…] the rest will be pasted in full") : "");
            PreviewText.ScrollToHome();
        }
    }

    async void Pick(IReadOnlyList<ClipItem> items, bool plain, bool copyOnly)
    {
        if (items.Count == 0) return;
        if (!await _app.Clip.PutAsync(items, plain)) { Status.Text = Lang.T("Nie udało się: schowek jest zajęty albo tych wpisów nie da się połączyć.", "That did not work: the clipboard is busy or these entries cannot be combined."); return; }
        var target = _target;
        bool paste = !copyOnly && _app.Settings.AutoPaste && target != IntPtr.Zero;
        if (paste) Native.SetForegroundWindow(target);
        Hide();
        _app.Store.MoveToTop(items);
        if (!paste) return;
        for (int i = 0; i < 50 && Native.GetForegroundWindow() != target; i++) await Task.Delay(10);
        if (Native.GetForegroundWindow() == target) await Native.SendPasteAsync(); // nigdy nie wklejaj w inne okno
    }

    static int Digit(Key k) => k switch
    {
        >= Key.D1 and <= Key.D9 => k - Key.D1,
        >= Key.NumPad1 and <= Key.NumPad9 => k - Key.NumPad1,
        Key.D0 or Key.NumPad0 => 9,
        _ => -1
    };

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        var mods = Keyboard.Modifiers;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (Help.Visibility == Visibility.Visible)
        {
            if (key is Key.F1 or Key.Escape) Help.Visibility = Visibility.Collapsed;
            e.Handled = true;
            return;
        }
        // Prawy Alt to Ctrl+Alt, dlatego porównujemy modyfikatory dokładnie – inaczej nie dałoby się wpisać „ć” czy „ń”.
        e.Handled = mods switch
        {
            ModifierKeys.None => Plain(key),
            ModifierKeys.Shift => Shifted(key),
            ModifierKeys.Control => Control(key),
            ModifierKeys.Alt => PickNumber(Digit(key)),
            _ => false
        };
        base.OnPreviewKeyDown(e);
    }

    bool PickNumber(int n)
    {
        if (n < 0) return false;
        if (n < Rows.Count) Pick([Rows[n].Item], false, false);
        return true;
    }

    bool Plain(Key key)
    {
        bool idle = Search.Text.Length == 0 && !_searchMode;
        if (idle && Digit(key) is >= 0 and var n) return PickNumber(n);
        switch (key)
        {
            case Key.Escape:
                if (Search.Text.Length > 0) Search.Text = ""; else Hide();
                _searchMode = false; Hint.Text = Lang.T("Szukaj w schowku", "Search the clipboard");
                return true;
            case Key.Enter: Pick(Selected, false, false); return true;
            case Key.Up: MoveTo(_cursor - 1, false); return true;
            case Key.Down: MoveTo(_cursor + 1, false); return true;
            case Key.PageUp: MoveTo(_cursor - 7, false); return true;
            case Key.PageDown: MoveTo(_cursor + 7, false); return true;
            case Key.Home when idle: MoveTo(0, false); return true;
            case Key.End when idle: MoveTo(int.MaxValue, false); return true;
            case Key.Tab: CycleTab(1); return true;
            case Key.Delete when Search.CaretIndex == Search.Text.Length && Search.SelectionLength == 0: _app.Store.Remove(Selected); return true;
            case Key.Divide or Key.OemQuestion when idle: StartSearch(); return true;
            case Key.F1: Help.Visibility = Visibility.Visible; return true;
            case Key.F2: if (Rows.Count > 0) EditCurrent(); return true;
            case Key.F3:
                _app.Settings.ShowPreview = !_app.Settings.ShowPreview;
                _app.ApplySettings(_app.Settings);
                ApplyPreview();
                MoveTo(_cursor, false);
                return true;
        }
        return false;
    }

    bool Shifted(Key key)
    {
        switch (key)
        {
            case Key.Enter: Pick(Selected, true, false); return true;
            case Key.Up: MoveTo(_cursor - 1, true); return true;
            case Key.Down: MoveTo(_cursor + 1, true); return true;
            case Key.PageUp: MoveTo(_cursor - 7, true); return true;
            case Key.PageDown: MoveTo(_cursor + 7, true); return true;
            case Key.Tab: CycleTab(-1); return true;
        }
        return false;
    }

    bool Control(Key key)
    {
        switch (key)
        {
            case Key.Enter: Pick(Selected, false, true); return true;
            case Key.C when Search.SelectionLength == 0: Pick(Selected, false, true); return true;
            case Key.F: StartSearch(); return true;
            case Key.P: if (Rows.Count > 0) _app.Store.TogglePin(Selected); return true;
            case Key.Z: if (_app.Store.Undo()) Status.Text = Lang.T("Przywrócono usunięte wpisy", "Deleted entries restored"); return true;
            case Key.N: _app.EditItem(null); return true;
            case Key.G: if (Current is { Kind: ClipKind.Text } t) { Hide(); _app.SearchWeb(t.Excerpt); } return true;
            case Key.O: OpenCurrent(); return true;
            case Key.OemComma: _app.OpenSettings(); return true;
            case Key.Delete: Hide(); _app.ClearHistory(); return true;
        }
        return false;
    }

    ClipItem? Current => _cursor < Rows.Count ? Rows[_cursor].Item : null;
    void EditCurrent() { if (Current is { } i) _app.EditItem(i); }
    public void StartSearch() { _searchMode = true; Hint.Text = Lang.T("Wpisz szukaną frazę, także od cyfry", "Type a phrase; it can start with a digit"); Search.Focus(); Search.SelectAll(); }

    void CycleTab(int step)
    {
        var tabs = Tabs.Children.OfType<RadioButton>().ToList();
        int i = tabs.FindIndex(t => t.IsChecked == true);
        tabs[(i + step + tabs.Count) % tabs.Count].IsChecked = true;
    }

    void OpenCurrent()
    {
        if (Current is not { } i) return;
        if (i.Url is { } url) { Hide(); App.Shell(url); return; }
        var path = i.Kind == ClipKind.Files ? i.Excerpt.Split('\n')[0] : null;
        if (path != null && (File.Exists(path) || Directory.Exists(path)))
        {
            Hide();
            Process.Start("explorer.exe", $"/select,\"{path}\""); // pokazuje plik w folderze, nie uruchamia go
        }
        else Status.Text = path != null ? Lang.T("Tego pliku już nie ma.", "This file no longer exists.") : Lang.T("Ten wpis nie jest adresem strony ani plikiem.", "This entry is not a web address or a file.");
    }

    void Search_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (Hint == null) return;
        Hint.Visibility = Search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        if (Search.Text.Length == 0 && !_searchMode) Hint.Text = Lang.T("Szukaj w schowku", "Search the clipboard");
        if (IsVisible) Refresh(false);
    }

    void Tab_Checked(object sender, RoutedEventArgs e) { if (IsVisible) Refresh(false); }
    void Settings_Click(object sender, RoutedEventArgs e) => _app.OpenSettings();
    void List_SelectionChanged(object sender, SelectionChangedEventArgs e) { if (List.SelectedItems.Count > 1) Status.Text = Lang.T($"Zaznaczone: {List.SelectedItems.Count}. Enter wklei je razem.", $"Selected: {List.SelectedItems.Count}. Enter pastes them together."); else if (!_app.Clip.Paused) Status.Text = Hints; }

    // Wiersze nie przyjmują fokusu (zostaje w polu szukania), więc mysz obsługujemy sami.
    void Row_Down(object sender, MouseButtonEventArgs e)
    {
        if (OnPin(e)) return; // pinezka ma własne kliknięcie i nie wkleja wpisu
        int i = Rows.IndexOf((Row)((ListBoxItem)sender).DataContext);
        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            var row = Rows[i];
            if (List.SelectedItems.Contains(row)) List.SelectedItems.Remove(row); else List.SelectedItems.Add(row);
            _cursor = _anchor = i;
            ShowPreview(row.Item);
        }
        else MoveTo(i, Keyboard.Modifiers == ModifierKeys.Shift);
        e.Handled = true;
    }

    void Row_Up(object sender, MouseButtonEventArgs e)
    {
        if (OnPin(e)) return;
        e.Handled = true;
        if (Keyboard.Modifiers == ModifierKeys.None && ((ListBoxItem)sender).DataContext is Row r && r.Item == Current) Pick([r.Item], false, false);
    }
}
