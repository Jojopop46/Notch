using System.Runtime.InteropServices;
using System.Windows.Input;

namespace Notch;

static class Win32
{
    public const int WM_HOTKEY = 0x0312;
    const long WS_CAPTION = 0xC00000;
    const int GWL_STYLE = -16, GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

    /// <summary>Deja que la instancia ya abierta pase al frente cuando esta se lo pide.</summary>
    [DllImport("user32.dll")]
    public static extern bool AllowSetForegroundWindow(int processId);
    public const int ASFW_ANY = -1;

    [DllImport("shell32.dll")]
    static extern int SHQueryUserNotificationState(out int state);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int index);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int index, IntPtr value);

    /// <summary>Saca la ventana de Alt+Tab.</summary>
    public static void MakeToolWindow(IntPtr hwnd)
    {
        var ex = (long)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, (IntPtr)((ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW));
    }

    [DllImport("user32.dll")]
    static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h, out RECT r);

    [DllImport("user32.dll")]
    static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO info);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr h, System.Text.StringBuilder s, int max);

    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);

    struct RECT { public int L, T, R, B; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

    /// <summary>Escala (1 = 100 %) del monitor que contiene el punto, dado en píxeles reales.</summary>
    public static double ScaleAt(int x, int y)
    {
        var m = MonitorFromPoint(new POINT { X = x, Y = y }, 2); // MONITOR_DEFAULTTONEAREST
        return GetDpiForMonitor(m, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1; // 0 = MDT_EFFECTIVE_DPI
    }

    [DllImport("user32.dll")] static extern bool GetCursorPos(out POINT p);

    /// <summary>Posición del cursor y de la esquina de una ventana, en píxeles reales.</summary>
    public static (int X, int Y) CursorPos() { GetCursorPos(out var p); return (p.X, p.Y); }
    public static (int X, int Y) WindowPos(IntPtr hwnd) { GetWindowRect(hwnd, out var r); return (r.L, r.T); }

    /// <summary>Mueve la ventana (píxeles reales) sin cambiar tamaño, orden ni foco.</summary>
    public static void MoveTo(IntPtr hwnd, int x, int y) =>
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, 0x1 | 0x4 | 0x10); // NOSIZE | NOZORDER | NOACTIVATE

    /// <summary>True si hay un juego/presentación (D3D, modo presentación) o la ventana activa cubre todo su monitor (video, F11).</summary>
    public static bool IsFullscreenAppRunning(IntPtr notchHwnd)
    {
        // QUNS_BUSY (2) no se usa: Windows lo devuelve también sin pantalla completa (p. ej. con "No molestar").
        if (SHQueryUserNotificationState(out var s) == 0 && s is 3 or 4) return true;

        var fg = GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        GetWindowThreadProcessId(fg, out var pid);
        if (pid == Environment.ProcessId) return false;
        var cls = new System.Text.StringBuilder(64);
        GetClassName(fg, cls, cls.Capacity);
        if (cls.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd") return false; // escritorio y barra de tareas

        // Una ventana maximizada conserva su barra de título; la pantalla completa real (video, F11, juegos) no.
        if (((long)GetWindowLongPtr(fg, GWL_STYLE) & WS_CAPTION) == WS_CAPTION) return false;
        var monitor = MonitorFromWindow(fg, 2);
        if (monitor != MonitorFromWindow(notchHwnd, 2)) return false; // solo importa el monitor de la notch

        var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
        if (!GetWindowRect(fg, out var r) || !GetMonitorInfo(monitor, ref info)) return false;
        var m = info.Monitor;
        return r.L <= m.L && r.T <= m.T && r.R >= m.R && r.B >= m.B;
    }

    /// <summary>Convierte "Ctrl+Alt+N" en modificadores + tecla virtual. Null si no se entiende.</summary>
    public static (uint Mods, uint Vk)? ParseHotkey(string text)
    {
        uint mods = MOD_NOREPEAT;
        Key? key = null;
        foreach (var part in text.Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            switch (part.ToLowerInvariant())
            {
                case "ctrl" or "control": mods |= MOD_CONTROL; break;
                case "alt": mods |= MOD_ALT; break;
                case "shift": mods |= MOD_SHIFT; break;
                case "win": mods |= MOD_WIN; break;
                default:
                    // "3" sería Key con valor 3 (otra tecla); los dígitos se llaman D0..D9 en WPF.
                    var name = part.Length == 1 && char.IsDigit(part[0]) ? "D" + part : part;
                    if (int.TryParse(name, out _) || !Enum.TryParse<Key>(name, true, out var k)) return null;
                    key = k;
                    break;
            }
        }
        return key is null || mods == MOD_NOREPEAT ? null : (mods, (uint)KeyInterop.VirtualKeyFromKey(key.Value));
    }
}
