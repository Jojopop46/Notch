namespace Notch.Core;

/// <summary>Últimos textos copiados, el más reciente primero. Solo en memoria: no se guarda en disco.</summary>
public sealed class ClipboardHistory(int max = 8)
{
    public const int MaxLength = 100_000; // textos enormes no aportan en una lista de un vistazo
    readonly List<string> items = [];

    public IReadOnlyList<string> Items => items;

    /// <summary>False si se ignoró (vacío o demasiado largo).</summary>
    public bool Add(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxLength) return false;
        items.Remove(text);
        items.Insert(0, text);
        if (items.Count > max) items.RemoveRange(max, items.Count - max);
        return true;
    }

    public void Clear() => items.Clear();
}
