using Notch.Modules;

namespace Notch.Tests;

public class CalendarCountdownTests
{
    [Theory]
    [InlineData(0, "Ahora")]
    [InlineData(-5, "Ahora")]
    [InlineData(0.3, "en 1 min")]
    [InlineData(12, "en 12 min")]
    [InlineData(59.5, "en 60 min")]
    [InlineData(95, "en 1 h 35 min")]
    public void Countdown_Texts(double minutes, string expected) =>
        Assert.Equal(expected, CalendarModule.Countdown(TimeSpan.FromMinutes(minutes)));
}
