using System.Numerics;
using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class CoastTests
{
    private const int ZERO = 0, ONE = 1, SLOPE = 30, WALK = 156, FALL = 45, CLIMB = 40;
    private const float START = -628.75f, BOTTOM = 100, SEA = 105, WALL = -581.25f, TOP = 107.5f;
    private const float RADIUS = .45f, ERROR = .003f, RIGHT = 1;
    private const string ROOT = "../../../../Game/Generated/Stages", ABSENT = "Requires the local Beach01 conversion.";

    private const float SNAP = .75f, NORMAL = .22f, BODY = 1.7f, SPEED = 30, END = 20, EDGE = 5, STEP = 2.5f;

    private static Course _Track(params CoastEdge[] edges) =>
        new([Vector3.Zero, Vector3.UnitX * END], [], coast: new Coast(edges, RADIUS, BODY, SNAP, NORMAL, SPEED));

    [TestMethod]
    public void RunningIntoAnUphillSlopeCatchesALandingBetweenTicks()
    {
        const float X = 3, AIR = 3.1f, DROP = -10;
        var course = _Track(new CoastEdge(Vector2.Zero, new(END, END), ONE));
        var falling = Run.NEW with { X = X, Height = AIR - X, FootY = AIR, Velocity = DROP, Jumps = ONE };
        var landed = course.Step(falling, new(RIGHT, false, true));
        Assert.AreEqual((float)ZERO, landed.Height);
        Assert.AreEqual(landed.X, course.Feet(landed).Y, ERROR);
    }

    [TestMethod]
    public void SteppingOffAnEdgeFallsOntoTheLowerPlatformAndStopsOnTheWayBack()
    {
        var course = _Track(new(Vector2.Zero, new(EDGE, ZERO), ONE),
            new(new(EDGE, ZERO), new(EDGE, -STEP), ZERO), new(new(EDGE, -STEP), new(END, -STEP), ONE));
        var walking = Run.NEW with { X = EDGE, FootY = ZERO };
        var falling = course.Step(walking, new(RIGHT, false));
        Assert.IsLessThan((float)ZERO, course.Feet(falling).Y);
        Assert.IsGreaterThan(-STEP, course.Feet(falling).Y);
        var landed = _Walk(course, falling, CLIMB);
        Assert.AreEqual(-STEP, course.Feet(landed).Y, ERROR);
        var blocked = _Walk(course, landed, FALL, -RIGHT);
        Assert.AreEqual(EDGE + RADIUS, blocked.X, ERROR);
        Assert.AreEqual(-STEP, course.Feet(blocked).Y, ERROR);
    }

    [TestMethod]
    public void LandingAcrossTwoJoinedSlopesDoesNotTunnelUnderTheSeam()
    {
        const float X = 4.8f, AIR = 4.9f, DROP = -10, RISE = 2;
        var course = _Track(new(Vector2.Zero, new(EDGE, EDGE), ONE),
            new(new(EDGE, EDGE), new(END, EDGE + (END - EDGE) / RISE), ONE));
        var falling = Run.NEW with { X = X, Height = AIR - X, FootY = AIR, Velocity = DROP, Jumps = ONE };
        var landed = course.Step(falling, new(RIGHT, false, true));
        Assert.AreEqual((float)ZERO, landed.Height);
        Assert.AreEqual(EDGE + (landed.X - EDGE) / RISE, course.Feet(landed).Y, ERROR);
    }

    [TestMethod]
    public void AirborneSaveRetainsTheSameLayerAndTrajectory()
    {
        const float UPPER = 10;
        var course = _Track(new(Vector2.Zero, new(END, ZERO), ONE),
            new(new(ZERO, UPPER), new(END, UPPER), ONE));
        var upper = Run.NEW with { FootY = UPPER, Phase = Page.Playing };
        var flight = course.Step(upper, new(RIGHT, true));
        var saves = new Saves(Directory.CreateTempSubdirectory().FullName);
        var key = new SaveKey(Title.ShatteredCrystal, ZERO);
        saves.Write(key, flight);
        var loaded = saves.Read(key)!.Value;
        Assert.AreEqual(flight, loaded);
        Assert.AreEqual(UPPER, course.Feet(_Walk(course, loaded, CLIMB + FALL, ZERO)).Y, ERROR);
        Assert.AreEqual((float)ZERO, course.Feet(_Walk(course, Run.NEW, CLIMB)).Y, ERROR);
    }

    [TestMethod]
    public void ACheckpointOnALowerFloorRestoresThatFloor()
    {
        const float UPPER = 10;
        const string POST = "post", HAZARD = "enemy";
        var coast = new Coast([new(Vector2.Zero, new(END, ZERO), ONE),
            new(new(ZERO, UPPER), new(END, UPPER), ONE)], RADIUS, BODY, SNAP, NORMAL, SPEED);
        var track = new Course([Vector3.UnitY * UPPER, new(END, UPPER, ZERO)],
            [new(Item.Post, EDGE, -UPPER, POST), new(Item.Enemy, UPPER, -UPPER, HAZARD)], coast: coast);
        var hurt = _Walk(track, Run.NEW with { FootY = ZERO }, SLOPE);
        Assert.AreEqual(EDGE, hurt.Checkpoint);
        Assert.IsGreaterThan(ZERO, hurt.Guard);
        Assert.AreEqual((float)ZERO, track.Feet(hurt).Y, ERROR);
    }

    [TestMethod]
    public void MissingSupportCannotLeaveThePlayerFallingForever()
    {
        var course = _Track(new CoastEdge(Vector2.Zero, new(EDGE, ZERO), ONE));
        var step = Run.NEW with { X = EDGE };
        var falling = course.Step(step, new(RIGHT, false));
        var restored = _Walk(course, falling, CLIMB + FALL, ZERO);
        Assert.AreEqual((float)ZERO, restored.X);
        Assert.AreEqual((float)ZERO, restored.Height);
    }

    private static Course _Beach()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, ROOT);
        if (!File.Exists(Path.Combine(folder, Title.ShatteredCrystal + StageReader.EXTENSION)))
            Assert.Inconclusive(ABSENT);

        return StageReader.Read(folder, Title.ShatteredCrystal);
    }

    private static Run _Walk(Course track, Run run, int frames, float direction = RIGHT) =>
        Enumerable.Range(ZERO, frames).Aggregate(run, (current, _) => track.Step(current, new(direction, false)));

    [TestMethod]
    public void WalkStopsAtTheFirstStoneFaceAndJumpLandsOnTop()
    {
        var beach = _Beach();
        const float VALLEY = -603.75f;
        Assert.AreEqual(BOTTOM, beach.Feet(Run.NEW with { X = VALLEY - START }).Y, ERROR);
        var blocked = _Walk(beach, Run.NEW, WALK);
        Assert.AreEqual(SEA, beach.Feet(blocked).Y, ERROR * STEP);
        Assert.AreEqual(WALL - RADIUS, beach.Feet(blocked).X, ERROR);
        var jump = beach.Step(blocked, new(RIGHT, true));
        var landed = _Walk(beach, jump, CLIMB);
        landed = _Walk(beach, landed, FALL, ZERO);
        Assert.AreEqual(TOP, beach.Feet(landed).Y, ERROR);
        Assert.AreEqual(ZERO, landed.Jumps);
    }

    [TestMethod]
    public void AirborneFeetDoNotFollowTheDownhillCurve()
    {
        var beach = _Beach();
        const float CREST = -621.25f;
        var start = Run.NEW with { X = CREST - START };
        var launch = beach.Step(start, new(RIGHT, true));
        var moving = _Walk(beach, launch, SLOPE);
        var still = _Walk(beach, launch, SLOPE, ZERO);
        Assert.AreEqual(beach.Feet(still).Y, beach.Feet(moving).Y, ERROR);
    }
}
