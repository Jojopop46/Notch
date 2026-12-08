namespace Notch.Tests;

public class HotkeyTests
{
    const uint NoRepeat = 0x4000, Alt = 0x1, Ctrl = 0x2, Shift = 0x4, Win = 0x8;

    [Fact]
    public void Default_CtrlAltN() => Assert.Equal((NoRepeat | Ctrl | Alt, 0x4Eu), Win32.ParseHotkey("Ctrl+Alt+N"));

    [Fact]
    public void CaseAndSpacesDoNotMatter() => Assert.Equal((NoRepeat | Win | Shift, 0x20u), Win32.ParseHotkey(" win + SHIFT + space "));

    [Fact]
    public void Digit_MapsToNumberKey() => Assert.Equal((NoRepeat | Ctrl, 0x33u), Win32.ParseHotkey("Ctrl+3"));

    [Theory]
    [InlineData("N")]            // sin modificador: robaría la tecla al escribir
    [InlineData("Ctrl+Alt")]     // sin tecla
    [InlineData("Ctrl+Foo")]     // tecla inexistente
    [InlineData("Ctrl+12")]      // número que Enum.TryParse aceptaría como valor
    [InlineData("")]
    public void Invalid_ReturnsNull(string text) => Assert.Null(Win32.ParseHotkey(text));
}
