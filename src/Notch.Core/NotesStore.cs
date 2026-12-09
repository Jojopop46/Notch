using System.Globalization;
using System.Text;

namespace Notch.Core;

public record Note(Guid Id, string Text, DateTime Modified, bool Pinned = false);

/// <summary>Notas rápidas; cada cambio se guarda en disco al momento.</summary>
public class NotesStore(string path)
{
    List<Note> notes = JsonStore.Load(path, new List<Note>());

    /// <summary>Fijadas primero; dentro de cada grupo, la más reciente arriba.</summary>
    public IReadOnlyList<Note> All => notes.OrderByDescending(n => n.Pinned).ThenByDescending(n => n.Modified).ToList();

    /// <summary>Sin distinguir mayúsculas ni acentos ("cafe" encuentra "Café"). Texto vacío: todas.</summary>
    public IReadOnlyList<Note> Search(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return All;
        var cmp = CultureInfo.InvariantCulture.CompareInfo;
        return All.Where(n => cmp.IndexOf(n.Text, query.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0).ToList();
    }

    public Note Add(string text)
    {
        var n = new Note(Guid.NewGuid(), text, DateTime.Now);
        notes.Add(n);
        Save();
        return n;
    }

    public void Update(Guid id, string text)
    {
        var i = notes.FindIndex(n => n.Id == id);
        if (i < 0 || notes[i].Text == text) return;
        notes[i] = notes[i] with { Text = text, Modified = DateTime.Now };
        Save();
    }

    public void SetPinned(Guid id, bool pinned)
    {
        var i = notes.FindIndex(n => n.Id == id);
        if (i < 0 || notes[i].Pinned == pinned) return;
        notes[i] = notes[i] with { Pinned = pinned };
        Save();
    }

    public void Delete(Guid id)
    {
        if (notes.RemoveAll(n => n.Id == id) > 0) Save();
    }

    /// <summary>Todas las notas en texto plano, en el orden de la lista.</summary>
    public string ExportText()
    {
        var sb = new StringBuilder();
        foreach (var n in All)
        {
            if (sb.Length > 0) sb.Append("\r\n\r\n----------\r\n\r\n");
            sb.Append(n.Modified.ToString("g", CultureInfo.CurrentCulture)).Append("\r\n").Append(n.Text);
        }
        return sb.ToString();
    }

    void Save() => JsonStore.Save(path, notes);
}

/// <summary>Tareas dentro de una nota: líneas que empiezan con "[ ] " o "[x] ".</summary>
public static class NoteTasks
{
    public record TaskItem(int Line, bool Done, string Label);

    public static IReadOnlyList<TaskItem> Parse(string text) =>
        text.Split('\n').Select((l, i) => (l: l.TrimEnd('\r'), i))
            .Where(x => IsTask(x.l))
            .Select(x => new TaskItem(x.i, x.l[1] is 'x' or 'X', x.l[3..].Trim()))
            .ToList();

    /// <summary>Marca o desmarca la tarea de esa línea; si no es tarea, devuelve el texto igual.</summary>
    public static string Toggle(string text, int line)
    {
        var lines = text.Split('\n');
        if (line < 0 || line >= lines.Length || !IsTask(lines[line])) return text;
        var c = lines[line].ToCharArray();
        c[1] = c[1] == ' ' ? 'x' : ' ';
        lines[line] = new string(c);
        return string.Join('\n', lines);
    }

    static bool IsTask(string l) => l.Length >= 3 && l[0] == '[' && l[2] == ']' && l[1] is ' ' or 'x' or 'X';
}
