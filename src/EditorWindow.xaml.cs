using System.Windows;
using System.Windows.Input;

namespace ClipEx;

/// <summary>Nowy wpis stały albo edycja istniejącego.</summary>
public partial class EditorWindow : Window
{
    readonly ClipItem? _item;
    readonly string _original = "";

    public EditorWindow(ClipItem? item)
    {
        InitializeComponent();
        var app = App.Current;
        ThemeMode = Theme.Mode(app.Settings.Theme);
        _item = item;
        Title = item == null ? Lang.T("Nowy wpis stały", "New pinned entry") : Lang.T("Edycja wpisu", "Edit entry");
        if (item != null)
        {
            NameBox.Text = item.Title ?? "";
            if (item.Kind == ClipKind.Text)
            {
                _original = app.Store.GetPayload(item)?.Text ?? "";
                Body.Text = _original;
                if (item.Rich) Note.Text = Lang.T("Zmiana treści usunie formatowanie", "Changing the text removes its formatting");
            }
            else { Body.Visibility = BodyLabel.Visibility = Visibility.Collapsed; SizeToContent = SizeToContent.Height; MinHeight = 0; }
        }
        Loaded += (_, _) => { if (item == null || !Body.IsVisible) NameBox.Focus(); else Body.Focus(); };
        PreviewKeyDown += (_, e) => { if (e.Key is Key.S or Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) { e.Handled = true; Save(); } };
    }

    void Save_Click(object sender, RoutedEventArgs e) => Save();
    void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    void Save()
    {
        var store = App.Current.Store;
        bool isText = _item == null || _item.Kind == ClipKind.Text;
        if (isText && Body.Text.Length == 0) { Note.Text = Lang.T("Wpisz treść", "Enter some text"); Body.Focus(); return; }
        if (_item != null && store.Items.Contains(_item)) store.Edit(_item, NameBox.Text, isText && Body.Text != _original ? Body.Text : null);
        else if (isText)
        {
            var t = Body.Text;
            store.Add(new ClipItem { Kind = ClipKind.Text, Title = string.IsNullOrWhiteSpace(NameBox.Text) ? null : NameBox.Text.Trim(), Excerpt = HistoryStore.Cut(t), Length = t.Length, Pinned = true, Source = "ClipEx" },
                new ClipPayload { Text = t }, null);
        }
        Close();
    }
}
