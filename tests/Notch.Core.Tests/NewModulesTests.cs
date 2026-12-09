using Notch.Core;

namespace Notch.Core.Tests;

public class NewModulesTests
{
    [Fact]
    public void Clipboard_NewestFirst_NoDuplicates_Capped()
    {
        var h = new ClipboardHistory(3);
        Assert.True(h.Add("a"));
        h.Add("b");
        h.Add("a"); // repetido: sube arriba, no se duplica
        Assert.Equal(["a", "b"], h.Items);
        h.Add("c");
        h.Add("d");
        Assert.Equal(["d", "c", "a"], h.Items);
    }

    [Fact]
    public void Clipboard_IgnoresBlankAndHuge()
    {
        var h = new ClipboardHistory();
        Assert.False(h.Add("   "));
        Assert.False(h.Add(new string('x', ClipboardHistory.MaxLength + 1)));
        Assert.Empty(h.Items);
    }

    [Fact]
    public void DeviceUse_OnlyActiveEntries()
    {
        var inUse = DeviceUse.InUse([
            new("C:#Program Files#Zoom#bin#Zoom.exe", 200, 0),            // en uso
            new("C:#Program Files#Waterfox#waterfox.exe", 100, 150),      // ya terminó
            new("Microsoft.WindowsCamera_8wekyb3d8bbwe", 300, 0),          // app de la Store, en uso
            new("C:#Apps#zoom.exe", 250, 0),                               // mismo nombre: una sola vez
            new("Nunca.Usada_123", 0, 0),
        ]);
        Assert.Equal(["WindowsCamera", "zoom"], inUse); // el uso más reciente primero
    }

    [Fact]
    public void Settings_LaunchersDefaultToEmpty()
    {
        var s = (AppSettings.Default with { Launchers = null! }).Normalize();
        Assert.Empty(s.Launchers);
        Assert.NotEqual(s, s with { Launchers = ["C:/Windows"] });
    }
}
