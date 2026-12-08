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
}
