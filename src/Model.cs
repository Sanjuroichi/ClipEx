using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ClipEx;

public enum ClipKind { Text, Image, Files }

/// <summary>Opis wpisu trzymany w pamięci. Pełna treść leży w osobnym pliku i jest czytana dopiero przy użyciu.</summary>
public sealed partial class ClipItem
{
    public const int ExcerptLength = 10_000;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ClipKind Kind { get; set; }
    public string Hash { get; set; } = "";
    public string? Title { get; set; }
    public string Excerpt { get; set; } = "";
    public int Length { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Rich { get; set; }
    public bool Pinned { get; set; }
    public string? Source { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;

    string? _folded;
    /// <summary>Tekst do wyszukiwania: małe litery, bez polskich znaków.</summary>
    [JsonIgnore] public string Folded => _folded ??= Fold($"{Title}\n{Excerpt}\n{Source}");
    public void ResetFolded() => _folded = null;

    [JsonIgnore] public string Display
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(Title)) return Title;
            if (Kind == ClipKind.Image) return Lang.T($"Obraz {Width} × {Height}", $"Image {Width} × {Height}");
            if (Kind == ClipKind.Files)
            {
                var files = Excerpt.Split('\n');
                var first = Path.GetFileName(files[0].TrimEnd('\\'));
                if (first.Length == 0) first = files[0];
                return Length > 1 ? Lang.T($"{first} i jeszcze {Length - 1}", $"{first} and {Length - 1} more") : first;
            }
            var head = Excerpt.Length > 400 ? Excerpt[..400] : Excerpt;
            head = Spaces().Replace(head, " ").Trim();
            return head.Length == 0 ? Lang.T("(same odstępy)", "(whitespace only)") : head;
        }
    }

    [JsonIgnore] public string? Url
    {
        get
        {
            if (Kind != ClipKind.Text || Length > 4000) return null;
            var t = Excerpt.Trim();
            if (t.Length == 0 || t.Any(char.IsWhiteSpace)) return null;
            if (t.StartsWith("www.", StringComparison.OrdinalIgnoreCase)) t = "https://" + t;
            return Uri.TryCreate(t, UriKind.Absolute, out var u) && u.Scheme is "http" or "https" ? u.AbsoluteUri : null;
        }
    }

    [JsonIgnore] public string? ColorCode => Kind == ClipKind.Text && Length < 12 && Hex().IsMatch(Excerpt.Trim()) ? Excerpt.Trim() : null;

    public static string Fold(string s)
    {
        var sb = new StringBuilder(s.Length);
        foreach (var c in s.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c is 'ł' or 'Ł' ? 'l' : char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"^#([0-9a-fA-F]{3}|[0-9a-fA-F]{6})$")] private static partial Regex Hex();
}

/// <summary>Pełna treść wpisu.</summary>
public sealed class ClipPayload
{
    public string? Text { get; set; }
    public string? Html { get; set; }
    public string? Rtf { get; set; }
    public string[]? Files { get; set; }
    [JsonIgnore] public byte[]? Png { get; set; }

    public byte[] ToBytes() => Png ?? JsonSerializer.SerializeToUtf8Bytes(this);
    public static ClipPayload FromBytes(ClipKind kind, byte[] b) =>
        kind == ClipKind.Image ? new() { Png = b } : JsonSerializer.Deserialize<ClipPayload>(b) ?? new();
}

public enum PopupPosition { Cursor, Caret, Center }
public enum AppTheme { System, Light, Dark }

public sealed class Settings
{
    public int HistoryLimit { get; set; } = 500;
    public bool SaveHistory { get; set; } = true;
    public bool CaptureImages { get; set; } = true;
    public bool CaptureFiles { get; set; } = true;
    public bool AutoPaste { get; set; } = true;
    public bool ShowPreview { get; set; } = true;
    /// <summary>Zacznij od drugiego wpisu – pierwszy i tak wkleja zwykłe Ctrl+V (jak w ClipX).</summary>
    public bool StartAtSecond { get; set; } = true;
    public PopupPosition Position { get; set; } = PopupPosition.Caret;
    public AppTheme Theme { get; set; } = AppTheme.System;
    public AppSkin Skin { get; set; } = AppSkin.Teal;
    public AppLanguage Language { get; set; } = AppLanguage.System;
    public string HotkeyPopup { get; set; } = "Ctrl+Shift+V";
    public string HotkeyPopup2 { get; set; } = "`";
    public string HotkeyFind { get; set; } = "Ctrl+Shift+F3";
    public string HotkeyPlain { get; set; } = "Ctrl+Shift+Insert";
    public string HotkeySearch { get; set; } = "Ctrl+Shift+G";
    public string HotkeyUrl { get; set; } = "Ctrl+Shift+N";
    public string HotkeyPrevious { get; set; } = "";
    public string HotkeyPop { get; set; } = "";
    public string HotkeyAll { get; set; } = "";
    /// <summary>Modyfikatory dla skrótów „numer wpisu” na klawiaturze numerycznej, np. „Win”. Puste = wyłączone.</summary>
    public string NumberModifiers { get; set; } = "";
    public string SearchUrl { get; set; } = "https://www.google.com/search?q={0}";
    public List<string> ExcludedApps { get; set; } = ["KeePass", "KeePassXC", "1Password", "Bitwarden"];

    static readonly JsonSerializerOptions Options = new() { WriteIndented = true, Converters = { new JsonStringEnumConverter() } };

    public static Settings Load(string file)
    {
        try { if (File.Exists(file)) return JsonSerializer.Deserialize<Settings>(File.ReadAllText(file), Options) ?? new(); }
        catch (JsonException) { File.Move(file, file + ".uszkodzony", true); }
        return new();
    }

    public void Save(string file)
    {
        File.WriteAllText(file + ".tmp", JsonSerializer.Serialize(this, Options));
        File.Move(file + ".tmp", file, true);
    }

    public Settings Clone() => JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(this))!;
}
