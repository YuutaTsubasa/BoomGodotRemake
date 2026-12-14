using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class SessionTests
{
    private const int FIRST = 0, SECOND = 1, LAST = 2, STEPS = 40;
    private const float RIGHT = 1;
    private static readonly Session INITIAL = Session.INITIAL;

    [TestMethod]
    public void CarouselWrapsAndBackPreservesSelection()
    {
        var last = INITIAL.Move(-SECOND);
        Assert.AreEqual(Title.FireAndIce, last.Game);
        Assert.AreEqual(INITIAL, last.Move(SECOND));
        Assert.AreEqual(Page.Start, last.Accept().Page);
        Assert.AreEqual(Page.Slots, last.Accept().Accept().Page);
        Assert.AreEqual(last, last.Accept().Accept().Back().Back());
    }

    [TestMethod]
    public void SlotSelectionWrapsIndependently()
    {
        var slots = INITIAL.Accept().Accept();
        Assert.AreEqual(LAST, slots.Move(-SECOND).Slot);
        Assert.AreEqual(FIRST, slots.Move(-SECOND).Move(SECOND).Slot);
        Assert.AreEqual(INITIAL.Game, slots.Move(SECOND).Game);
    }

    [TestMethod]
    public void SavesMidJumpAndResumesInANewStore()
    {
        var directory = Directory.CreateTempSubdirectory().FullName;
        var store = new Library(new Saves(directory));
        var changes = new List<Session>();
        store.Changed += changes.Add;
        store.Accept();
        store.Accept();
        store.Move(SECOND);
        store.Accept();
        store.Accept();
        store.Accept();
        store.Accept();
        Array.ForEach(Enumerable.Range(FIRST, STEPS).ToArray(), _ => store.Tick(RIGHT, false));
        store.Tick(RIGHT, true);
        var playing = store.Current;
        Assert.IsGreaterThan(FIRST, playing.Run.X);
        Assert.IsGreaterThan(FIRST, playing.Run.Height);
        Assert.IsGreaterThan(FIRST, playing.Run.Rings);
        store.Back();
        Assert.AreEqual(Page.Library, changes.Last().Page);
        var other = new Library(new Saves(directory));
        other.Accept();
        other.Accept();
        Assert.IsNull(other.Preview(FIRST));
        other.Move(SECOND);
        other.Accept();
        Assert.AreEqual(playing, other.Current);
        other.Back();
        other.Move(SECOND);
        other.Accept();
        other.Accept();
        Assert.IsNull(other.Preview(SECOND));
    }

    [TestMethod]
    public void DeletionNeedsConfirmationAndKeepsOtherSlots()
    {
        var saves = new Saves(Directory.CreateTempSubdirectory().FullName);
        var store = new Library(saves);
        store.Accept();
        store.Accept();
        store.RequestDelete();
        Assert.AreEqual(Page.Slots, store.Current.Page);
        saves.Write(store.Current.Key, Run.NEW);
        saves.Write(new(store.Current.Game, SECOND), Run.NEW);
        store.RequestDelete();
        Assert.AreEqual(Page.ConfirmDelete, store.Current.Page);
        store.Back();
        Assert.AreEqual(Run.NEW, store.Preview(FIRST));
        store.RequestDelete();
        store.Move(SECOND);
        store.Accept();
        Assert.AreEqual(Page.Slots, store.Current.Page);
        Assert.IsNull(store.Preview(FIRST));
        Assert.AreEqual(Run.NEW, store.Preview(SECOND));
    }

    [TestMethod]
    public void FailedSaveKeepsTheSessionPlayable()
    {
        var file = Path.GetTempFileName();
        var store = new Library(new Saves(file));
        store.Accept();
        store.Accept();
        store.Accept();
        store.Accept();
        store.Accept();
        store.Accept();
        Assert.Throws<IOException>(store.Back);
        Assert.AreEqual(Page.Playing, store.Current.Page);
        File.Delete(file);
    }

    [TestMethod]
    [DataRow("{")]
    [DataRow("""{"Version":1,"Key":{},"Run":{}}""")]
    [DataRow("""{"Version":1,"Key":{"Game":0,"Slot":0},"Run":{"X":0,"Height":0,"Velocity":0,"Rings":50}}""")]
    public void CorruptSaveDoesNotBecomeANewGame(string data)
    {
        var saves = new Saves(Directory.CreateTempSubdirectory().FullName);
        var key = INITIAL.Key;
        File.WriteAllText(saves.PathFor(key), data);
        Assert.ThrowsExactly<InvalidDataException>(() => saves.Read(key));
    }
}
