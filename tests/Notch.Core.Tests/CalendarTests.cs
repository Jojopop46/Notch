using Notch.Core;

namespace Notch.Core.Tests;

public class CalendarTests
{
    static string Ics => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "calendar.ics"));
    // 9 dic 2026, 18:00 UTC (12:00 en Ciudad de México)
    static readonly DateTime Now = new DateTime(2026, 12, 9, 18, 0, 0, DateTimeKind.Utc).ToLocalTime();

    [Fact]
    public void Upcoming_ExpandsRepeatsSkipsExceptionsAndPast()
    {
        var items = CalendarFeed.Upcoming(Ics, Now, TimeSpan.FromDays(7));
        Assert.Equal(["Dentista", "Día libre", "Reunión semanal", "Reunión semanal"], items.Take(4).Select(i => i.Title));
        Assert.DoesNotContain(items, i => i.Title == "Ya pasó");
        // la reunión del miércoles 9 está excluida (EXDATE); la siguiente es el lunes 14 a las 16:00 UTC
        Assert.Equal(new DateTime(2026, 12, 14, 16, 0, 0, DateTimeKind.Utc), items.First(i => i.Title == "Reunión semanal").Start.ToUniversalTime());
        Assert.True(items.Single(i => i.Title == "Día libre").AllDay);
        Assert.All(items, i => Assert.True(i.End > Now));
    }

    [Fact]
    public void Upcoming_IncludesEventInProgress()
    {
        var during = new DateTime(2026, 12, 9, 20, 30, 0, DateTimeKind.Utc).ToLocalTime();
        Assert.Equal("Dentista", CalendarFeed.Upcoming(Ics, during, TimeSpan.FromHours(1))[0].Title);
    }

    [Theory]
    [InlineData("webcal://calendar.google.com/x/basic.ics", "https://calendar.google.com/x/basic.ics")]
    [InlineData("  https://calendar.google.com/x/basic.ics ", "https://calendar.google.com/x/basic.ics")]
    [InlineData("http://inseguro.com/a.ics", null)]
    [InlineData("hola", null)]
    [InlineData("", null)]
    public void NormalizeUrl_OnlyHttps(string input, string? expected) => Assert.Equal(expected, CalendarFeed.NormalizeUrl(input));

    [Fact]
    public void Upcoming_InvalidText_Throws() =>
        Assert.ThrowsAny<FormatException>(() => CalendarFeed.Upcoming("<html>no es un calendario</html>", Now, TimeSpan.FromDays(1)));

    [Fact]
    public void Soon_PicksTimedEventWithinWindow()
    {
        var t = new DateTime(2026, 12, 9, 12, 0, 0);
        CalendarItem[] items = [new("Feriado", t.Date, t.Date.AddDays(1), true), new("Café", t.AddMinutes(40), t.AddMinutes(70), false), new("Cena", t.AddHours(8), t.AddHours(9), false)];
        Assert.Equal("Café", CalendarFeed.Soon(items, t, TimeSpan.FromHours(1))!.Title); // el de todo el día no cuenta
        Assert.Null(CalendarFeed.Soon(items, t, TimeSpan.FromMinutes(30)));
        Assert.Equal("Café", CalendarFeed.Soon(items, t.AddMinutes(50), TimeSpan.FromHours(1))!.Title); // en curso
        Assert.Null(CalendarFeed.Soon(items, t.AddMinutes(75), TimeSpan.FromHours(1)));
    }
}
