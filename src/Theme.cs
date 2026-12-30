using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ClipEx;

/// <summary>Skórki. Pierwsze są kolorami i mają wersję jasną oraz ciemną, od Night mają własne kolory i rysunek.</summary>
public enum AppSkin { Teal, Blue, Violet, Raspberry, Orange, Graphite, Night, Matrix, Cars, Sushi, Anime }

static class Theme
{
    static readonly string[] Keys = ["Bg", "Side", "Line", "Fg", "Muted", "Accent", "Sel", "Hover"];

    public static bool HasArt(AppSkin s) => s >= AppSkin.Night;

    public static string Name(AppSkin s) => s switch
    {
        AppSkin.Teal => Lang.T("Morska", "Teal"),
        AppSkin.Blue => Lang.T("Niebieska", "Blue"),
        AppSkin.Violet => Lang.T("Fioletowa", "Violet"),
        AppSkin.Raspberry => Lang.T("Malinowa", "Raspberry"),
        AppSkin.Orange => Lang.T("Pomarańczowa", "Orange"),
        AppSkin.Graphite => Lang.T("Grafitowa", "Graphite"),
        AppSkin.Night => Lang.T("Nocna", "Night"),
        AppSkin.Matrix => "Matrix",
        AppSkin.Cars => Lang.T("Szybkie auta", "Fast cars"),
        AppSkin.Sushi => "Sushi",
        _ => "Anime"
    };

    public static bool IsDark(AppSkin skin, AppTheme t) => HasArt(skin) ? skin != AppSkin.Sushi : t switch
    {
        AppTheme.Dark => true,
        AppTheme.Light => false,
        _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0
    };

    /// <summary>Kolory w kolejności z <see cref="Keys"/>.</summary>
    public static Color[] Colors(AppSkin skin, bool dark) => skin switch
    {
        AppSkin.Teal when dark => Parse("#1C2221", "#161B1A", "#323B39", "#EAF0EE", "#A2B2AE", "#5FCBB6", "#24463F", "#273130"),
        AppSkin.Teal => Parse("#FCFDFC", "#F2F5F4", "#DCE3E1", "#17211F", "#586763", "#0D7060", "#D5EBE6", "#EBF1EF"),
        AppSkin.Blue => Tint(dark, "#1F62C4", "#83B4FF"),
        AppSkin.Violet => Tint(dark, "#7442C8", "#BFA0FF"),
        AppSkin.Raspberry => Tint(dark, "#B92463", "#FF8FB8"),
        AppSkin.Orange => Tint(dark, "#A04506", "#FFAB66"),
        AppSkin.Graphite => Tint(dark, "#454B54", "#C3C9D2"),
        AppSkin.Night => Parse("#05060B", "#0A0C15", "#1E2236", "#E9ECFA", "#8F97B8", "#FFD76A", "#1B2142", "#11152A"),
        AppSkin.Matrix => Parse("#020703", "#041008", "#0F3A1C", "#B9FFC9", "#4FB56C", "#2BFF67", "#0B3A1B", "#072211"),
        AppSkin.Cars => Parse("#17141A", "#110F14", "#38303A", "#F8F1F2", "#AFA0A8", "#FF6A4D", "#4A1F22", "#292027"),
        AppSkin.Sushi => Parse("#FFFBF4", "#FBF2E4", "#EBDCC6", "#2E2220", "#6E594F", "#B4331C", "#FFDDCB", "#FAEBDB"),
        _ => Parse("#1D1230", "#170D27", "#40295C", "#FFF0FA", "#B9A0CE", "#FF7CC4", "#52236A", "#2C1B45")
    };

    static Color[] Parse(params string[] c) => [.. c.Select(Hex)];
    static Color Hex(string c) => (Color)ColorConverter.ConvertFromString(c);

    /// <summary>Jeden kolor wiodący zabarwia lekko całe okno.</summary>
    static Color[] Tint(bool dark, string light, string bright)
    {
        var a = Hex(dark ? bright : light);
        Color M(string b, double part) { var c = Hex(b); return Color.FromRgb(Mix(c.R, a.R, part), Mix(c.G, a.G, part), Mix(c.B, a.B, part)); }
        return dark
            ? [M("#1A1B1E", 0.04), M("#141517", 0.03), M("#2E3035", 0.10), M("#F1F2F5", 0.04), M("#A6A9B1", 0.18), a, M("#1D1E22", 0.20), M("#212226", 0.09)]
            : [M("#FFFFFF", 0.012), M("#F8F8F9", 0.045), M("#E8E9EB", 0.10), M("#17181B", 0.06), M("#5E626A", 0.14), a, M("#FFFFFF", 0.17), M("#FAFAFB", 0.07)];
    }
    static byte Mix(byte x, byte y, double part) => (byte)Math.Round(x + (y - x) * part);

    public static void Apply(Settings s)
    {
        var colors = Colors(s.Skin, IsDark(s.Skin, s.Theme));
        for (int i = 0; i < Keys.Length; i++)
        {
            var b = new SolidColorBrush(colors[i]);
            b.Freeze();
            Application.Current.Resources[Keys[i]] = b;
        }
    }

    public static ThemeMode Mode(Settings s) => IsDark(s.Skin, s.Theme) ? ThemeMode.Dark : ThemeMode.Light;
}
