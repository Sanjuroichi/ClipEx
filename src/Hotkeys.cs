using System.Windows.Input;

namespace ClipEx;

/// <summary>Globalne skróty zapisane jako tekst, np. „Ctrl+Shift+V”.</summary>
public sealed class Hotkeys(IntPtr hwnd)
{
    readonly Dictionary<int, Action> _actions = [];

    public static bool TryParse(string s, out uint mods, out Key key)
    {
        mods = 0; key = Key.None;
        foreach (var part in s.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
            switch (part)
            {
                case "Alt": mods |= 1; break;
                case "Ctrl": mods |= 2; break;
                case "Shift": mods |= 4; break;
                case "Win": mods |= 8; break;
                case "`": key = Key.Oem3; break;
                default:
                    var name = part.Length == 1 && char.IsDigit(part[0]) ? "D" + part : part;
                    if (!Enum.TryParse(name, out key)) return false;
                    break;
            }
        return key != Key.None;
    }

    public static string Format(bool ctrl, bool alt, bool shift, bool win, Key key)
    {
        var name = key.ToString();
        if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name[1..];
        if (key == Key.Oem3) name = "`";
        return (ctrl ? "Ctrl+" : "") + (alt ? "Alt+" : "") + (shift ? "Shift+" : "") + (win ? "Win+" : "") + name;
    }

    /// <summary>Rejestruje skrót. Zwraca false, gdy zajął go inny program. Pusty skrót = wyłączony.</summary>
    public bool Register(string text, Action action)
    {
        if (string.IsNullOrWhiteSpace(text)) return true;
        if (!TryParse(text, out var mods, out var key)) return false;
        int id = _actions.Count + 1;
        if (!Native.RegisterHotKey(hwnd, id, mods | 0x4000, (uint)KeyInterop.VirtualKeyFromKey(key))) return false;
        _actions[id] = action;
        return true;
    }

    public void Clear()
    {
        foreach (var id in _actions.Keys) Native.UnregisterHotKey(hwnd, id);
        _actions.Clear();
    }

    public void Fire(int id) { if (_actions.TryGetValue(id, out var a)) a(); }
}
