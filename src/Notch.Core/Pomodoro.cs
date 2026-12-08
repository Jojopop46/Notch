namespace Notch.Core;

/// <summary>Temporizador de trabajo/descanso. Cuenta contra la hora final, así no se desfasa si el equipo va lento.</summary>
public sealed class Pomodoro(int workMinutes, int breakMinutes)
{
    int work = workMinutes, rest = breakMinutes;
    DateTime? endsAt;
    TimeSpan left = TimeSpan.FromMinutes(workMinutes);

    public bool IsBreak { get; private set; }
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

    /// <summary>True si el tramo terminó: pasa al siguiente (trabajo↔descanso) y se detiene hasta que el usuario lo inicie.</summary>
    public bool Update(DateTime now)
    {
        if (endsAt is not { } e || now < e) return false;
        IsBreak = !IsBreak;
        endsAt = null;
        left = Length;
        return true;
    }
}
