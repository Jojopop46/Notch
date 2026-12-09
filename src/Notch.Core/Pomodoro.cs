namespace Notch.Core;

/// <summary>Temporizador de trabajo/descanso. Cuenta contra la hora final, así no se desfasa si el equipo va lento.</summary>
public sealed class Pomodoro(int workMinutes, int breakMinutes)
{
    int work = workMinutes, rest = breakMinutes;
    DateTime? endsAt;
    TimeSpan left = TimeSpan.FromMinutes(workMinutes);

    public bool IsBreak { get; private set; }
    /// <summary>Al terminar un tramo arranca el siguiente sin esperar al usuario.</summary>
    public bool AutoContinue { get; set; }
    public bool Running => endsAt is not null;
    public TimeSpan Length => TimeSpan.FromMinutes(IsBreak ? rest : work);

    public TimeSpan Remaining(DateTime now) =>
        endsAt is { } e ? (e > now ? e - now : TimeSpan.Zero) : left;

    public void Start(DateTime now) { if (!Running) endsAt = now + left; }
    public void Pause(DateTime now) { if (Running) { left = Remaining(now); endsAt = null; } }
    public void Reset() { endsAt = null; IsBreak = false; left = Length; }

    /// <summary>Cambia la duración; solo afecta al tramo en curso si aún no arrancó.</summary>
    public void SetLengths(int workMin, int breakMin)
    {
        var untouched = !Running && left == Length;
        (work, rest) = (workMin, breakMin);
        if (untouched) left = Length;
    }

    /// <summary>True si el tramo terminó: pasa al siguiente (trabajo↔descanso); se detiene salvo con AutoContinue.</summary>
    public bool Update(DateTime now)
    {
        if (endsAt is not { } e || now < e) return false;
        IsBreak = !IsBreak;
        left = Length;
        endsAt = AutoContinue ? e + Length : null; // cuenta desde el final real, no desde el tick
        return true;
    }
}

/// <summary>Tramos de trabajo terminados en un día; se guarda en pomodoro.json.</summary>
public sealed record PomodoroLog(DateOnly Day, int Count)
{
    public static PomodoroLog Empty { get; } = new(default, 0);
    public int CountOn(DateOnly day) => day == Day ? Count : 0;
    public PomodoroLog Add(DateOnly day) => new(day, CountOn(day) + 1);
}
