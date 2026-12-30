using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace ClipEx;

static class Theme
{
    static readonly string[] Keys = ["Bg", "Side", "Line", "Fg", "Muted", "Accent", "Sel", "Hover"];
    static readonly string[] Light = ["#FCFDFC", "#F2F5F4", "#DCE3E1", "#17211F", "#5C6B67", "#0F7A69", "#D5EBE6", "#EBF1EF"];
    static readonly string[] Dark = ["#1C2221", "#161B1A", "#323B39", "#EAF0EE", "#98A8A4", "#5FCBB6", "#24463F", "#273130"];

    public static bool IsDark(AppTheme t) => t switch
    {
        AppTheme.Dark => true,
        AppTheme.Light => false,
        _ => Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0
    };

    public static void Apply(AppTheme t)
    {
        var colors = IsDark(t) ? Dark : Light;
        for (int i = 0; i < Keys.Length; i++)
        {
            var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colors[i]));
            b.Freeze();
            Application.Current.Resources[Keys[i]] = b;
        }
    }

    public static ThemeMode Mode(AppTheme t) => IsDark(t) ? ThemeMode.Dark : ThemeMode.Light;
}
