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
        Assert.Single(Directory.GetFiles(dir, "s.bad-*.json"));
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
    public void Layout_Auto_UsesTabsOnlyAboveThreeModules()
    {
        Assert.False(NotchLayout.UseTabs("auto", 3));
        Assert.True(NotchLayout.UseTabs("auto", 4));
        Assert.True(NotchLayout.UseTabs("tabs", 1));
        Assert.False(NotchLayout.UseTabs("columns", 6));
    }

    [Fact]
    public void Normalize_UnknownLayout_BecomesAuto()
    {
        File.WriteAllText(P("s.json"), "{\"Layout\":\"rara\"}");
        Assert.Equal("auto", JsonStore.Load(P("s.json"), AppSettings.Default).Normalize().Layout);
        File.WriteAllText(P("s.json"), "{}");
        Assert.Equal("auto", JsonStore.Load(P("s.json"), AppSettings.Default).Normalize().Layout);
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
    public void ThemeImport_OldFileWithoutForeground_UsesWhite()
    {
        // Tema exportado con la 1.0/1.1, antes de existir el color de texto.
        File.WriteAllText(P("t.json"), "{\"Width\":360,\"Height\":36,\"ExpandedWidth\":680,\"ExpandedHeight\":250,\"CornerRadius\":18,\"Background\":\"#000000\",\"Opacity\":1,\"Accent\":\"#4F8CFF\",\"FontFamily\":\"Segoe UI Variable\",\"AnimationMs\":220}");
        Assert.Equal("#FFFFFF", ThemeFile.Import(P("t.json")).Foreground);
    }

    [Fact]
    public void Sanitize_EmptyForeground_UsesWhite() =>
        Assert.Equal("#FFFFFF", (Theme.Default with { Foreground = " " }).Sanitize().Foreground);

    [Fact]
    public void LightPreset_HasDarkText()
    {
        var light = ThemePreset.All.Single(p => p.Id == "light").Apply(Theme.Default);
        Assert.NotEqual("#FFFFFF", light.Foreground);
        Assert.Equal("#FFFFFF", ThemePreset.All[0].Apply(light).Foreground); // volver a uno oscuro restaura el texto blanco
    }

    [Fact]
    public void ScreenPicker_OutOfRange_ReturnsPrimary()
    {
        Assert.Equal(0, ScreenPicker.Pick(3, 1, primary: 0));
        Assert.Equal(1, ScreenPicker.Pick(-1, 2, primary: 1)); // el principal no siempre es el índice 0
        Assert.Equal(2, ScreenPicker.Pick(5, 3, primary: 2));
        Assert.Equal(1, ScreenPicker.Pick(1, 2, primary: 0));
    }

    [Fact]
    public void Load_LockedFile_ReturnsDefaultWithoutThrowing()
    {
        File.WriteAllText(P("s.json"), "{}");
        using var lockIt = new FileStream(P("s.json"), FileMode.Open, FileAccess.Read, FileShare.None);
        Assert.Equal(AppSettings.Default, JsonStore.Load(P("s.json"), AppSettings.Default));
    }

    [Fact]
    public void Normalize_InvalidThemeValues_FallBackToUsableValues()
    {
        File.WriteAllText(P("s.json"), "{\"Theme\":{\"Width\":0,\"CornerRadius\":-5,\"Opacity\":0}}");
        var t = JsonStore.Load(P("s.json"), AppSettings.Default).Normalize().Theme;
        Assert.Equal(Theme.Default.Width, t.Width);
        Assert.Equal(Theme.Default.Height, t.Height);
        Assert.Equal(Theme.Default.ExpandedWidth, t.ExpandedWidth);
        Assert.Equal(0, t.CornerRadius);
        Assert.Equal(Theme.Default.Opacity, t.Opacity);
        Assert.Equal(Theme.Default.FontFamily, t.FontFamily);
        Assert.Equal(Theme.Default.Background, t.Background);
        Assert.Equal(Theme.Default.Accent, t.Accent);
    }

    [Fact]
    public void ThemeImport_InvalidNumbers_AreSanitized()
    {
        File.WriteAllText(P("t.json"), System.Text.Json.JsonSerializer.Serialize(Theme.Default with { Width = -10, AnimationMs = 999999 }));
        var t = ThemeFile.Import(P("t.json"));
        Assert.Equal(Theme.Default.Width, t.Width);
        Assert.Equal(2000, t.AnimationMs);
    }

    [Fact]
    public void Sanitize_UnknownShape_UsesNotch()
    {
        Assert.Equal("notch", (Theme.Default with { Shape = "triangulo" }).Sanitize().Shape);
        Assert.Equal("island", (Theme.Default with { Shape = "island", Glow = true }).Sanitize().Shape);
        Assert.True((Theme.Default with { Glow = true }).Sanitize().Glow);
    }

    [Fact]
    public void Normalize_UnknownEdgeOrAlign_UsesTopCenter()
    {
        var s = (AppSettings.Default with { Edge = "lado", Align = null! }).Normalize();
        Assert.Equal(("top", "center"), (s.Edge, s.Align));
        Assert.Equal("bottom", (AppSettings.Default with { Edge = "bottom" }).Normalize().Edge);
        Assert.NotEqual(AppSettings.Default, AppSettings.Default with { Align = "left" });
    }
}
