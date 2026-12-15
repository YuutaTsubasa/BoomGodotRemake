using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class SessionTests
{
    private const int FIRST_SLOT = 0, SECOND_SLOT = 1, LAST_SLOT = 2, NEXT = 1, STEPS = 40;
    private const float RIGHT = 1;
    private static readonly Session INITIAL = Session.INITIAL;

    [TestMethod]
    public void CarouselWrapsAndBackPreservesSelection()
    {
        var last = INITIAL.Move(-NEXT);
        Assert.AreEqual(Title.FireAndIce, last.Game);
        Assert.AreEqual(INITIAL, last.Move(NEXT));
        Assert.AreEqual(Page.Start, last.Accept().Page);
        Assert.AreEqual(Page.Slots, last.Accept().Accept().Page);
        Assert.AreEqual(last, last.Accept().Accept().Back().Back());
    }

    [TestMethod]
    public void SlotSelectionWrapsIndependently()
    {
        var slots = INITIAL.Accept().Accept();
        Assert.AreEqual(LAST_SLOT, slots.Move(-NEXT).Slot);
        Assert.AreEqual(FIRST_SLOT, slots.Move(-NEXT).Move(NEXT).Slot);
        Assert.AreEqual(INITIAL.Game, slots.Move(NEXT).Game);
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
        store.Move(NEXT);
        store.Accept();
        store.Accept();
        Array.ForEach(Enumerable.Range(0, STEPS).ToArray(), _ => store.Tick(RIGHT, false));
        store.Tick(RIGHT, true);
        var playing = store.Current;
        Assert.IsGreaterThan(Run.NEW.X, playing.Run.X);
        Assert.IsGreaterThan(Run.NEW.Height, playing.Run.Height);
        Assert.IsGreaterThan(Run.NEW.Rings, playing.Run.Rings);
        store.Back();
        Assert.AreEqual(Page.Library, changes.Last().Page);
        var other = new Library(new Saves(directory));
        other.Accept();
        other.Accept();
        Assert.IsNull(other.Preview(FIRST_SLOT));
        other.Move(NEXT);
        other.Accept();
        Assert.AreEqual(playing, other.Current);
        other.Back();
        other.Move(NEXT);
        other.Accept();
        other.Accept();
        Assert.IsNull(other.Preview(SECOND_SLOT));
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
        saves.Write(new(store.Current.Game, SECOND_SLOT), Run.NEW);
        store.RequestDelete();
        Assert.AreEqual(Page.ConfirmDelete, store.Current.Page);
        store.Back();
        Assert.AreEqual(Run.NEW, store.Preview(FIRST_SLOT));
        store.RequestDelete();
        store.Move(NEXT);
        store.Accept();
        Assert.AreEqual(Page.Slots, store.Current.Page);
        Assert.IsNull(store.Preview(FIRST_SLOT));
        Assert.AreEqual(Run.NEW, store.Preview(SECOND_SLOT));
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
