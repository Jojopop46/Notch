using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Notch.Core;

namespace Notch.Modules;

sealed class PomodoroModule : INotchModule
{
    public string Id => "pomodoro";
    public string Title => Strings.Pomodoro;
    public string Icon => "";
    public UIElement Compact { get; }
    public UIElement Expanded { get; }
    public bool HasCompactContent => timer.Running;
    public bool CompactUrgent => timer.Running;
    public bool KeepsOpen => false;
    public event Action? CompactChanged;
    public event Action? Attention;

    readonly Pomodoro timer = new(25, 5);
    readonly DispatcherTimer tick = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly TextBlock compactText = Ui.Text(size: 13, weight: FontWeights.SemiBold);
    readonly TextBlock header = Ui.Header("");
    readonly TextBlock big = Ui.Text(size: 40, weight: FontWeights.Light);
    readonly ProgressBar progress = new() { Style = (Style)Application.Current.Resources["ThinProgress"], Maximum = 1, Margin = new Thickness(0, 6, 0, 8) };
    readonly Button playPause;

    public PomodoroModule()
    {
        Compact = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { compactText },
        };
        playPause = Ui.IconButton("", Strings.StartPause, Toggle);
        Expanded = new StackPanel
        {
            Children =
            {
                header, big, progress,
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Children = { playPause, Ui.IconButton("", Strings.Reset, () => { timer.Reset(); Changed(); }) },
                },
            },
        };
        tick.Tick += (_, _) =>
        {
            var phaseEnded = timer.Update(DateTime.Now);
            Changed();
            if (phaseEnded) { SystemSounds.Exclamation.Play(); Attention?.Invoke(); }
        };
        Render();
    }

    void Toggle()
    {
        if (timer.Running) timer.Pause(DateTime.Now); else timer.Start(DateTime.Now);
        Changed();
    }

    bool wasRunning;

    void Changed()
    {
        tick.IsEnabled = timer.Running;
        Render();
        if (wasRunning != timer.Running) { wasRunning = timer.Running; CompactChanged?.Invoke(); }
    }

    void Render()
    {
        var left = timer.Remaining(DateTime.Now);
        var text = $"{(int)left.TotalMinutes:00}:{left.Seconds:00}";
        var phase = timer.IsBreak ? Strings.Break : Strings.Focus;
        big.Text = text;
        compactText.Text = $"{phase} · {text}";
        header.Text = $"{Strings.Pomodoro.ToUpperInvariant()} · {phase}";
        progress.Value = 1 - left / timer.Length;
        playPause.Content = timer.Running ? "" : "";
    }

    public void Start() { }
    public void Stop() { timer.Pause(DateTime.Now); Changed(); }

    public void OnSettingsChanged(AppSettings s) { timer.SetLengths(s.PomodoroWork, s.PomodoroBreak); Render(); }
}
