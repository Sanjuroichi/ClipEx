using System.Globalization;
using System.Windows.Markup;

namespace ClipEx;

public enum AppLanguage { System, Polish, English }

/// <summary>Teksty programu. Oba języki stoją obok siebie w miejscu użycia, więc nie da się pominąć tłumaczenia.</summary>
public static class Lang
{
    static readonly CultureInfo Windows = CultureInfo.CurrentUICulture;
    static bool _polish = IsPolish(Windows);

    static bool IsPolish(CultureInfo c) => c.TwoLetterISOLanguageName == "pl";

    public static string T(string pl, string en) => _polish ? pl : en;

    /// <summary>Ustawia język i zwraca true, gdy się zmienił.</summary>
    public static bool Apply(AppLanguage l)
    {
        bool before = _polish;
        _polish = l == AppLanguage.System ? IsPolish(Windows) : l == AppLanguage.Polish;
        // Menu kontekstowe pól tekstowych bierze język stąd.
        CultureInfo.CurrentUICulture = CultureInfo.DefaultThreadCurrentUICulture =
            l == AppLanguage.System ? Windows : CultureInfo.GetCultureInfo(_polish ? "pl-PL" : "en-US");
        return _polish != before;
    }
}

/// <summary>To samo w XAML: Text="{l:T 'tekst', 'text'}".</summary>
public sealed class TExtension(string pl, string en) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => Lang.T(pl, en);
}
