using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Notch.Core;

namespace Notch.Modules;

sealed class WeatherModule : INotchModule
{
    public string Id => "weather";
    public string Title => Strings.Weather;
    public string Icon => "";
    public UIElement Compact { get; }
    public UIElement Expanded { get; }
    public bool HasCompactContent => true; // siempre muestra al menos la hora
    public bool KeepsOpen => false;
    public event Action? CompactChanged { add { } remove { } }

    static readonly FontFamily Symbols = new("Segoe UI Symbol");
    readonly WeatherService service;
    readonly DispatcherTimer refresh = new() { Interval = TimeSpan.FromMinutes(30) };
    readonly DispatcherTimer clockTimer = new() { Interval = TimeSpan.FromSeconds(10) };
    readonly TextBlock compactClock = Ui.Text(size: 13, weight: FontWeights.SemiBold);
    readonly TextBlock compactIcon = Ui.Text(size: 13);
    readonly TextBlock compactTemp = Ui.Text(size: 13);
    readonly TextBlock header = Ui.Header(Strings.Weather.ToUpperInvariant());
    readonly TextBlock bigIcon = Ui.Text(size: 34);
    readonly TextBlock bigTemp = Ui.Text(size: 30, weight: FontWeights.Light);
    readonly TextBlock desc = Ui.Text(size: 12, dim: true);
    readonly StackPanel days = new() { Margin = new Thickness(0, 10, 0, 0) };
    readonly TextBlock message = Ui.Text(size: 12, dim: true);
    AppSettings s = AppSettings.Default;

    public WeatherModule(HttpClient http)
    {
        service = new WeatherService(http, Paths.WeatherCache);
        compactIcon.FontFamily = bigIcon.FontFamily = Symbols;
        compactIcon.Margin = new Thickness(12, 0, 4, 0);
        Compact = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { compactClock, compactIcon, compactTemp },
        };
        message.TextWrapping = TextWrapping.Wrap;
        var now = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 0),
            Children = { bigIcon, new StackPanel { Margin = new Thickness(10, 0, 0, 0), Children = { bigTemp, desc } } },
        };
        Expanded = new StackPanel { Children = { header, now, days, message } };
        refresh.Tick += async (_, _) => await Load();
        clockTimer.Tick += (_, _) => compactClock.Text = DateTime.Now.ToString("HH:mm");
        compactClock.Text = DateTime.Now.ToString("HH:mm");
    }

    public void Start() { refresh.Start(); clockTimer.Start(); }
    public void Stop() { refresh.Stop(); clockTimer.Stop(); }

    bool loadedOnce;
    int loadId;

    public async void OnSettingsChanged(AppSettings settings)
    {
        // Solo se pide el clima si cambió el lugar o las unidades, no en cada paso de un deslizador.
        var changed = !loadedOnce || settings.Latitude != s.Latitude || settings.Longitude != s.Longitude || settings.Fahrenheit != s.Fahrenheit || settings.City != s.City;
        s = settings;
        header.Text = string.IsNullOrEmpty(s.City) ? Strings.Weather.ToUpperInvariant() : $"{Strings.Weather.ToUpperInvariant()} · {s.City}";
        if (changed) await Load();
    }

    async Task Load()
    {
        loadedOnce = true;
        var id = ++loadId;
        if (string.IsNullOrEmpty(s.City)) { Show(null, Strings.SetCity); return; }
        var w = await service.GetAsync(s.Latitude, s.Longitude, s.Fahrenheit);
        if (id != loadId) return; // una carga más nueva ya está en camino: no pintar datos viejos
        Show(w, Strings.NoWeather);
        // Sin datos (p. ej. arrancó sin red): reintentar a los 5 min en vez de esperar 30.
        refresh.Interval = w is null ? TimeSpan.FromMinutes(5) : TimeSpan.FromMinutes(30);
    }

    void Show(WeatherNow? w, string emptyMessage)
    {
        days.Children.Clear();
        if (w is null)
        {
            bigIcon.Text = bigTemp.Text = desc.Text = compactIcon.Text = compactTemp.Text = "";
            message.Text = emptyMessage;
            return;
        }
        message.Text = "";
        var unit = s.Fahrenheit ? "°F" : "°C";
        compactIcon.Text = bigIcon.Text = WeatherIcon.For(w.Code);
        compactTemp.Text = $"{w.Temp:0}°";
        bigTemp.Text = $"{w.Temp:0}{unit}";
        desc.Text = WeatherIcon.Describe(w.Code);
        var culture = System.Globalization.CultureInfo.CurrentUICulture;
        foreach (var d in w.Days)
        {
            var icon = Ui.Text(WeatherIcon.For(d.Code), 13);
            icon.FontFamily = Symbols;
            icon.Width = 24;
            var name = Ui.Text(d.Date == DateOnly.FromDateTime(DateTime.Today) ? Strings.Today : culture.TextInfo.ToTitleCase(d.Date.ToString("ddd", culture)), 12);
            name.Width = 44;
            days.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Margin = new Thickness(0, 2, 0, 2),
                Children = { name, icon, Ui.Text($"{d.Max:0}° / {d.Min:0}°", 12, dim: true) },
            });
        }
    }
}
