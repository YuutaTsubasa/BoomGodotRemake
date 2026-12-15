using Boom.Core;
using System.Numerics;

namespace Boom.Tests;

[TestClass]
public sealed class StageMapTests
{
    private const int ZERO = 0, ONE = 1, TWO = 2, END = 20, FLOOR = 5, LEDGE = 10;
    private const string RING = "ring", SHARD = "shard", BOX = "box";

    [TestMethod]
    public void SideMapShowsActualPlatformsAndWorldHeight()
    {
        const float RADIUS = .45f, BODY = 1.7f, SNAP = .75f, UP = .22f, TERMINAL = 30;
        var coast = new Coast([new(new(ZERO, LEDGE), new(END, LEDGE), ONE),
            new(new(FLOOR, ZERO), new(FLOOR, FLOOR), ZERO)], RADIUS, BODY, SNAP, UP, TERMINAL);
        var course = new Course([Vector3.Zero, Vector3.UnitX * END], [], coast: coast);
        var map = new StageMap(course);
        var run = Run.NEW with { X = FLOOR, FootY = LEDGE + ONE, Height = ONE };
        Assert.AreEqual(new Vector2(FLOOR, -LEDGE - ONE), map.Player(run));
        Assert.AreEqual(new Vector2(END, -LEDGE), map.Lines.Single().B);
        Assert.AreEqual(-Vector2.UnitX, map.Direction(run with { FacingLeft = true }));
    }

    [TestMethod]
    public void TopViewFollowsTheRoadAndLateralMovementInsteadOfJumpHeight()
    {
        var course = new Course([Vector3.Zero, -Vector3.UnitZ * END],
            [new(Item.Ring, FLOOR, ONE, RING, TWO)], true);
        var map = new StageMap(course);
        var run = Run.NEW with { X = FLOOR, Height = LEDGE, Lane = TWO };
        Assert.AreEqual(new Vector2(TWO, -FLOOR), map.Player(run));
        Assert.AreEqual(map.Player(run), map.Pins.Single().Position);
        Assert.AreEqual(-Vector2.UnitY, map.Direction(run));
    }

    [TestMethod]
    public void CountersAndPinsUseTheOriginalPickupIndicesAfterResume()
    {
        var course = new Course([Vector3.Zero, Vector3.UnitX * END],
            [new(Item.Enemy, ZERO, ZERO, RING), new(Item.Crystal, FLOOR, ONE, SHARD),
                new(Item.Crate, LEDGE, ZERO, BOX), new(Item.Crystal, END, ONE, SHARD)]);
        var map = new StageMap(course);
        var run = Run.NEW.Take(ONE).Take(TWO) with { Shards = ONE };
        Assert.AreEqual((ONE, TWO), map.Count(Item.Crystal, run));
        Assert.AreEqual((ONE, ONE), map.Count(Item.Crate, run));
        Assert.AreEqual((ZERO, TWO), map.Count(Item.Crystal, Run.NEW));
        Assert.AreEqual(new Vector2(END, -ONE), map.Pins.Single(pin => !run.Taken(pin.Index)).Position);
    }
}
