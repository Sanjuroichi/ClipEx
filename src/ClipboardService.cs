using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ClipEx;

/// <summary>Nasłuchuje zmian schowka i zapisuje je w historii; potrafi też wstawić wpis z powrotem.</summary>
public sealed class ClipboardService
{
    const string OwnFormat = "ClipEx.Wlasne", NoMonitor = "ExcludeClipboardContentFromMonitorProcessing", ViewerIgnore = "Clipboard Viewer Ignore";
    const long MaxImagePixels = 60_000_000;
    readonly HistoryStore _store;
    readonly Func<Settings> _settings;
    readonly DispatcherTimer _debounce = new() { Interval = TimeSpan.FromMilliseconds(70) };
    readonly SemaphoreSlim _gate = new(1, 1);

    public bool Paused { get; set; }

    public ClipboardService(HistoryStore store, Func<Settings> settings)
    {
        _store = store; _settings = settings;
        // Programy często zapisują schowek w kilku krokach – czekamy, aż skończą.
        _debounce.Tick += async (_, _) => { _debounce.Stop(); await CaptureAsync(); };
    }

    public void OnClipboardUpdate() { if (!Paused) { _debounce.Stop(); _debounce.Start(); } }

    async Task CaptureAsync()
    {
        await _gate.WaitAsync();
        try
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                try { await ReadAsync(); return; }
                catch (ExternalException) { await Task.Delay(50); } // schowek zajęty przez inny program
            }
        }
        finally { _gate.Release(); }
    }

    async Task ReadAsync()
    {
        var s = _settings();
        var d = Clipboard.GetDataObject();
        if (d == null || d.GetDataPresent(OwnFormat, false) || IsPrivate(d)) return;
        var source = Native.ClipboardSource();
        if (source != null && s.ExcludedApps.Any(a => string.Equals(a.Trim(), source, StringComparison.OrdinalIgnoreCase))) return;

        if (d.GetDataPresent(DataFormats.FileDrop, false))
        {
            if (s.CaptureFiles && d.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } files)
                _store.Add(new ClipItem { Kind = ClipKind.Files, Excerpt = HistoryStore.Cut(string.Join('\n', files)), Length = files.Length, Source = source },
                    new ClipPayload { Files = files }, null);
            return;
        }

        if (d.GetData(DataFormats.UnicodeText) is string { Length: > 0 } text)
        {
            var p = new ClipPayload { Text = text, Html = TryString(d, DataFormats.Html), Rtf = TryString(d, DataFormats.Rtf) };
            _store.Add(new ClipItem { Kind = ClipKind.Text, Excerpt = HistoryStore.Cut(text), Length = text.Length, Rich = p.Html != null || p.Rtf != null, Source = source }, p, null);
            return;
        }

        if (s.CaptureImages && ReadImage(d) is { } img && (long)img.PixelWidth * img.PixelHeight <= MaxImagePixels)
        {
            var (png, thumb) = await Task.Run(() => (Encode(img), Encode(Shrink(img, 160))));
            _store.Add(new ClipItem { Kind = ClipKind.Image, Width = img.PixelWidth, Height = img.PixelHeight, Source = source }, new ClipPayload { Png = png }, thumb);
        }
    }

    /// <summary>Menedżery haseł oznaczają swoje dane jako „nie zapamiętuj” – respektujemy to.</summary>
    static bool IsPrivate(IDataObject d)
    {
        if (d.GetDataPresent(NoMonitor, false)) return true;
        if (d.GetDataPresent(ViewerIgnore, false)) return true;
        return d.GetDataPresent("CanIncludeInClipboardHistory", false)
            && d.GetData("CanIncludeInClipboardHistory", false) is MemoryStream { Length: >= 4 } m && BitConverter.ToInt32(m.ToArray(), 0) == 0;
    }

    static string? TryString(IDataObject d, string format)
    {
        try { return d.GetDataPresent(format, false) ? d.GetData(format) as string : null; }
        catch (ExternalException) { return null; } // zwykły tekst i tak mamy
    }

    static BitmapSource? ReadImage(IDataObject d)
    {
        if (d.GetDataPresent("PNG", false) && d.GetData("PNG", false) is MemoryStream m)
        {
            try { return Decode(m.ToArray()); } catch (Exception e) when (e is NotSupportedException or FileFormatException) { }
        }
        if (!d.GetDataPresent(DataFormats.Bitmap, true) || d.GetData(DataFormats.Bitmap, true) is not BitmapSource b) return null;
        // Zrzuty ekranu mają często pusty kanał alfa; bez konwersji obraz byłby przezroczysty.
        var img = new WriteableBitmap(new FormatConvertedBitmap(b, PixelFormats.Bgr32, null, 0));
        img.Freeze();
        return img;
    }

    public static BitmapSource Decode(byte[] png, int maxWidth = 0)
    {
        var b = new BitmapImage();
        b.BeginInit();
        b.CacheOption = BitmapCacheOption.OnLoad;
        b.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
        if (maxWidth > 0) b.DecodePixelWidth = maxWidth;
        b.StreamSource = new MemoryStream(png);
        b.EndInit();
        b.Freeze();
        return b;
    }

    static BitmapSource Shrink(BitmapSource b, int max)
    {
        double k = Math.Min(1, (double)max / Math.Max(b.PixelWidth, b.PixelHeight));
        // Bardzo wąski obraz nie może zejść poniżej 1 piksela.
        return new TransformedBitmap(b, new ScaleTransform(Math.Max(k, 1.0 / b.PixelWidth), Math.Max(k, 1.0 / b.PixelHeight)));
    }

    static byte[] Encode(BitmapSource b)
    {
        var e = new PngBitmapEncoder();
        e.Frames.Add(BitmapFrame.Create(b));
        using var m = new MemoryStream();
        e.Save(m);
        return m.ToArray();
    }

    /// <summary>Wstawia wpisy do schowka. Kilka tekstów łączy w osobne wiersze, kilka plików – w jedną listę.</summary>
    public async Task<bool> PutAsync(IReadOnlyList<ClipItem> items, bool plain)
    {
        var loaded = items.Select(i => (Item: i, Data: _store.GetPayload(i))).Where(x => x.Data != null).ToList();
        if (loaded.Count == 0) return false;
        var d = new DataObject();
        if (loaded.Count == 1)
        {
            var p = loaded[0].Data!;
            if (p.Png != null)
            {
                d.SetData("PNG", new MemoryStream(p.Png), false);
                d.SetImage(Decode(p.Png));
            }
            else if (p.Files != null && !plain) SetFiles(d, p.Files);
            else
            {
                d.SetText(p.Text ?? string.Join(Environment.NewLine, p.Files ?? []), TextDataFormat.UnicodeText);
                if (!plain && p.Html != null) d.SetText(p.Html, TextDataFormat.Html);
                if (!plain && p.Rtf != null) d.SetText(p.Rtf, TextDataFormat.Rtf);
            }
        }
        else if (!plain && loaded.All(x => x.Item.Kind == ClipKind.Files))
            SetFiles(d, [.. loaded.SelectMany(x => x.Data!.Files!).Distinct()]);
        else
        {
            var parts = loaded.Where(x => x.Item.Kind != ClipKind.Image).Select(x => x.Data!.Text ?? string.Join(Environment.NewLine, x.Data.Files ?? [])).ToList();
            if (parts.Count == 0) return false;
            d.SetText(string.Join(Environment.NewLine, parts), TextDataFormat.UnicodeText);
        }
        return await SetAsync(d);
    }

    static void SetFiles(DataObject d, string[] files)
    {
        var c = new System.Collections.Specialized.StringCollection();
        c.AddRange(files);
        d.SetFileDropList(c);
        d.SetData("Preferred DropEffect", new MemoryStream(BitConverter.GetBytes(1)), false); // zawsze kopiuj, nigdy nie przenoś
    }

    public Task<bool> PutTextAsync(string text)
    {
        var d = new DataObject();
        d.SetText(text, TextDataFormat.UnicodeText);
        return SetAsync(d);
    }

    static async Task<bool> SetAsync(DataObject d)
    {
        d.SetData(OwnFormat, "1", false);
        // Ponownie użytych wpisów nie muszą zapisywać inne menedżery ani historia Win+V.
        d.SetData(ViewerIgnore, new MemoryStream([1, 0, 0, 0]), false);
        d.SetData(NoMonitor, new MemoryStream([1, 0, 0, 0]), false);
        for (int i = 0; i < 10; i++)
        {
            try { Clipboard.SetDataObject(d, true); return true; }
            catch (ExternalException) { await Task.Delay(40); }
        }
        return false;
    }

    public static async Task<string?> CurrentTextAsync()
    {
        for (int i = 0; i < 6; i++)
        {
            try
            {
                if (Clipboard.ContainsText()) return Clipboard.GetText();
                return Clipboard.ContainsFileDropList() ? string.Join(Environment.NewLine, Clipboard.GetFileDropList().Cast<string>()) : null;
            }
            catch (ExternalException) { await Task.Delay(40); }
        }
        return null;
    }
}
