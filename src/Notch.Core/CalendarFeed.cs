using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace Notch.Core;

/// <summary>Un evento ya expandido (las repeticiones salen como eventos separados), en hora local.</summary>
public record CalendarItem(string Title, DateTime Start, DateTime End, bool AllDay);

/// <summary>Lee un calendario en formato iCal (la "dirección secreta" de Google Calendar, Outlook, etc.).</summary>
public static class CalendarFeed
{
    /// <summary>https://… o webcal://… → https://…; null si no es una dirección segura válida.</summary>
    public static string? NormalizeUrl(string url)
    {
        url = url.Trim();
        if (url.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) url = "https://" + url[9..];
        return Uri.TryCreate(url, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps ? u.ToString() : null;
    }

    /// <summary>El evento con hora (no de todo el día) en curso o que empieza dentro de window; null si no hay.</summary>
    public static CalendarItem? Soon(IEnumerable<CalendarItem> items, DateTime now, TimeSpan window) =>
        items.FirstOrDefault(i => !i.AllDay && i.End > now && i.Start - now <= window);

    /// <summary>Eventos que aún no terminan y empiezan antes de now + window, en orden. Lanza FormatException si no es iCal.</summary>
    public static IReadOnlyList<CalendarItem> Upcoming(string ics, DateTime now, TimeSpan window, int max = 30)
    {
        if (!ics.TrimStart().StartsWith("BEGIN:VCALENDAR", StringComparison.OrdinalIgnoreCase)) throw new FormatException("No es un calendario iCal");
        Calendar cal;
        try { cal = Calendar.Load(ics) ?? throw new FormatException("Calendario vacío"); }
        catch (Exception e) when (e is not FormatException) { throw new FormatException("Calendario no válido", e); }

        var from = new CalDateTime(now.ToUniversalTime().AddDays(-2), "UTC"); // eventos largos que empezaron antes y siguen
        var to = now + window;
        var items = new List<CalendarItem>();
        foreach (var o in cal.GetOccurrences<CalendarEvent>(from))
        {
            var start = o.Period.StartTime.AsUtc.ToLocalTime();
            if (start >= to) break; // vienen en orden
            var ev = (CalendarEvent)o.Source;
            var allDay = !o.Period.StartTime.HasTime;
            DateTime end;
            if (allDay) // fechas sin hora: valen en el día local, sin convertir zonas
            {
                start = o.Period.StartTime.Value;
                end = o.Period.EffectiveEndTime?.Value ?? start.AddDays(1);
            }
            else end = o.Period.EffectiveEndTime?.AsUtc.ToLocalTime() ?? start;
            if (end <= now) continue;
            items.Add(new(string.IsNullOrWhiteSpace(ev.Summary) ? "—" : ev.Summary.Trim(), start, end, allDay));
            if (items.Count >= max) break;
        }
        return items;
    }
}
