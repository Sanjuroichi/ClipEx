using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ClipEx;

/// <summary>Wywołania WinAPI: aktywne okno, monitory, symulacja Ctrl+V.</summary>
static class Native
{
    public const int WM_CLIPBOARDUPDATE = 0x031D, WM_HOTKEY = 0x0312;
    const uint SWP_NOACTIVATE = 0x10;

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
    [StructLayout(LayoutKind.Sequential)]
    struct GUITHREADINFO { public int cbSize, flags; public IntPtr hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret; public RECT rcCaret; }
    [StructLayout(LayoutKind.Sequential)] struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Explicit)] struct InputUnion { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public InputUnion u; }

    [DllImport("user32.dll", SetLastError = true)] public static extern bool AddClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hwnd, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd, int id);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
    [DllImport("user32.dll")] static extern IntPtr GetClipboardOwner();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr hwnd, ref POINT p);
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint tid, ref GUITHREADINFO info);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr mon, ref MONITORINFO info);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr mon, int type, out uint x, out uint y);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32.dll")] static extern uint MapVirtualKey(uint code, uint type);
    [DllImport("user32.dll", SetLastError = true)] static extern uint SendInput(uint n, INPUT[] inputs, int size);

    static string? ProcessName(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero) return null;
        GetWindowThreadProcessId(hwnd, out var pid);
        if (pid == 0) return null;
        try { using var p = Process.GetProcessById((int)pid); return p.ProcessName; }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }
    }

    /// <summary>Program, z którego skopiowano; gdy schowek nie ma właściciela – aktywne okno.</summary>
    public static string? ClipboardSource() => ProcessName(GetClipboardOwner()) ?? ProcessName(GetForegroundWindow());

    public static POINT Cursor() { GetCursorPos(out var p); return p; }

    /// <summary>Pozycja kursora tekstowego w podanym oknie (nie każdy program ją udostępnia).</summary>
    public static POINT? Caret(IntPtr hwnd)
    {
        var info = new GUITHREADINFO { cbSize = Marshal.SizeOf<GUITHREADINFO>() };
        if (!GetGUIThreadInfo(GetWindowThreadProcessId(hwnd, out _), ref info) || info.hwndCaret == IntPtr.Zero) return null;
        var p = new POINT { X = info.rcCaret.Left, Y = info.rcCaret.Bottom };
        return ClientToScreen(info.hwndCaret, ref p) ? p : null;
    }

    public static (RECT Work, double Scale) MonitorAt(POINT p)
    {
        var mon = MonitorFromPoint(p, 2);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(mon, ref mi);
        return (mi.rcWork, GetDpiForMonitor(mon, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1);
    }

    public static void Place(IntPtr hwnd, int x, int y, int w, int h) =>
        SetWindowPos(hwnd, new IntPtr(-1), x, y, w, h, SWP_NOACTIVATE);

    static readonly int[] Modifiers = [0xA0, 0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0x5B, 0x5C];
    static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

    /// <summary>Wysyła Ctrl+V. Najpierw czeka, aż użytkownik puści Shift/Win/Alt, żeby nie powstał inny skrót.</summary>
    public static async Task SendPasteAsync()
    {
        for (int i = 0; i < 80 && Modifiers.Any(Down); i++) await Task.Delay(10);
        var seq = new List<INPUT>();
        foreach (var vk in Modifiers.Where(Down)) seq.Add(KeyInput(vk, true));
        seq.AddRange([KeyInput(0xA2, false), KeyInput(0x56, false), KeyInput(0x56, true), KeyInput(0xA2, true)]);
        SendInput((uint)seq.Count, [.. seq], Marshal.SizeOf<INPUT>());
    }

    static INPUT KeyInput(int vk, bool up)
    {
        uint flags = up ? 2u : 0u;
        if (vk is 0xA3 or 0xA5 or 0x5B or 0x5C) flags |= 1; // klawisze rozszerzone
        return new INPUT { type = 1, u = new InputUnion { ki = new KEYBDINPUT { wVk = (ushort)vk, wScan = (ushort)MapVirtualKey((uint)vk, 0), dwFlags = flags } } };
    }
}
