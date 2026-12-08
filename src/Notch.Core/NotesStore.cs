namespace Notch.Core;

public record Note(Guid Id, string Text, DateTime Modified);

/// <summary>Notas rápidas; cada cambio se guarda en disco al momento.</summary>
public class NotesStore(string path)
{
    List<Note> notes = JsonStore.Load(path, new List<Note>());

    public IReadOnlyList<Note> All => notes.OrderByDescending(n => n.Modified).ToList();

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

    public void Delete(Guid id)
    {
        if (notes.RemoveAll(n => n.Id == id) > 0) Save();
    }

    void Save() => JsonStore.Save(path, notes);
}
