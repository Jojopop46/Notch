using System.Net;
using Notch.Core;

namespace Notch.Core.Tests;

public class WeatherTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("notch-weather").FullName;
    string Cache => Path.Combine(dir, "weather-cache.json");
    public void Dispose() => Directory.Delete(dir, true);

    static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage r, CancellationToken c) =>
            Task.FromResult(respond(r));
    }

    static HttpClient Ok(string body) =>
        new(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) }));

    static HttpClient Offline() =>
        new(new FakeHandler(_ => throw new HttpRequestException("sin red")));

    [Fact]
    public void ParseForecast_ReadsTempAnd3Days()
    {
        var w = OpenMeteo.ParseForecast(Fixture("forecast.json"));
        Assert.Equal(23.1, w.Temp);
        Assert.Equal(0, w.Code);
        Assert.Equal(3, w.Days.Length);
        Assert.Equal(new DateOnly(2026, 12, 9), w.Days[1].Date);
        Assert.Equal(24.4, w.Days[1].Max);
        Assert.Equal(9.1, w.Days[1].Min);
        Assert.Equal(2, w.Days[1].Code);
    }

    [Fact]
    public void ParseForecast_ReadsHours()
    {
        var w = OpenMeteo.ParseForecast(Fixture("forecast-hourly.json"));
        Assert.Equal(12, w.Hours!.Length);
        Assert.Equal(new DateTime(2026, 12, 9, 17, 0, 0), w.Hours[2].Time);
        Assert.Equal(23.3, w.Hours[2].Temp);
        Assert.Equal(61, w.Hours[2].Code);
        Assert.Equal(70, w.Hours[2].RainChance);
        Assert.Equal(0, w.Hours[5].RainChance); // null en la API
    }

    [Fact]
    public void ParseForecast_WithoutHourly_HasNoHours() =>
        Assert.Empty(OpenMeteo.ParseForecast(Fixture("forecast.json")).Hours!);

    [Fact]
    public void RainSoon_FindsFirstRainyHourWithinThreeHours()
    {
        var w = OpenMeteo.ParseForecast(Fixture("forecast-hourly.json"));
        Assert.Equal(new DateTime(2026, 12, 9, 17, 0, 0), WeatherAlerts.RainSoon(w, new DateTime(2026, 12, 9, 15, 20, 0))!.Time);
        Assert.Null(WeatherAlerts.RainSoon(w, new DateTime(2026, 12, 9, 19, 30, 0))); // ya pasó y no vuelve a llover
        Assert.Null(WeatherAlerts.RainSoon(w with { Hours = null }, new DateTime(2026, 12, 9, 15, 20, 0))); // caché antigua
    }

    [Fact]
    public void ParseGeocode_ReadsFirstResult()
    {
        var g = OpenMeteo.ParseGeocode(Fixture("geocode.json"));
        Assert.Equal(("Lima", -12.04318, -77.02824), g);
    }

    [Fact]
    public void ParseGeocode_Empty_ReturnsNull() =>
        Assert.Null(OpenMeteo.ParseGeocode(Fixture("geocode-empty.json")));

    [Fact]
    public async Task GetAsync_Online_SavesCache()
    {
        var w = await new WeatherService(Ok(Fixture("forecast.json")), Cache).GetAsync(19.4, -99.1, false);
        Assert.Equal(23.1, w!.Temp);
        Assert.True(File.Exists(Cache));
    }

    [Fact]
    public async Task GetAsync_NetworkFails_ReturnsCache()
    {
        await new WeatherService(Ok(Fixture("forecast.json")), Cache).GetAsync(19.4, -99.1, false);
        var w = await new WeatherService(Offline(), Cache).GetAsync(19.4, -99.1, false);
        Assert.Equal(23.1, w!.Temp);
    }

    [Fact]
    public async Task GetAsync_NoNetworkNoCache_ReturnsNull() =>
        Assert.Null(await new WeatherService(Offline(), Cache).GetAsync(19.4, -99.1, false));

    [Fact]
    public async Task GetAsync_ServerError_ReturnsNullWithoutCache()
    {
        var http = new HttpClient(new FakeHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)));
        Assert.Null(await new WeatherService(http, Cache).GetAsync(19.4, -99.1, false));
    }

    [Fact]
    public async Task FindCityAsync_Unknown_ReturnsNull() =>
        Assert.Null(await new WeatherService(Ok(Fixture("geocode-empty.json")), Cache).FindCityAsync("asdfgh"));

    [Fact]
    public async Task FindCityAsync_Offline_ThrowsSoCallerCanSayNoConnection() =>
        await Assert.ThrowsAsync<HttpRequestException>(() => new WeatherService(Offline(), Cache).FindCityAsync("Lima"));

    [Fact]
    public void ParseGeocode_ResultsNotArray_ReturnsNull() =>
        Assert.Null(OpenMeteo.ParseGeocode("{\"results\":{}}"));

    [Fact]
    public async Task GetAsync_CacheNotWritable_StillReturnsWeather()
    {
        Directory.CreateDirectory(Cache); // una carpeta con el nombre del archivo: escribir falla
        var w = await new WeatherService(Ok(Fixture("forecast.json")), Cache).GetAsync(19.4, -99.1, false);
        Assert.Equal(23.1, w!.Temp);
    }

    [Fact]
    public void WeatherIcon_KnownAndUnknownCodes()
    {
        Assert.NotEqual(WeatherIcon.For(0), WeatherIcon.For(95));
        Assert.False(string.IsNullOrEmpty(WeatherIcon.For(12345)));
    }
}
