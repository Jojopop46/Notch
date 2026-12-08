using System.Runtime.InteropServices;
using System.Windows.Input;

namespace Notch;

static class Win32
{
    public const int WM_HOTKEY = 0x0312;
    const int GWL_EXSTYLE = -20, WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000;
    const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);

    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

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

    /// <summary>True si hay una app a pantalla completa (juego, video, presentación).</summary>
    public static bool IsFullscreenAppRunning() =>
        SHQueryUserNotificationState(out var s) == 0 && s is 2 or 3 or 4; // BUSY, D3D_FULL_SCREEN, PRESENTATION_MODE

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
                    if (!Enum.TryParse<Key>(part, true, out var k)) return null;
                    key = k;
                    break;
            }
        }
        return key is null || mods == MOD_NOREPEAT ? null : (mods, (uint)KeyInterop.VirtualKeyFromKey(key.Value));
    }
}
