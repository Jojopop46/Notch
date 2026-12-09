using Microsoft.Win32;

namespace Notch;

static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(App.AppName) is string;
    }

    public static void Set(bool on)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue(App.AppName, $"\"{Environment.ProcessPath}\"");
        else k.DeleteValue(App.AppName, throwOnMissingValue: false);
    }
}
