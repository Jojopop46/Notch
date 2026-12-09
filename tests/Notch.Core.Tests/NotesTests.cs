using Notch.Core;

namespace Notch.Core.Tests;

public class NotesTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("notch-notes").FullName;
    string P => Path.Combine(dir, "notes.json");
    public void Dispose() => Directory.Delete(dir, true);

    [Fact]
    public void Add_PersistsAcrossInstances()
    {
        new NotesStore(P).Add("comprar pan");
        var again = new NotesStore(P);
        Assert.Single(again.All);
        Assert.Equal("comprar pan", again.All[0].Text);
    }

    [Fact]
    public void Update_ChangesTextAndMovesToTop()
    {
        var s = new NotesStore(P);
        var a = s.Add("a");
        Thread.Sleep(5);
        s.Add("b");
        Thread.Sleep(5);
        s.Update(a.Id, "a2");
        Assert.Equal("a2", s.All[0].Text);
        Assert.Equal("a2", new NotesStore(P).All[0].Text);
    }

    [Fact]
    public void Delete_Removes()
    {
        var s = new NotesStore(P);
        var a = s.Add("a");
        s.Delete(a.Id);
        Assert.Empty(s.All);
        Assert.Empty(new NotesStore(P).All);
    }

    [Fact]
    public void Update_SameText_KeepsDateAndOrder()
    {
        var s = new NotesStore(P);
        var a = s.Add("a");
        Thread.Sleep(5);
        s.Add("b");
        s.Update(a.Id, "a"); // abrir una nota sin editarla no debe moverla arriba
        Assert.Equal("b", s.All[0].Text);
        Assert.Equal(a.Modified, s.All[1].Modified);
    }

    [Fact]
    public void Update_UnknownId_DoesNothing()
    {
        var s = new NotesStore(P);
        s.Add("a");
        s.Update(Guid.NewGuid(), "x");
        Assert.Equal("a", s.All[0].Text);
    }

    [Fact]
    public void Pinned_GoesFirstAndPersists()
    {
        var s = new NotesStore(P);
        var a = s.Add("vieja");
        Thread.Sleep(5);
        s.Add("nueva");
        s.SetPinned(a.Id, true);
        Assert.Equal("vieja", s.All[0].Text);
        Assert.True(new NotesStore(P).All[0].Pinned);
    }

    [Fact]
    public void OldFile_WithoutPinned_Loads()
    {
        File.WriteAllText(P, """[{"Id":"7c9e6679-7425-40de-944b-e07fc1f90ae7","Text":"hola","Modified":"2026-01-01T09:00:00"}]""");
        var n = Assert.Single(new NotesStore(P).All);
        Assert.False(n.Pinned);
    }

    [Fact]
    public void Search_IgnoresCaseAndAccents()
    {
        var s = new NotesStore(P);
        s.Add("Comprar CAFÉ");
        s.Add("llamar a Ana");
        Assert.Equal("Comprar CAFÉ", Assert.Single(s.Search("cafe")).Text);
        Assert.Equal(2, s.Search("  ").Count);
    }

    [Fact]
    public void ExportText_ContainsEveryNote()
    {
        var s = new NotesStore(P);
        s.Add("uno");
        s.Add("dos");
        var t = s.ExportText();
        Assert.Contains("uno", t);
        Assert.Contains("dos", t);
    }

    [Fact]
    public void Tasks_ParseAndToggle()
    {
        var text = "Súper\n[ ] pan\n[x] leche\r\nnota suelta";
        var tasks = NoteTasks.Parse(text);
        Assert.Equal([(1, false, "pan"), (2, true, "leche")], tasks.Select(t => (t.Line, t.Done, t.Label)));
        Assert.Equal("Súper\n[x] pan\n[x] leche\r\nnota suelta", NoteTasks.Toggle(text, 1));
        Assert.Equal("Súper\n[ ] pan\n[ ] leche\r\nnota suelta", NoteTasks.Toggle(text, 2));
        Assert.Equal(text, NoteTasks.Toggle(text, 3)); // no es tarea: sin cambios
    }
}
