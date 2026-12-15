using System.Numerics;
using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class CoastCameraTests
{
    private const float JUMP_APEX = 4.65f, SPRING_APEX = 10, DASH_STEP = .52f, HALF_TICK = .5f;
    private const int TURN_TICKS = 40;
    private const float NO_LEAD = 0;
    private static readonly CoastCamera START = CoastCamera.Start(Vector3.Zero, false);

    [TestMethod]
    public void AnOrdinaryJumpDoesNotPanWhenTheFloorChangesUnderfoot()
    {
        var peak = Vector3.UnitY * JUMP_APEX;
        var up = START.Step(peak, true, false);
        var down = up.Step(peak * HALF_TICK, true, false);
        Assert.AreEqual(START.Anchor, up.Anchor);
        Assert.AreEqual(START.Anchor, down.Anchor);
        Assert.AreEqual(START.Anchor, down.Step(Vector3.Zero, false, false).Anchor);
    }

    [TestMethod]
    public void HighLaunchAndDropKeepThePlayerInFrame()
    {
        const float TOP_MARGIN = 5, BOTTOM_MARGIN = 3;
        var peak = Vector3.UnitY * SPRING_APEX;
        var high = START.Step(peak, true, false);
        Assert.IsLessThan(TOP_MARGIN, high.Feet.Y - high.Anchor.Y);
        var low = high.Step(-peak, true, false);
        Assert.IsLessThan(BOTTOM_MARGIN, low.Anchor.Y - low.Feet.Y);
    }

    [TestMethod]
    public void BriefReversalCannotSwingTheLookAhead()
    {
        var tap = START.Step(-Vector3.UnitX * DASH_STEP, false, true);
        Assert.AreEqual(START.LookAhead, tap.LookAhead);
        var held = Enumerable.Range(1, TURN_TICKS).Aggregate(START, (camera, tick) =>
            camera.Step(-Vector3.UnitX * DASH_STEP * tick, false, true));
        Assert.IsLessThan(NO_LEAD, held.LookAhead);
    }

    [TestMethod]
    public void RenderSamplesInterpolateBothPosesWithoutAdvancingPhysics()
    {
        var next = START.Step(Vector3.UnitX * DASH_STEP, false, false);
        var half = START.Interpolate(next, HALF_TICK);
        Assert.AreEqual(next.Feet * HALF_TICK, half.Feet);
        Assert.AreEqual(next.Anchor * HALF_TICK, half.Anchor);
        Assert.AreEqual(half, START.Interpolate(next, HALF_TICK));
    }

    [TestMethod]
    public void RespawnRebasesBothFramesWithoutSweepingAcrossTheLevel()
    {
        const float CHECKPOINT = 200;
        var feet = Vector3.UnitX * CHECKPOINT;
        var reset = START.Step(feet, false, true);
        Assert.AreEqual(CoastCamera.Start(feet, true), reset);
        Assert.AreEqual(reset, START.Interpolate(reset, HALF_TICK));
    }
}
