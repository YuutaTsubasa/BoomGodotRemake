using Boom.Core;
using System.Numerics;

namespace Boom.Tests;

[TestClass]
public sealed class CourseTests
{
    private const int ZERO = 0, ONE = 1, TICKS = 50, BUDGET = 30000;
    private const float RIGHT = 1, START = 4, END = 10;
    private const string ROOT = "../../../../Game/Generated/Stages", RING = "ring", WALL = "wall";
    private static readonly Vector3[] PATH = [Vector3.Zero, Vector3.UnitX * END];

    [TestMethod]
    public void RingIsCollectedOnceEvenAfterReversing()
    {
        var track = new Course(PATH, [new(Item.Ring, START, ZERO, RING)]);
        var run = _Travel(track, Run.NEW, RIGHT);
        Assert.AreEqual(ONE, run.Rings);
        Assert.AreEqual(ONE, _Travel(track, run, -RIGHT).Rings);
    }

    [TestMethod]
    public void FireMeltsABarrierAndIceSolidifiesMist()
    {
        var track = new Course(PATH, [new(Item.Ice, START, ZERO, WALL)]);
        var run = _Travel(track, Run.NEW, RIGHT);
        Assert.IsLessThan(START, run.X);
        var fire = track.Step(run, new(RIGHT, false, false, true));
        Assert.IsTrue(fire.Fire);
        Assert.AreEqual(END, _Travel(track, fire, RIGHT).X);
        var fog = new Course(PATH, [new(Item.Mist, START, ZERO, WALL)]);
        Assert.IsLessThan(START, _Travel(fog, Run.NEW with { Fire = true }, RIGHT).X);
    }

    [TestMethod]
    public void SpikesReturnAnUnprotectedPlayerToTheLastPost()
    {
        var track = new Course(PATH, [new(Item.Post, ONE, ZERO, RING), new(Item.Spikes, START, ZERO, WALL)]);
        var hurt = Enumerable.Range(ZERO, TICKS).Select(_ => ZERO).Aggregate(Run.NEW,
            (run, _) => run.Guard > ZERO ? run : track.Step(run, new(RIGHT, false)));
        Assert.AreEqual((float)ONE, hurt.X);
        Assert.IsGreaterThan(ZERO, hurt.Guard);
    }

    [TestMethod]
    [DataRow(Title.ShatteredCrystal)]
    [DataRow(Title.FireAndIce)]
    [DataRow(Title.RiseOfLyric)]
    public void ImportedRouteCanBeClearedWithPlayerActions(Title game)
    {
        const string MISSING = "Requires locally built game references.";
        const int JUMP_PERIOD = 54;
        const float MIN_DISTANCE = 1000;
        var folder = Path.Combine(AppContext.BaseDirectory, ROOT);
        if (!File.Exists(Path.Combine(folder, game + StageReader.EXTENSION)))
            Assert.Inconclusive(MISSING);

        var course = StageReader.Read(folder, game);
        Assert.IsGreaterThan(MIN_DISTANCE, course.Length);
        Assert.IsTrue(course.Objects.Any(item => item.Kind == Item.Post));
        if (game == Title.RiseOfLyric)
        {
            Assert.IsTrue(course.AllowsLateralMovement);
            Assert.IsTrue(course.Objects.Any(item => item.Kind == Item.Chase));
            Assert.IsTrue(course.Objects.Any(item => item.Kind == Item.Encounter));
            Assert.IsGreaterThan(ZERO, course.Step(Run.NEW, new(RIGHT, false, Side: RIGHT)).Lane);
        }

        var run = Enumerable.Range(ZERO, BUDGET).Aggregate(Run.NEW, (state, tick) =>
            state.X >= course.Length ? state : course.Step(state,
                new(RIGHT, tick % JUMP_PERIOD == ZERO, true, course.Blocked(state))));
        Assert.AreEqual(course.Length, run.X);
        Assert.IsGreaterThan(ZERO, run.Checkpoint);
        Assert.IsGreaterThan(ZERO, run.Rings);
    }

    [TestMethod]
    public void MidStageFilmSuspendsPhysicsAndCannotFireTwice()
    {
        const float RESUME = 7;
        var track = new Course(PATH, [new(Item.Chase, START, ZERO, WALL, Resume: RESUME)]);
        var store = new Library(new Saves(Directory.CreateTempSubdirectory().FullName), _ => track);
        const int ENTER = 4;
        Array.ForEach(Enumerable.Range(ZERO, ENTER).ToArray(), _ => store.Accept());
        Array.ForEach(Enumerable.Range(ZERO, TICKS).ToArray(), _ => store.Tick(RIGHT, false));
        Assert.AreEqual(Page.Chase, store.Current.Page);
        Assert.AreEqual(RESUME, store.Current.Run.X);
        var saved = store.Current;
        store.Back();
        store.Accept();
        store.Accept();
        store.Accept();
        Assert.AreEqual(saved, store.Current);
        store.Accept();
        Array.ForEach(Enumerable.Range(ZERO, TICKS).ToArray(), _ => store.Tick(-RIGHT, false));
        Assert.AreEqual(Page.Playing, store.Current.Page);
        Assert.AreEqual((float)ZERO, store.Current.Run.X);
    }

    [TestMethod]
    public void OldMovementTestIsBackedUpBeforeStartingTheMap()
    {
        const string V1 = """{"Version":1,"Key":{"Game":0,"Slot":0},"Run":{"X":10,"Height":0,"Velocity":0,"Rings":0}}""";
        const string BACKUP = ".v1";
        var saves = new Saves(Directory.CreateTempSubdirectory().FullName);
        var path = saves.PathFor(Session.INITIAL.Key);
        File.WriteAllText(path, V1);
        Assert.AreEqual(Run.NEW, saves.Read(Session.INITIAL.Key));
        Assert.AreEqual(V1, File.ReadAllText(path + BACKUP));
    }

    private static Run _Travel(Course track, Run run, float speed) =>
        Enumerable.Range(ZERO, TICKS).Aggregate(run, (current, _) => track.Step(current, new(speed, false)));
}
