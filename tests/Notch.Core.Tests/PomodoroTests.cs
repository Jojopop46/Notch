using Notch.Core;

namespace Notch.Core.Tests;

public class PomodoroTests
{
    static readonly DateTime T0 = new(2026, 1, 1, 9, 0, 0);

    [Fact]
    public void Start_CountsDownFromWorkLength()
    {
        var p = new Pomodoro(25, 5);
        Assert.Equal(TimeSpan.FromMinutes(25), p.Remaining(T0));
        p.Start(T0);
        Assert.True(p.Running);
        Assert.Equal(TimeSpan.FromMinutes(15), p.Remaining(T0.AddMinutes(10)));
    }

    [Fact]
    public void Pause_KeepsRemainingTime()
    {
        var p = new Pomodoro(25, 5);
        p.Start(T0);
        p.Pause(T0.AddMinutes(10));
        Assert.False(p.Running);
        Assert.Equal(TimeSpan.FromMinutes(15), p.Remaining(T0.AddHours(2)));
        p.Start(T0.AddHours(2));
        Assert.Equal(TimeSpan.FromMinutes(14), p.Remaining(T0.AddHours(2).AddMinutes(1)));
    }

    [Fact]
    public void Update_SwitchesToBreakAndStops_WhenTimeIsUp()
    {
        var p = new Pomodoro(25, 5);
        p.Start(T0);
        Assert.False(p.Update(T0.AddMinutes(24)));
        Assert.True(p.Update(T0.AddMinutes(26)));
        Assert.True(p.IsBreak);
        Assert.False(p.Running);
        Assert.Equal(TimeSpan.FromMinutes(5), p.Remaining(T0.AddMinutes(30)));
        Assert.False(p.Update(T0.AddMinutes(40))); // detenido: no vuelve a cambiar
    }

    [Fact]
    public void Reset_GoesBackToWork()
    {
        var p = new Pomodoro(25, 5);
        p.Start(T0);
        p.Update(T0.AddMinutes(30));
        p.Reset();
        Assert.False(p.IsBreak);
        Assert.Equal(TimeSpan.FromMinutes(25), p.Remaining(T0));
    }

    [Fact]
    public void SetLengths_AppliesToIdleTimerOnly()
    {
        var p = new Pomodoro(25, 5);
        p.SetLengths(50, 10);
        Assert.Equal(TimeSpan.FromMinutes(50), p.Remaining(T0));
        p.Start(T0);
        p.SetLengths(20, 5);
        Assert.Equal(TimeSpan.FromMinutes(49), p.Remaining(T0.AddMinutes(1)));
    }

    [Fact]
    public void Normalize_InvalidPomodoroLengths_UseDefaults()
    {
        var s = AppSettings.Default with { PomodoroWork = 0, PomodoroBreak = 999 };
        var n = s.Normalize();
        Assert.Equal(25, n.PomodoroWork);
        Assert.Equal(180, n.PomodoroBreak);
    }

    [Fact]
    public void AutoContinue_StartsNextPhaseFromPreviousEnd()
    {
        var p = new Pomodoro(25, 5) { AutoContinue = true };
        p.Start(T0);
        Assert.True(p.Update(T0.AddMinutes(25).AddSeconds(3))); // el tick llega 3 s tarde
        Assert.True(p.IsBreak);
        Assert.True(p.Running);
        Assert.Equal(TimeSpan.FromMinutes(4), p.Remaining(T0.AddMinutes(26)));
    }

    [Fact]
    public void Log_CountsWithinDayAndResetsNextDay()
    {
        var day = new DateOnly(2026, 1, 1);
        var log = PomodoroLog.Empty.Add(day).Add(day);
        Assert.Equal(2, log.CountOn(day));
        Assert.Equal(0, log.CountOn(day.AddDays(1)));
        Assert.Equal(1, log.Add(day.AddDays(1)).CountOn(day.AddDays(1)));
    }
}
