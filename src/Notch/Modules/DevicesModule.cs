using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using Notch.Core;

namespace Notch.Modules;

/// <summary>Avisa cuando una app usa el micrófono o la cámara, como el punto de color de los teléfonos.</summary>
sealed class DevicesModule : INotchModule
{
    public string Id => "devices";
    public string Title => Strings.Devices;
    public string Icon => "";
    public UIElement Compact { get; }
    public UIElement Expanded { get; }
    public bool HasCompactContent => mic.Count + cam.Count > 0;
    public bool CompactUrgent => HasCompactContent; // privacidad: gana a la música y al reloj
    public bool KeepsOpen => false;
    public event Action? CompactChanged;
    public event Action? Attention;

    const string Store = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
    static readonly Brush MicColor = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x0A)); // naranja, como en iPhone
    static readonly Brush CamColor = new SolidColorBrush(Color.FromRgb(0x30, 0xD1, 0x58)); // verde
    readonly DispatcherTimer poll = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly TextBlock compactText = Ui.Text(size: 13);
    readonly System.Windows.Shapes.Ellipse dot = new() { Width = 8, Height = 8, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    readonly StackPanel rows = new();
    IReadOnlyList<string> mic = [], cam = [];

    public DevicesModule()
    {
        Compact = new StackPanel
        {
            Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Children = { dot, compactText },
        };
        compactText.MaxWidth = 300;
        compactText.TextTrimming = TextTrimming.CharacterEllipsis;
        var head = Ui.Header(Strings.Devices.ToUpperInvariant());
        head.Margin = new Thickness(0, 0, 0, 8);
        Expanded = new StackPanel { Children = { head, rows } };
        poll.Tick += (_, _) => Check();
        Render();
    }

    public void Start() { Check(); poll.Start(); }
    public void Stop() => poll.Stop();

    void Check()
    {
        var (m, c) = (Read("microphone"), Read("webcam"));
        if (m.SequenceEqual(mic) && c.SequenceEqual(cam)) return;
        var started = m.Except(mic).Any() || c.Except(cam).Any();
        var had = HasCompactContent;
        (mic, cam) = (m, c);
        Render();
        if (had != HasCompactContent) CompactChanged?.Invoke();
        if (started) Attention?.Invoke();
    }

    static IReadOnlyList<string> Read(string device)
    {
        var entries = new List<DeviceUse.Entry>();
        void Scan(string path)
        {
            using var key = Registry.CurrentUser.OpenSubKey(path);
            if (key is null) return;
            foreach (var name in key.GetSubKeyNames())
            {
                if (name == "NonPackaged") continue;
                using var app = key.OpenSubKey(name);
                if (app?.GetValue("LastUsedTimeStart") is long start)
                    entries.Add(new(name, start, app.GetValue("LastUsedTimeStop") as long? ?? 0));
            }
        }
        try
        {
            Scan(Store + device);                  // apps de la Store
            Scan(Store + device + @"\NonPackaged"); // programas normales (Zoom, Discord, navegadores…)
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException) { }
        return DeviceUse.InUse(entries);
    }

    void Render()
    {
        var parts = new List<string>();
        if (mic.Count > 0) parts.Add(string.Format(Strings.InUseBy, Strings.Microphone, string.Join(", ", mic)));
        if (cam.Count > 0) parts.Add(string.Format(Strings.InUseBy, Strings.Camera, string.Join(", ", cam)));
        compactText.Text = string.Join(" · ", parts);
        dot.Fill = cam.Count > 0 ? CamColor : MicColor;

        rows.Children.Clear();
        if (parts.Count == 0)
        {
            var idle = Ui.Text(Strings.DevicesIdle, 12, dim: true);
            idle.TextWrapping = TextWrapping.Wrap;
            rows.Children.Add(idle);
            return;
        }
        foreach (var p in parts)
        {
            var t = Ui.Text(p, 12);
            t.TextWrapping = TextWrapping.Wrap;
            t.Margin = new Thickness(0, 0, 0, 6);
            rows.Children.Add(t);
        }
    }
}
