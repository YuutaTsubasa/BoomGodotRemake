using System.Numerics;
using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class CoastTests
{
    private const int FIRST_JUMP = 1, TEST_SLOT = 0, SINGLE_RING = 1;
    private const float GROUND_Y = 0, FLOOR_NORMAL_Y = 1, WALL_NORMAL_Y = 0, TRACK_DEPTH = 0;
    private const float IDLE_AXIS = 0, AIRBORNE_HEIGHT = 1;
    private const int SLOPE = 30, WALK = 156, FALL = 45, CLIMB = 40;
    private const float START = -628.75f, BOTTOM = 100, SEA = 105, WALL = -581.25f, TOP = 107.5f;
    private const float RADIUS = .45f, ERROR = .003f, RIGHT = 1;
    private const string ROOT = "../../../../Game/Generated/Stages", ABSENT = "Requires the local Beach01 conversion.";

    private const float SNAP = .75f, NORMAL = .22f, BODY = 1.7f, SPEED = 30, END = 20, EDGE = 5, DROP_HEIGHT = 2.5f;

    private static Course _Track(params CoastEdge[] edges) =>
        new([Vector3.Zero, Vector3.UnitX * END], [], coast: new Coast(edges, RADIUS, BODY, SNAP, NORMAL, SPEED));

    [TestMethod]
    public void RunningIntoAnUphillSlopeCatchesALandingBetweenTicks()
    {
        const float X = 3, AIR = 3.1f, DROP = -10;
        var course = _Track(new CoastEdge(Vector2.Zero, new(END, END), FLOOR_NORMAL_Y));
        var falling = Run.NEW with { X = X, Height = AIR - X, FootY = AIR, Velocity = DROP, Jumps = FIRST_JUMP };
        var landed = course.Step(falling, new(RIGHT, false, true));
        Assert.AreEqual(Run.NEW.Height, landed.Height);
        Assert.AreEqual(landed.X, course.Feet(landed).Y, ERROR);
    }

    [TestMethod]
    public void SteppingOffAnEdgeFallsOntoTheLowerPlatformAndStopsOnTheWayBack()
    {
        var course = _Track(new(Vector2.Zero, new(EDGE, GROUND_Y), FLOOR_NORMAL_Y),
            new(new(EDGE, GROUND_Y), new(EDGE, -DROP_HEIGHT), WALL_NORMAL_Y), new(new(EDGE, -DROP_HEIGHT), new(END, -DROP_HEIGHT), FLOOR_NORMAL_Y));
        var walking = Run.NEW with { X = EDGE, FootY = GROUND_Y };
        var falling = course.Step(walking, new(RIGHT, false));
        Assert.IsLessThan(GROUND_Y, course.Feet(falling).Y);
        Assert.IsGreaterThan(-DROP_HEIGHT, course.Feet(falling).Y);
        var landed = _Walk(course, falling, CLIMB);
        Assert.AreEqual(-DROP_HEIGHT, course.Feet(landed).Y, ERROR);
        var blocked = _Walk(course, landed, FALL, -RIGHT);
        Assert.AreEqual(EDGE + RADIUS, blocked.X, ERROR);
        Assert.AreEqual(-DROP_HEIGHT, course.Feet(blocked).Y, ERROR);
    }

    [TestMethod]
    public void LandingAcrossTwoJoinedSlopesDoesNotTunnelUnderTheSeam()
    {
        const float X = 4.8f, AIR = 4.9f, DROP = -10, RISE = 2;
        var course = _Track(new(Vector2.Zero, new(EDGE, EDGE), FLOOR_NORMAL_Y),
            new(new(EDGE, EDGE), new(END, EDGE + (END - EDGE) / RISE), FLOOR_NORMAL_Y));
        var falling = Run.NEW with { X = X, Height = AIR - X, FootY = AIR, Velocity = DROP, Jumps = FIRST_JUMP };
        var landed = course.Step(falling, new(RIGHT, false, true));
        Assert.AreEqual(Run.NEW.Height, landed.Height);
        Assert.AreEqual(EDGE + (landed.X - EDGE) / RISE, course.Feet(landed).Y, ERROR);
    }

    [TestMethod]
    public void AirborneSaveRetainsTheSameLayerAndTrajectory()
    {
        const float UPPER = 10;
        var course = _Track(new(Vector2.Zero, new(END, GROUND_Y), FLOOR_NORMAL_Y),
            new(new(Run.NEW.X, UPPER), new(END, UPPER), FLOOR_NORMAL_Y));
        var upper = Run.NEW with { FootY = UPPER, Phase = Page.Playing };
        var flight = course.Step(upper, new(RIGHT, true));
        var saves = new Saves(Directory.CreateTempSubdirectory().FullName);
        var key = new SaveKey(Title.ShatteredCrystal, TEST_SLOT);
        saves.Write(key, flight);
        var loaded = saves.Read(key)!.Value;
        Assert.AreEqual(flight, loaded);
        Assert.AreEqual(UPPER, course.Feet(_Walk(course, loaded, CLIMB + FALL, IDLE_AXIS)).Y, ERROR);
        Assert.AreEqual(GROUND_Y, course.Feet(_Walk(course, Run.NEW, CLIMB)).Y, ERROR);
    }

    [TestMethod]
    public void ACheckpointOnALowerFloorRestoresThatFloor()
    {
        const float UPPER = 10;
        const string POST = "post", HAZARD = "enemy";
        var coast = new Coast([new(Vector2.Zero, new(END, GROUND_Y), FLOOR_NORMAL_Y),
            new(new(Run.NEW.X, UPPER), new(END, UPPER), FLOOR_NORMAL_Y)], RADIUS, BODY, SNAP, NORMAL, SPEED);
        var track = new Course([Vector3.UnitY * UPPER, new(END, UPPER, TRACK_DEPTH)],
            [new(Item.Post, EDGE, -UPPER, POST), new(Item.Enemy, UPPER, -UPPER, HAZARD)], coast: coast);
        var hurt = _Walk(track, Run.NEW with { FootY = GROUND_Y }, SLOPE);
        Assert.AreEqual(EDGE, hurt.Checkpoint);
        Assert.IsGreaterThan(Run.NEW.Guard, hurt.Guard);
        Assert.AreEqual(GROUND_Y, track.Feet(hurt).Y, ERROR);
    }

    [TestMethod]
    public void MissingSupportCannotLeaveThePlayerFallingForever()
    {
        var course = _Track(new CoastEdge(Vector2.Zero, new(EDGE, GROUND_Y), FLOOR_NORMAL_Y));
        var step = Run.NEW with { X = EDGE };
        var falling = course.Step(step, new(RIGHT, false));
        var restored = _Walk(course, falling, CLIMB + FALL, IDLE_AXIS);
        Assert.AreEqual(Run.NEW.X, restored.X);
        Assert.AreEqual(Run.NEW.Height, restored.Height);
    }

    [TestMethod]
    public void BeachHasFourCollectibleRingsOnThePlatformLeftOfSpawn()
    {
        const int COUNT = 4, WALK_LEFT = 90, CROSS = 50;
        var beach = _Beach();
        var step = _Walk(beach, Run.NEW, WALK_LEFT, -RIGHT);
        Assert.IsLessThan(Run.NEW.X, step.X);
        var launch = beach.Step(step, new(-RIGHT, true));
        var platform = _Walk(beach, launch, CROSS, -RIGHT);
        var landed = _Walk(beach, platform, FALL, IDLE_AXIS);
        var left = _Walk(beach, landed, CLIMB);
        Assert.AreEqual(COUNT, left.Rings);
        var saves = new Saves(Directory.CreateTempSubdirectory().FullName);
        var key = new SaveKey(Title.ShatteredCrystal, TEST_SLOT);
        saves.Write(key, left);
        var resumed = saves.Read(key)!.Value;
        Assert.AreEqual(left, resumed);
        Assert.AreEqual(COUNT, _Walk(beach, resumed, CLIMB, -RIGHT).Rings);
    }

    [TestMethod]
    public void BeachKeepsTheOldLedgerAndAddsEveryMainPlaneRingBeforeTheExit()
    {
        const int COUNT = 276, LEGACY = 83;
        var beach = _Beach();
        var rings = beach.Objects.Where(item => item.Kind == Item.Ring).ToArray();
        Assert.AreEqual(COUNT, rings.Length);
        Assert.AreEqual(COUNT, rings.Select(item => item.Name).Distinct().Count());
        Assert.IsTrue(rings.Take(LEGACY).All(item => item.X >= 0));
        Array.ForEach(rings, ring =>
        {
            var y = beach.Position(ring.X).Y + ring.Height;
            var run = Run.NEW with { X = ring.X, FootY = y, Height = AIRBORNE_HEIGHT };
            var collected = beach.Step(run, new(IDLE_AXIS, false));
            var index = Array.IndexOf(beach.Objects.ToArray(), ring);
            Assert.IsTrue(collected.Taken(index), ring.Name);
        });
    }

    [TestMethod]
    public void RingPickupUsesItsOwnBoundsAndRejectsTheLowerFloor()
    {
        const float AIR = 8, HIGH = 11, CENTER = 10, OFFSET = 2;
        var area = new PickupArea(new(EDGE - OFFSET, AIR), new(EDGE + OFFSET, HIGH));
        var marker = new Marker(Item.Ring, EDGE, CENTER, nameof(Item.Ring), Pickup: area);
        var track = new Course([Vector3.Zero, Vector3.UnitX * END], [marker]);
        var below = track.Step(Run.NEW with { X = EDGE }, new(IDLE_AXIS, false));
        Assert.AreEqual(Run.NEW.Rings, below.Rings);
        var jumping = below with { X = EDGE - OFFSET, Height = AIR + AIRBORNE_HEIGHT };
        var captured = track.Step(jumping, new(IDLE_AXIS, false));
        Assert.AreEqual(SINGLE_RING, captured.Rings);
        Assert.AreEqual(SINGLE_RING, track.Step(captured, new(IDLE_AXIS, false)).Rings);
    }

    private static Course _Beach()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, ROOT);
        if (!File.Exists(Path.Combine(folder, Title.ShatteredCrystal + StageReader.EXTENSION)))
            Assert.Inconclusive(ABSENT);

        return StageReader.Read(folder, Title.ShatteredCrystal);
    }

    private static Run _Walk(Course track, Run run, int frames, float direction = RIGHT) =>
        Enumerable.Range(0, frames).Aggregate(run, (current, _) => track.Step(current, new(direction, false)));

    [TestMethod]
    public void WalkStopsAtTheFirstStoneFaceAndJumpLandsOnTop()
    {
        var beach = _Beach();
        const float VALLEY = -603.75f, SEA_LEVEL_TOLERANCE = .0075f;
        Assert.AreEqual(BOTTOM, beach.Feet(Run.NEW with { X = VALLEY - START }).Y, ERROR);
        var blocked = _Walk(beach, Run.NEW, WALK);
        Assert.AreEqual(SEA, beach.Feet(blocked).Y, SEA_LEVEL_TOLERANCE);
        Assert.AreEqual(WALL - RADIUS, beach.Feet(blocked).X, ERROR);
        var jump = beach.Step(blocked, new(RIGHT, true));
        var landed = _Walk(beach, jump, CLIMB);
        landed = _Walk(beach, landed, FALL, IDLE_AXIS);
        Assert.AreEqual(TOP, beach.Feet(landed).Y, ERROR);
        Assert.AreEqual(Run.NEW.Jumps, landed.Jumps);
    }

    [TestMethod]
    public void AirborneFeetDoNotFollowTheDownhillCurve()
    {
        var beach = _Beach();
        const float CREST = -621.25f;
        var start = Run.NEW with { X = CREST - START };
        var launch = beach.Step(start, new(RIGHT, true));
        var moving = _Walk(beach, launch, SLOPE);
        var still = _Walk(beach, launch, SLOPE, IDLE_AXIS);
        Assert.AreEqual(beach.Feet(still).Y, beach.Feet(moving).Y, ERROR);
    }
}
