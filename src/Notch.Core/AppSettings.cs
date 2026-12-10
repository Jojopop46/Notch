namespace Notch.Core;

public record AppSettings(
    Theme Theme, int MonitorIndex, double OffsetX, string[] Modules,
    bool OpenOnHover, string Hotkey, string City, double Latitude, double Longitude,
    bool Fahrenheit, bool HideInFullscreen, bool StartWithWindows, string Layout = "auto",
    int PomodoroWork = 25, int PomodoroBreak = 5,
    bool PulseOnEvents = true, string[] MutedApps = null!, bool PomodoroAuto = false, string[] Launchers = null!,
    string CalendarSecret = "", string Edge = "top", string Align = "center")
{
    public static AppSettings Default { get; } = new(
        Theme.Default, 0, 0, ["music", "weather", "notes"],
        true, "Ctrl+Alt+N", "", 0, 0, false, true, false, "auto", 25, 5, true, [], false, [], "", "top", "center");

    static int Minutes(int v, int fallback) => v <= 0 ? fallback : Math.Min(v, 180);

    /// <summary>Rellena con valores por defecto los campos que faltan en ajustes de versiones anteriores.</summary>
    public AppSettings Normalize() => this with
    {
        Theme = (Theme ?? Theme.Default).Sanitize(),
        Modules = Modules ?? Default.Modules,
        Hotkey = string.IsNullOrWhiteSpace(Hotkey) ? Default.Hotkey : Hotkey,
        City = City ?? "",
        Layout = NotchLayout.All.Contains(Layout) ? Layout : "auto",
        PomodoroWork = Minutes(PomodoroWork, 25),
        PomodoroBreak = Minutes(PomodoroBreak, 5),
        MutedApps = MutedApps ?? [],
        Launchers = Launchers ?? [],
        CalendarSecret = CalendarSecret ?? "",
        Edge = Placement.Edges.Contains(Edge) ? Edge : "top",
        Align = Placement.Aligns.Contains(Align) ? Align : "center",
    };

    // Los records comparan arrays por referencia; Modules se compara por contenido.
    public virtual bool Equals(AppSettings? o) =>
        o is not null && Theme == o.Theme && MonitorIndex == o.MonitorIndex && OffsetX == o.OffsetX
        && Modules.SequenceEqual(o.Modules) && OpenOnHover == o.OpenOnHover && Hotkey == o.Hotkey
        && City == o.City && Latitude == o.Latitude && Longitude == o.Longitude
        && Fahrenheit == o.Fahrenheit && HideInFullscreen == o.HideInFullscreen
        && StartWithWindows == o.StartWithWindows && Layout == o.Layout
        && PomodoroWork == o.PomodoroWork && PomodoroBreak == o.PomodoroBreak
        && PulseOnEvents == o.PulseOnEvents && (MutedApps ?? []).SequenceEqual(o.MutedApps ?? [])
        && PomodoroAuto == o.PomodoroAuto && (Launchers ?? []).SequenceEqual(o.Launchers ?? [])
        && CalendarSecret == o.CalendarSecret && Edge == o.Edge && Align == o.Align;

    public override int GetHashCode() => HashCode.Combine(Theme, City, Hotkey, Modules.Length);
}

/// <summary>Cómo se reparten los módulos con la notch abierta.</summary>
public static class NotchLayout
{
    public static readonly string[] All = ["auto", "columns", "tabs"];

    /// <summary>"auto": columnas hasta 3 módulos (caben lado a lado); con más, pestañas.</summary>
    public static bool UseTabs(string layout, int moduleCount) =>
        layout == "tabs" || (layout == "auto" && moduleCount > 3);
}

public static class Paths
{
    public static string Root
    {
        get
        {
            var p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Notch");
            Directory.CreateDirectory(p);
            return p;
        }
    }

    public static string Settings => Path.Combine(Root, "settings.json");
    public static string Notes => Path.Combine(Root, "notes.json");
    public static string WeatherCache => Path.Combine(Root, "weather-cache.json");
    public static string PomodoroLog => Path.Combine(Root, "pomodoro.json");
    public static string Themes => Directory.CreateDirectory(Path.Combine(Root, "themes")).FullName;
}
