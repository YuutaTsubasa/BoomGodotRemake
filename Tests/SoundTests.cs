using System.Numerics;
using System.Text.Json;
using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class SoundTests
{
    private const float ORIGIN = 0, END = 20, RIGHT = 1;
    private static readonly Run START = Run.NEW with { Phase = Page.Playing };
    private static readonly Vector3[] PATH = [Vector3.Zero, Vector3.UnitX * END];

    [TestMethod]
    public void RejectedThirdJumpAndHeldDashAreSilent()
    {
        var course = new Course(PATH, []);
        var controls = new Controls(RIGHT, true, true);
        var jump = course.Step(START, controls);
        var second = course.Step(jump, controls);
        var third = course.Step(second, controls);
        CollectionAssert.AreEqual(new[] { Sound.Dash, Sound.Jump }, _Sounds(course, START, jump, true));
        CollectionAssert.AreEqual(new[] { Sound.DoubleJump }, _Sounds(course, jump, second));
        Assert.IsEmpty(_Sounds(course, second, third));
    }

    [TestMethod]
    public void SimultaneousPickupsPlayOncePerKind()
    {
        var course = new Course(PATH, [_Marker(Item.Ring), _Marker(Item.Ring), _Marker(Item.Crystal), _Marker(Item.Post)]);
        var controls = new Controls(RIGHT, false, true);
        var first = course.Step(START, controls);
        CollectionAssert.AreEquivalent(new[] { Sound.Ring, Sound.Crystal, Sound.Checkpoint }, _Sounds(course, START, first));
        Assert.IsEmpty(_Sounds(course, first, course.Step(first, controls)));
    }

    [TestMethod]
    public void SwitchAndBreakSoundsFollowSuccessfulContacts()
    {
        var course = new Course(PATH, [_Marker(Item.Ice), _Marker(Item.Crate), _Marker(Item.Enemy)]);
        var after = course.Step(START, new(RIGHT, false, true, true));
        CollectionAssert.AreEquivalent(new[] { Sound.FireMode, Sound.Ice, Sound.Crate, Sound.Enemy }, _Sounds(course, START, after));
    }

    [TestMethod]
    public void LossAndRespawnAreDistinctAndGuardDoesNotRepeat()
    {
        const int HELD = 4;
        var course = new Course(PATH, [_Marker(Item.Spikes)]);
        var controls = new Controls(ORIGIN, false);
        var before = START with { Rings = HELD };
        var after = course.Step(before, controls);
        CollectionAssert.AreEqual(new[] { Sound.Loss }, _Sounds(course, before, after));
        CollectionAssert.AreEqual(new[] { Sound.Hurt }, _Sounds(course, START, course.Step(START, controls)));
        Assert.IsEmpty(_Sounds(course, after, course.Step(after, controls)));
    }

    [TestMethod]
    public void SpringDoesNotAlsoTriggerJump()
    {
        var course = new Course(PATH, [_Marker(Item.Spring)]);
        var after = course.Step(START, new(RIGHT, false));
        CollectionAssert.AreEqual(new[] { Sound.Spring }, _Sounds(course, START, after));
    }

    [TestMethod]
    public void EachTitleMapsMenuAndMovementSoundsToKnownCues()
    {
        const string DIRECTORY = "../../../../Assets/Audio", RECIPE = ".asset.json", BANKS = "banks";
        Sound[] required = [Sound.Move, Sound.Select, Sound.Back, Sound.Confirm, Sound.Jump, Sound.DoubleJump,
            Sound.Dash, Sound.Land, Sound.Ring, Sound.Hurt, Sound.Loss, Sound.Checkpoint, Sound.Clear];
        Array.ForEach(Enum.GetValues<Title>(), title =>
        {
            var path = Path.Combine(AppContext.BaseDirectory, DIRECTORY, title + RECIPE);
            using var recipe = JsonDocument.Parse(File.ReadAllBytes(path));
            var sounds = recipe.RootElement.GetProperty(BANKS).EnumerateObject()
                .SelectMany(bank => bank.Value.EnumerateObject()).Select(cue => Enum.Parse<Sound>(cue.Name)).ToArray();
            CollectionAssert.AllItemsAreUnique(sounds);
            CollectionAssert.IsSubsetOf(required, sounds);
        });
    }

    private static Marker _Marker(Item item) => new(item, RIGHT, ORIGIN, item.ToString());

    private static Sound[] _Sounds(Course course, Run before, Run after, bool dash = false)
    {
        var sounds = new List<Sound>();
        ActionSounds.Play(course, before, after, dash, sounds.Add);
        return sounds.ToArray();
    }
}
