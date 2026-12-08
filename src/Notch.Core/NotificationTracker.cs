namespace Notch.Core;

/// <summary>Compara sondeos sucesivos del centro de notificaciones para saber cuáles acaban de llegar.</summary>
public sealed class NotificationTracker
{
    HashSet<uint>? seen;

    /// <summary>Los ids que no estaban en el sondeo anterior. El primero no devuelve nada: lo viejo no debe saltar como nuevo.</summary>
    public IReadOnlyList<uint> NewIds(IEnumerable<uint> current)
    {
        var now = current.ToHashSet();
        var fresh = seen is null ? [] : now.Where(id => !seen.Contains(id)).ToList();
        seen = now;
        return fresh;
    }
}
