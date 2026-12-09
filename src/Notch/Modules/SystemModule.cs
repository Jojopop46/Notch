using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Notch.Modules;

/// <summary>CPU, memoria y batería. Solo mide mientras la notch está abierta.</summary>
sealed class SystemModule : INotchModule
{
    public string Id => "system";
    public string Title => Strings.SystemStatus;
    public string Icon => "";
    public UIElement Compact { get; } = new Border();
    public UIElement Expanded { get; }
    public bool HasCompactContent => false;
    public bool KeepsOpen => false;
    public event Action? CompactChanged { add { } remove { } }

    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromSeconds(2) };
    readonly (TextBlock Value, ProgressBar Bar) cpu, ram, battery;
    readonly FrameworkElement batteryRow;
    long lastIdle, lastTotal;

    public SystemModule()
    {
        var rows = new StackPanel { Children = { Ui.Header(Strings.SystemStatus.ToUpperInvariant()) } };
        FrameworkElement Row(string label, out (TextBlock, ProgressBar) parts)
        {
            var value = Ui.Text(size: 12, dim: true);
            var bar = new ProgressBar { Style = (Style)Application.Current.Resources["ThinProgress"], Maximum = 1, Margin = new Thickness(0, 4, 0, 0) };
            DockPanel.SetDock(value, Dock.Right);
            var row = new StackPanel
            {
                Margin = new Thickness(0, 10, 0, 0),
                Children = { new DockPanel { Children = { value, Ui.Text(label, 12) } }, bar },
            };
            parts = (value, bar);
            rows.Children.Add(row);
            return row;
        }
        Row(Strings.Cpu, out cpu);
        Row(Strings.Memory, out ram);
        batteryRow = Row(Strings.Battery, out battery);
        Expanded = rows;
        tick.Tick += (_, _) => Measure();
    }

    public void Start() { }
    public void Stop() => tick.Stop();

    public void OnExpandedChanged(bool expanded)
    {
        tick.IsEnabled = expanded;
        if (expanded) Measure();
    }

    void Measure()
    {
        if (GetSystemTimes(out var idle, out var kernel, out var user))
        {
            long total = kernel + user; // el tiempo de kernel ya incluye el ocioso
            if (lastTotal > 0 && total > lastTotal)
                Show(cpu, 1 - (double)(idle - lastIdle) / (total - lastTotal), null);
            (lastIdle, lastTotal) = (idle, total);
        }

        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (GlobalMemoryStatusEx(ref mem))
        {
            double usedGb = (mem.ullTotalPhys - mem.ullAvailPhys) / 1073741824.0, totalGb = mem.ullTotalPhys / 1073741824.0;
            Show(ram, usedGb / totalGb, $"{usedGb:0.0} / {totalGb:0} GB");
        }

        var power = System.Windows.Forms.SystemInformation.PowerStatus;
        var hasBattery = power.BatteryChargeStatus != System.Windows.Forms.BatteryChargeStatus.NoSystemBattery && power.BatteryLifePercent <= 1;
        batteryRow.Visibility = hasBattery ? Visibility.Visible : Visibility.Collapsed;
        if (hasBattery)
        {
            var charging = power.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online ? $" · {Strings.Charging}" : "";
            Show(battery, power.BatteryLifePercent, $"{power.BatteryLifePercent:0%}{charging}");
        }
    }

    static void Show((TextBlock Value, ProgressBar Bar) row, double fraction, string? text)
    {
        fraction = Math.Clamp(fraction, 0, 1);
        row.Bar.Value = fraction;
        row.Value.Text = text ?? $"{fraction:0%}";
    }

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);

    [StructLayout(LayoutKind.Sequential)]
    struct MEMORYSTATUSEX
    {
        public uint dwLength, dwMemoryLoad;
        public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
    }
}
