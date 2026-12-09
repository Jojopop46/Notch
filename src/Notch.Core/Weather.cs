using System.Globalization;
using System.Text.Json;

namespace Notch.Core;

public record DayForecast(DateOnly Date, double Max, double Min, int Code);
public record HourForecast(DateTime Time, double Temp, int Code, int RainChance);
/// <summary>Hours es null en la caché de versiones anteriores.</summary>
public record WeatherNow(double Temp, int Code, DayForecast[] Days, DateTime Fetched, HourForecast[]? Hours = null);
record WeatherCache(double Lat, double Lon, bool Fahrenheit, WeatherNow Weather);

public static class OpenMeteo
{
    public static string ForecastUrl(double lat, double lon, bool fahrenheit) => string.Create(CultureInfo.InvariantCulture,
        $"https://api.open-meteo.com/v1/forecast?latitude={lat}&longitude={lon}&current=temperature_2m,weather_code&hourly=temperature_2m,weather_code,precipitation_probability&forecast_hours=12&daily=weather_code,temperature_2m_max,temperature_2m_min&forecast_days=3&timezone=auto{(fahrenheit ? "&temperature_unit=fahrenheit" : "")}");

    public static string GeocodeUrl(string name) =>
        $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name)}&count=1&language=es";

    public static WeatherNow ParseForecast(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var cur = doc.RootElement.GetProperty("current");
        var d = doc.RootElement.GetProperty("daily");
        var dates = d.GetProperty("time").EnumerateArray().Select(e => DateOnly.Parse(e.GetString()!, CultureInfo.InvariantCulture)).ToArray();
        var codes = d.GetProperty("weather_code").EnumerateArray().Select(e => e.GetInt32()).ToArray();
        var max = d.GetProperty("temperature_2m_max").EnumerateArray().Select(e => e.GetDouble()).ToArray();
        var min = d.GetProperty("temperature_2m_min").EnumerateArray().Select(e => e.GetDouble()).ToArray();
        var days = dates.Select((date, i) => new DayForecast(date, max[i], min[i], codes[i])).ToArray();
        return new WeatherNow(cur.GetProperty("temperature_2m").GetDouble(), cur.GetProperty("weather_code").GetInt32(), days, DateTime.Now, ParseHours(doc.RootElement));
    }

    static HourForecast[] ParseHours(JsonElement root)
    {
        if (!root.TryGetProperty("hourly", out var h)) return [];
        var times = h.GetProperty("time").EnumerateArray().Select(e => DateTime.Parse(e.GetString()!, CultureInfo.InvariantCulture)).ToArray();
        var temps = h.GetProperty("temperature_2m").EnumerateArray().ToArray();
        var codes = h.GetProperty("weather_code").EnumerateArray().ToArray();
        var rain = h.GetProperty("precipitation_probability").EnumerateArray().ToArray();
        static int Int(JsonElement e) => e.ValueKind == JsonValueKind.Number ? e.GetInt32() : 0; // la API manda null a veces
        return times.Select((t, i) => new HourForecast(t, temps[i].ValueKind == JsonValueKind.Number ? temps[i].GetDouble() : double.NaN, Int(codes[i]), Int(rain[i])))
            .Where(x => !double.IsNaN(x.Temp)).ToArray();
    }

    public static (string Name, double Lat, double Lon)? ParseGeocode(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var r) || r.ValueKind != JsonValueKind.Array || r.GetArrayLength() == 0) return null;
        var first = r[0];
        return (first.GetProperty("name").GetString()!, first.GetProperty("latitude").GetDouble(), first.GetProperty("longitude").GetDouble());
    }
}

/// <summary>Clima con caché en disco: sin red devuelve el último dato del mismo lugar, o null.</summary>
public class WeatherService(HttpClient http, string cachePath)
{
    public async Task<WeatherNow?> GetAsync(double lat, double lon, bool fahrenheit)
    {
        try
        {
            var w = OpenMeteo.ParseForecast(await http.GetStringAsync(OpenMeteo.ForecastUrl(lat, lon, fahrenheit)));
            try { JsonStore.Save(cachePath, new WeatherCache(lat, lon, fahrenheit, w)); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } // sin caché, pero el dato está
            return w;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            var c = JsonStore.Load<WeatherCache?>(cachePath, null);
            return c is not null && c.Lat == lat && c.Lon == lon && c.Fahrenheit == fahrenheit ? c.Weather : null;
        }
    }

    /// <summary>Null si la ciudad no existe. Sin conexión lanza HttpRequestException (o TaskCanceledException por tiempo),
    /// para que la interfaz no confunda "sin red" con "ciudad no encontrada".</summary>
    public async Task<(string Name, double Lat, double Lon)?> FindCityAsync(string name)
    {
        var json = await http.GetStringAsync(OpenMeteo.GeocodeUrl(name));
        try { return OpenMeteo.ParseGeocode(json); }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException) { return null; }
    }
}

public static class WeatherAlerts
{
    public static bool IsRain(int code) => code is >= 51 and <= 67 or >= 80 and <= 82 or >= 95 and <= 99;

    /// <summary>Primera hora con lluvia (o probabilidad ≥ 50 %) desde la hora en curso hasta 3 h después; null si no hay.</summary>
    public static HourForecast? RainSoon(WeatherNow w, DateTime now) =>
        (w.Hours ?? []).FirstOrDefault(h => h.Time.AddHours(1) > now && h.Time <= now.AddHours(3) && (IsRain(h.Code) || h.RainChance >= 50));
}

public static class WeatherIcon
{
    // Símbolos de Segoe UI Symbol (WPF no pinta emoji a color). Códigos WMO de Open-Meteo.
    public static string For(int code) => code switch
    {
        0 => "☀",
        1 or 2 => "⛅",
        3 => "☁",
        45 or 48 => "≋",
        >= 51 and <= 67 or >= 80 and <= 82 => "☂",
        >= 71 and <= 77 or 85 or 86 => "❄",
        >= 95 and <= 99 => "⚡",
        _ => "☁",
    };

    public static string Describe(int code) => code switch
    {
        0 => CoreText.Sky_Clear,
        1 or 2 => CoreText.Sky_PartlyCloudy,
        3 => CoreText.Sky_Cloudy,
        45 or 48 => CoreText.Sky_Fog,
        >= 51 and <= 57 => CoreText.Sky_Drizzle,
        >= 61 and <= 67 => CoreText.Sky_Rain,
        >= 71 and <= 77 or 85 or 86 => CoreText.Sky_Snow,
        >= 80 and <= 82 => CoreText.Sky_Showers,
        >= 95 and <= 99 => CoreText.Sky_Storm,
        _ => "—",
    };
}
