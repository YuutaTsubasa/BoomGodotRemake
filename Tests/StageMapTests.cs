using Boom.Core;
using System.Numerics;

namespace Boom.Tests;

[TestClass]
public sealed class StageMapTests
{
    private const int END = 20, FLOOR = 5, LEDGE = 10;
    private const float GROUND = 0, PICKUP_HEIGHT = 1;
    private const string ENEMY = "enemy", RING = "ring", SHARD = "shard", BOX = "box";

    [TestMethod]
    public void SideMapShowsActualPlatformsAndWorldHeight()
    {
        const float RADIUS = .45f, BODY = 1.7f, SNAP = .75f, UP = .22f, TERMINAL = 30;
        const float FLOOR_NORMAL_Y = 1, WALL_NORMAL_Y = 0, JUMP_HEIGHT = 1;
        var coast = new Coast([new(new(Run.NEW.X, LEDGE), new(END, LEDGE), FLOOR_NORMAL_Y),
            new(new(FLOOR, GROUND), new(FLOOR, FLOOR), WALL_NORMAL_Y)], RADIUS, BODY, SNAP, UP, TERMINAL);
        var course = new Course([Vector3.Zero, Vector3.UnitX * END], [], coast: coast);
        var map = new StageMap(course);
        var run = Run.NEW with { X = FLOOR, FootY = LEDGE + JUMP_HEIGHT, Height = JUMP_HEIGHT };
        Assert.AreEqual(new Vector2(FLOOR, -LEDGE - JUMP_HEIGHT), map.Player(run));
        Assert.AreEqual(new Vector2(END, -LEDGE), map.Lines.Single().B);
        Assert.AreEqual(-Vector2.UnitX, map.Direction(run with { FacingLeft = true }));
    }

    [TestMethod]
    public void TopViewFollowsTheRoadAndLateralMovementInsteadOfJumpHeight()
    {
        const float SIDE_LANE = 2;
        var course = new Course([Vector3.Zero, -Vector3.UnitZ * END],
            [new(Item.Ring, FLOOR, PICKUP_HEIGHT, RING, SIDE_LANE)], true);
        var map = new StageMap(course);
        var run = Run.NEW with { X = FLOOR, Height = LEDGE, Lane = SIDE_LANE };
        Assert.AreEqual(new Vector2(SIDE_LANE, -FLOOR), map.Player(run));
        Assert.AreEqual(map.Player(run), map.Pins.Single().Position);
        Assert.AreEqual(-Vector2.UnitY, map.Direction(run));
    }

    [TestMethod]
    public void CountersAndPinsUseTheOriginalPickupIndicesAfterResume()
    {
        const int SHARD_INDEX = 1, CRATE_INDEX = 2, FOUND = 1, TOTAL_SHARDS = 2, TOTAL_CRATES = 1;
        var course = new Course([Vector3.Zero, Vector3.UnitX * END],
            [new(Item.Enemy, Run.NEW.X, GROUND, ENEMY), new(Item.Crystal, FLOOR, PICKUP_HEIGHT, SHARD),
                new(Item.Crate, LEDGE, GROUND, BOX), new(Item.Crystal, END, PICKUP_HEIGHT, SHARD)]);
        var map = new StageMap(course);
        var run = Run.NEW.Take(SHARD_INDEX).Take(CRATE_INDEX) with { Shards = FOUND };
        Assert.AreEqual((FOUND, TOTAL_SHARDS), map.Count(Item.Crystal, run));
        Assert.AreEqual((FOUND, TOTAL_CRATES), map.Count(Item.Crate, run));
        Assert.AreEqual((Run.NEW.Shards, TOTAL_SHARDS), map.Count(Item.Crystal, Run.NEW));
        Assert.AreEqual(new Vector2(END, -PICKUP_HEIGHT), map.Pins.Single(pin => !run.Taken(pin.Index)).Position);
    }
}
