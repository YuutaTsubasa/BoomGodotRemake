using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class EpisodeTests
{
    private static readonly Session SLOTS = Session.INITIAL.Accept().Accept();

    [TestMethod]
    public void EveryNewFilePlaysTheIntroThenEntersTheStage()
    {
        Array.ForEach(Enum.GetValues<Title>(), game =>
        {
            var movie = (SLOTS with { Game = game }).Accept();
            Assert.AreEqual(Page.Movie, movie.Page);
            Assert.AreEqual(Page.Movie, movie.Run.Phase);
            var stage = movie.Accept();
            Assert.AreEqual(Page.Playing, stage.Page);
            Assert.AreEqual(stage, stage.Accept());
        });
    }

    [TestMethod]
    public void OldEntryPagesResumeWithoutASecondPrompt()
    {
        const int BEST_TICKS = 1;
        var map = SLOTS.Accept(Run.NEW with { Phase = Page.Map });
        Assert.AreEqual(Page.Movie, map.Page);
        var briefing = SLOTS.Accept(Run.NEW with { Phase = Page.Briefing, Cleared = true, Best = BEST_TICKS });
        Assert.AreEqual(Page.Playing, briefing.Page);
        Assert.AreEqual(Page.Playing, briefing.Run.Phase);
        Assert.AreEqual(BEST_TICKS, briefing.Run.Best);
    }

    [TestMethod]
    public void EachEpisodePageRestoresThroughTheSlot()
    {
        var storage = new Saves(Directory.CreateTempSubdirectory().FullName);
        Array.ForEach(new[] { Page.Map, Page.Movie, Page.Playing, Page.Chase, Page.Encounter, Page.Outro, Page.Results }, phase =>
        {
            var run = Run.NEW with { Phase = phase, Cleared = phase is Page.Map or Page.Outro or Page.Results };
            storage.Write(SLOTS.Key, run);
            var resumed = SLOTS.Accept(storage.Read(SLOTS.Key));
            Assert.AreEqual(phase, resumed.Page);
            Assert.AreEqual(run, resumed.Run);
        });
    }

    [TestMethod]
    public void ResultsReturnToMapAndReplayPreservesCompletion()
    {
        const int COLLECTED_RINGS = 1;
        var run = Run.NEW with { Phase = Page.Outro, Cleared = true, Rings = COLLECTED_RINGS };
        var results = SLOTS.Accept(run).Accept();
        Assert.AreEqual(Page.Results, results.Page);
        var map = results.Accept();
        Assert.AreEqual(Page.Map, map.Page);
        var replay = map.Accept().Accept();
        Assert.AreEqual(Page.Playing, replay.Page);
        Assert.AreEqual(Run.NEW.Rings, replay.Run.Rings);
        Assert.IsTrue(replay.Run.Cleared);
    }
}
