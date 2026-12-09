using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Notch.Core;

namespace Notch.Modules;

/// <summary>Próximos eventos de un calendario iCal (dirección secreta de Google Calendar, Outlook…).
/// Con un evento a menos de una hora, la notch cerrada muestra cuánto falta.</summary>
sealed class CalendarModule(HttpClient http) : INotchModule
{
    public string Id => "calendar";
    public string Title => Strings.Calendar;
    public string Icon => "";
    public UIElement Compact => compact ??= BuildCompact();
    public UIElement Expanded => expanded ??= BuildExpanded();
    public bool HasCompactContent => Soon() is not null;
    public bool KeepsOpen => false;
    public event Action? CompactChanged;
    public event Action? Attention;

    static readonly TimeSpan SoonWindow = TimeSpan.FromHours(1);
    readonly DispatcherTimer fetch = new() { Interval = TimeSpan.FromMinutes(15) };
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromSeconds(30) };
    readonly TextBlock compactText = Ui.Text(size: 13);
    readonly StackPanel rows = new();
    readonly HashSet<(string, DateTime)> alerted = [];
    UIElement? compact, expanded;
    IReadOnlyList<CalendarItem> items = [];
    string url = "", message = Strings.CalendarSetup;
    bool hadSoon, started;
    int loadId;

    UIElement BuildCompact()
    {
        compactText.MaxWidth = 320;
        compactText.TextTrimming = TextTrimming.CharacterEllipsis;
        var icon = new TextBlock { Text = Icon, FontFamily = new System.Windows.Media.FontFamily("Segoe MDL2 Assets"), FontSize = 13, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        icon.Themed(TextBlock.ForegroundProperty, "Accent");
        return new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { icon, compactText },
        };
    }

    UIElement BuildExpanded()
    {
        var head = Ui.Header(Strings.Calendar.ToUpperInvariant());
        head.Margin = new Thickness(0, 0, 0, 8);
        Render();
        return new StackPanel { Children = { head, rows } };
    }

    public void Start()
    {
        if (started) return;
        started = true;
        fetch.Tick += async (_, _) => await Load();
        tick.Tick += (_, _) => Render();
        fetch.Start();
        tick.Start();
        _ = Load();
    }

    public void Stop() { fetch.Stop(); tick.Stop(); started = false; }

    public void OnSettingsChanged(AppSettings s)
    {
        var next = Secrets.Unprotect(s.CalendarSecret);
        if (next == url) return;
        url = next;
        items = [];
        _ = Load();
    }

    async Task Load()
    {
        var id = ++loadId;
        if (url.Length == 0) { message = Strings.CalendarSetup; items = []; Render(); return; }
        try
        {
            var ics = await http.GetStringAsync(url);
            var now = DateTime.Now;
            var found = await Task.Run(() => CalendarFeed.Upcoming(ics, now, DateTime.Today.AddDays(2) - now));
            if (id != loadId) return; // cambió la dirección mientras se descargaba
            (items, message) = (found, "");
            fetch.Interval = TimeSpan.FromMinutes(15);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException or FormatException)
        {
            // Sin red o dirección rota: se conservan los últimos eventos y se reintenta antes.
            if (id != loadId) return;
            message = Strings.CalendarError;
            fetch.Interval = TimeSpan.FromMinutes(5);
        }
        Render();
    }

    CalendarItem? Soon() => CalendarFeed.Soon(items, DateTime.Now, SoonWindow);

    internal static string Countdown(TimeSpan left) =>
        left <= TimeSpan.Zero ? Strings.Now
        : left.TotalMinutes < 60 ? string.Format(Strings.InMinutes, Math.Max(1, (int)Math.Ceiling(left.TotalMinutes)))
        : string.Format(Strings.InHours, (int)left.TotalHours, left.Minutes);

    void Render()
    {
        var now = DateTime.Now;
        var soon = Soon();
        compactText.Text = soon is null ? "" : $"{soon.Title} · {Countdown(soon.Start - now)}";
        if (soon is not null && soon.Start > now && soon.Start - now <= TimeSpan.FromMinutes(5) && alerted.Add((soon.Title, soon.Start)))
            Attention?.Invoke();
        if (hadSoon != (soon is not null)) { hadSoon = soon is not null; CompactChanged?.Invoke(); }

        rows.Children.Clear();
        var upcoming = items.Where(i => i.End > now).Take(6).ToList();
        var shownTomorrow = false;
        foreach (var i in upcoming)
        {
            if (!shownTomorrow && i.Start.Date > DateTime.Today)
            {
                shownTomorrow = true;
                var label = Ui.Text(Strings.Tomorrow, 11, dim: true);
                label.Margin = new Thickness(0, 4, 0, 4);
                rows.Children.Add(label);
            }
            var when = Ui.Text(i.AllDay ? Strings.AllDay : i.Start <= now ? Strings.Now : i.Start.ToString("HH:mm"), 12, dim: !(i.Start <= now && !i.AllDay));
            when.Width = 74;
            var title = Ui.Text(i.Title, 12);
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            rows.Children.Add(new DockPanel { Margin = new Thickness(0, 0, 0, 5), Children = { when, title } });
            DockPanel.SetDock(when, Dock.Left);
        }
        var note = upcoming.Count == 0 ? (message.Length > 0 ? message : Strings.CalendarEmpty) : message;
        if (note.Length > 0)
        {
            var t = Ui.Text(note, 12, dim: true);
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(0, 4, 0, 0);
            rows.Children.Add(t);
        }
    }
}
