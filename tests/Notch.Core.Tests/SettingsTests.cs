using Notch.Core;

namespace Notch.Core.Tests;

public class SettingsTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("notch-tests").FullName;
    string P(string name) => Path.Combine(dir, name);
    public void Dispose() => Directory.Delete(dir, true);

    [Fact]
    public void Load_MissingFile_ReturnsDefault() =>
        Assert.Equal(AppSettings.Default, JsonStore.Load(P("x.json"), AppSettings.Default));

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var s = AppSettings.Default with { City = "Lima" };
        JsonStore.Save(P("s.json"), s);
        var loaded = JsonStore.Load(P("s.json"), AppSettings.Default);
        Assert.Equal("Lima", loaded.City);
        Assert.Equal(s, loaded);
    }

    [Fact]
    public void Load_Corrupt_ReturnsDefault_AndKeepsBadCopy()
    {
        File.WriteAllText(P("s.json"), "{oops");
        Assert.Equal(AppSettings.Default, JsonStore.Load(P("s.json"), AppSettings.Default));
        Assert.True(File.Exists(P("s.bad.json")));
    }

    [Fact]
    public void Load_OldVersionMissingFields_NormalizesToDefaults()
    {
        File.WriteAllText(P("s.json"), "{\"City\":\"Quito\"}");
        var s = JsonStore.Load(P("s.json"), AppSettings.Default).Normalize();
        Assert.Equal("Quito", s.City);
        Assert.Equal(Theme.Default, s.Theme);
        Assert.Equal(AppSettings.Default.Modules, s.Modules);
        Assert.Equal("Ctrl+Alt+N", s.Hotkey);
    }

    [Fact]
    public void ThemeImport_MissingField_Throws()
    {
        File.WriteAllText(P("t.json"), "{\"Width\":100}");
        Assert.Throws<InvalidDataException>(() => ThemeFile.Import(P("t.json")));
    }

    [Fact]
    public void ThemeImport_Garbage_Throws()
    {
        File.WriteAllText(P("t.json"), "not json");
        Assert.Throws<InvalidDataException>(() => ThemeFile.Import(P("t.json")));
    }

    [Fact]
    public void ThemeExportImport_RoundTrips()
    {
        ThemeFile.Export(P("t.json"), Theme.Default);
        Assert.Equal(Theme.Default, ThemeFile.Import(P("t.json")));
    }

    [Fact]
    public void ScreenPicker_OutOfRange_ReturnsPrimary()
    {
        Assert.Equal(0, ScreenPicker.Pick(3, 1));
        Assert.Equal(0, ScreenPicker.Pick(-1, 2));
        Assert.Equal(1, ScreenPicker.Pick(1, 2));
    }
}
