using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class CrystalMotionTests
{
    private const int ONE = 1, TWO = 2;
    private const string JUMP = "Jump", DOUBLE = "Jump_Double", FALL = "Jump_Fall_Loop";
    private const string IDLE = "Idle_A", RUN = "Run", SPRINT = "Sprint", LAND = "Jump_Land";
    private const string LAND_RUN = "Land_Run", LAND_SPRINT = "Land_Sprint";
    private static readonly Run GROUND = Run.NEW with { Phase = Page.Playing };
    private static readonly Run AIR = GROUND with { Height = ONE, Velocity = ONE, Jumps = ONE };

    [TestMethod]
    public void AirborneTransitionsUsePhysicsAndDoNotLoopTheTakeoff()
    {
        var jump = CrystalMotion.Rest.Next(AIR, true, false, true);
        Assert.AreEqual(JUMP, jump.Clip);
        Assert.IsFalse(jump.Loop);
        var second = jump.Next(AIR with { Jumps = TWO }, false, true, true);
        Assert.AreEqual(DOUBLE, second.Clip);
        var fall = second.Next(AIR with { Velocity = -ONE }, true, false, true);
        Assert.AreEqual(FALL, fall.Clip);
        Assert.IsTrue(fall.Loop);
    }

    [TestMethod]
    [DataRow(false, false, LAND, IDLE)]
    [DataRow(true, false, LAND_RUN, RUN)]
    [DataRow(true, true, LAND_SPRINT, SPRINT)]
    public void LandingPlaysOnceAndReturnsToTheCurrentGait(bool moving, bool dash, string landing, string gait)
    {
        var air = CrystalMotion.Rest.Next(AIR, moving, dash, true);
        var contact = air.Next(GROUND, moving, dash, true);
        Assert.AreEqual(landing, contact.Clip);
        Assert.IsFalse(contact.Loop);
        Assert.AreEqual(contact, contact.Next(GROUND, moving, dash, true));
        Assert.AreEqual(gait, contact.Next(GROUND, moving, dash, false).Clip);
        Assert.AreEqual(JUMP, contact.Next(AIR, moving, dash, true).Clip);
    }

    [TestMethod]
    public void LocalPreparationRequestsAllPlayableClipsEvenWithoutARom()
    {
        const string RECIPE = "../../../../Assets/Stages/ShatteredCrystal.Hero.glb.asset.json";
        var recipe = Pipeline.CrystalRecipe.Load(Path.Combine(AppContext.BaseDirectory, RECIPE));
        string[] expected = [IDLE, RUN, SPRINT, JUMP, DOUBLE, FALL, LAND, LAND_RUN, LAND_SPRINT];
        CollectionAssert.AreEquivalent(expected, recipe.Clips);
    }

    [TestMethod]
    public void RunningInterruptsAStationaryLanding()
    {
        var landing = CrystalMotion.Rest.Next(AIR, false, false, true).Next(GROUND, false, false, true);
        Assert.AreEqual(RUN, landing.Next(GROUND, true, false, true).Clip);
    }
}
