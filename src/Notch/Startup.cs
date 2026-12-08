using Microsoft.Win32;

namespace Notch;

static class Startup
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static bool IsEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(Strings.AppName) is string;
    }

    public static void Set(bool on)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) k.SetValue(Strings.AppName, $"\"{Environment.ProcessPath}\"");
        else k.DeleteValue(Strings.AppName, throwOnMissingValue: false);
    }
}
