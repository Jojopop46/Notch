namespace Notch.Tests;

public class SecretsTests
{
    [Fact]
    public void RoundTrip_AndNotPlainText()
    {
        const string url = "https://calendar.google.com/calendar/ical/secreto/basic.ics";
        var stored = Secrets.Protect(url);
        Assert.DoesNotContain("calendar.google.com", stored);
        Assert.Equal(url, Secrets.Unprotect(stored));
    }

    [Theory]
    [InlineData("")]
    [InlineData("no-es-base64!!")]
    [InlineData("AAAA")]
    public void Unprotect_Garbage_GivesEmpty(string stored) => Assert.Equal("", Secrets.Unprotect(stored));
}
