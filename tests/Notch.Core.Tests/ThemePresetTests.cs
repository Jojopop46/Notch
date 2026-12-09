using Notch.Core;

namespace Notch.Core.Tests;

public class ThemePresetTests
{
    [Fact]
    public void Apply_ChangesLookButKeepsSizes()
    {
        var mine = Theme.Default with { Width = 420, ExpandedHeight = 300, FontFamily = "Consolas" };
        var neon = ThemePreset.All.Single(p => p.Id == "neon");
        var t = neon.Apply(mine);
        Assert.Equal(neon.Accent, t.Accent);
        Assert.Equal(neon.Background, t.Background);
        Assert.Equal((420, 300, "Consolas"), (t.Width, t.ExpandedHeight, t.FontFamily));
    }

    [Fact]
    public void AllPresets_AreValidThemes()
    {
        Assert.True(ThemePreset.All.Count >= 4);
        foreach (var p in ThemePreset.All)
        {
            var t = p.Apply(Theme.Default);
            Assert.Equal(t, t.Sanitize());
            Assert.True(p.Matches(t));
        }
    }

    [Fact]
    public void EveryPreset_HasTranslatedName()
    {
        foreach (var p in ThemePreset.All) Assert.NotEqual(p.Id, p.Name); // sin texto en CoreText.resx se mostraría el id
        Assert.Equal("Neón", ThemePreset.All.Single(p => p.Id == "neon").Name);
    }

    [Fact]
    public void Matches_FalseAfterCustomColor() =>
        Assert.False(ThemePreset.All[0].Matches(ThemePreset.All[0].Apply(Theme.Default) with { Accent = "#123456" }));

    [Fact]
    public void Normalize_FillsNewFieldsFromOldSettings()
    {
        var old = AppSettings.Default with { MutedApps = null! };
        var n = old.Normalize();
        Assert.Empty(n.MutedApps);
        Assert.True(AppSettings.Default.PulseOnEvents);
    }

    [Fact]
    public void Equals_ComparesMutedAppsByContent() =>
        Assert.Equal(AppSettings.Default with { MutedApps = ["Outlook"] }, AppSettings.Default with { MutedApps = ["Outlook"] });
}
