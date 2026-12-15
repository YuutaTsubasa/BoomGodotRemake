using Boom.Core;
using System.Numerics;

namespace Boom.Tests;

[TestClass]
public sealed class CourseTests
{
    private const int SINGLE_RING = 1, TICKS = 50, BUDGET = 30000;
    private const float RIGHT = 1, MARKER_X = 4, GROUND = 0, END = 10;
    private const string ROOT = "../../../../Game/Generated/Stages", RING = "ring", WALL = "wall";
    private static readonly Vector3[] PATH = [Vector3.Zero, Vector3.UnitX * END];

    [TestMethod]
    public void RingIsCollectedOnceEvenAfterReversing()
    {
        var track = new Course(PATH, [new(Item.Ring, MARKER_X, GROUND, RING)]);
        var run = _Travel(track, Run.NEW, RIGHT);
        Assert.AreEqual(SINGLE_RING, run.Rings);
        Assert.AreEqual(SINGLE_RING, _Travel(track, run, -RIGHT).Rings);
    }

    [TestMethod]
    public void FireMeltsABarrierAndIceSolidifiesMist()
    {
        var track = new Course(PATH, [new(Item.Ice, MARKER_X, GROUND, WALL)]);
        var run = _Travel(track, Run.NEW, RIGHT);
        Assert.IsLessThan(MARKER_X, run.X);
        var fire = track.Step(run, new(RIGHT, false, false, true));
        Assert.IsTrue(fire.Fire);
        Assert.AreEqual(END, _Travel(track, fire, RIGHT).X);
        var fog = new Course(PATH, [new(Item.Mist, MARKER_X, GROUND, WALL)]);
        Assert.IsLessThan(MARKER_X, _Travel(fog, Run.NEW with { Fire = true }, RIGHT).X);
    }

    [TestMethod]
    public void SpikesReturnAnUnprotectedPlayerToTheLastPost()
    {
        const float POST_X = 1;
        const string POST = "post";
        var track = new Course(PATH, [new(Item.Post, POST_X, GROUND, POST), new(Item.Spikes, MARKER_X, GROUND, WALL)]);
        var hurt = Enumerable.Range(0, TICKS).Aggregate(Run.NEW,
            (run, _) => run.Guard > 0 ? run : track.Step(run, new(RIGHT, false)));
        Assert.AreEqual(POST_X, hurt.X);
        Assert.IsGreaterThan(Run.NEW.Guard, hurt.Guard);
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
            Assert.IsGreaterThan(Run.NEW.Lane, course.Step(Run.NEW, new(RIGHT, false, Side: RIGHT)).Lane);
        }

        var run = Enumerable.Range(0, BUDGET).Aggregate(Run.NEW, (state, tick) =>
            state.X >= course.Length ? state : course.Step(state,
                new(RIGHT, tick % JUMP_PERIOD == 0, true, course.Blocked(state))));
        Assert.AreEqual(course.Length, run.X);
        Assert.IsGreaterThan(Run.NEW.Checkpoint, run.Checkpoint);
        Assert.IsGreaterThan(Run.NEW.Rings, run.Rings);
    }

    [TestMethod]
    public void MidStageFilmSuspendsPhysicsAndCannotFireTwice()
    {
        const float RESUME = 7;
        var track = new Course(PATH, [new(Item.Chase, MARKER_X, GROUND, WALL, Resume: RESUME)]);
        var store = new Library(new Saves(Directory.CreateTempSubdirectory().FullName), _ => track);
        const int ENTER = 4;
        Array.ForEach(Enumerable.Range(0, ENTER).ToArray(), _ => store.Accept());
        Array.ForEach(Enumerable.Range(0, TICKS).ToArray(), _ => store.Tick(RIGHT, false));
        Assert.AreEqual(Page.Chase, store.Current.Page);
        Assert.AreEqual(RESUME, store.Current.Run.X);
        var saved = store.Current;
        store.Back();
        store.Accept();
        store.Accept();
        store.Accept();
        Assert.AreEqual(saved, store.Current);
        store.Accept();
        Array.ForEach(Enumerable.Range(0, TICKS).ToArray(), _ => store.Tick(-RIGHT, false));
        Assert.AreEqual(Page.Playing, store.Current.Page);
        Assert.AreEqual(Run.NEW.X, store.Current.Run.X);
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
        Enumerable.Range(0, TICKS).Aggregate(run, (current, _) => track.Step(current, new(speed, false)));
}
