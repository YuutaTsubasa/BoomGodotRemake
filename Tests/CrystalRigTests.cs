using Boom.Pipeline;

namespace Boom.Tests;

[TestClass]
public sealed class CrystalRigTests
{
    private const string SOURCE = "../../../../private/stages/sc-beach.asan";
    private const string RECIPE = "../../../../Assets/Stages/ShatteredCrystal.Hero.glb.asset.json";
    private const int ZERO = 0, ONE = 1, BONES = 57, PARTS = 7, VERTICES = 3213, TEXTURES = 2, CLIPS = 9;
    private const float EPSILON = .001f;

    private static readonly byte[] TRUNCATED = [65, 83, 65, 78, 255, 255, 255, 127];

    [TestMethod]
    public void TruncatedSectionsAreRejectedBeforeReadingChildren()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => CrystalRig.Read(TRUNCATED, _Recipe()));
    }

    [TestMethod]
    public void LocalHeroUsesTheCompleteBindHierarchyAndPaletteWeights()
    {
        var rig = _Read();
        Assert.AreEqual(BONES, rig.Bones.Length);
        Assert.AreEqual(PARTS, rig.Parts.Length);
        Assert.AreEqual(VERTICES, rig.Parts.Sum(p => p.Vertices.Length));
        Assert.AreEqual(TEXTURES, rig.Parts.Select(p => p.Material).Distinct().Count());
        Assert.AreEqual(ONE, rig.Bones.Count(b => b.Parent < ZERO));
        Assert.IsTrue(rig.Bones.Select((b, i) => b.Parent < i).All(valid => valid));
        Array.ForEach(rig.Parts.SelectMany(p => p.Vertices).ToArray(), v =>
        {
            Assert.AreEqual((float)ONE, v.Weights.X + v.Weights.Y + v.Weights.Z + v.Weights.W, EPSILON);
            Assert.IsTrue(v.Joints.All(j => j < BONES));
        });
    }

    [TestMethod]
    public void LocalIdleQuillOffsetsAgreeWithTheHeadBindFrame()
    {
        const string HEAD = "head", QUILL = "CloakA1", IDLE = "Idle_A";
        var rig = _Read();
        var quill = Array.FindIndex(rig.Bones, bone => bone.Name == QUILL);
        var parent = rig.Bones[rig.Bones[quill].Parent];
        Assert.AreEqual(HEAD, parent.Name);
        var offset = rig.Clips.Single(c => c.Name == IDLE).Tracks.Single(t => t.Joint == quill).Positions.First();
        var point = System.Numerics.Vector3.Transform(offset.Position, parent.Bind);
        Assert.AreEqual(rig.Bones[quill].Bind.Translation.Z, point.Z, EPSILON);
    }

    [TestMethod]
    public void EachLocalClipAnimatesAllBonesOnItsOwnTimeline()
    {
        var rig = _Read();
        Assert.AreEqual(CLIPS, rig.Clips.Length);
        Array.ForEach(rig.Clips, clip =>
        {
            Assert.AreEqual(BONES, clip.Tracks.Length);
            Assert.AreEqual(BONES, clip.Tracks.Select(t => t.Joint).Distinct().Count());
            Assert.IsTrue(clip.Tracks.Any(t => t.Rotations.Length > ONE));
            Assert.IsTrue(clip.Tracks.All(t => t.Rotations.All(q => Math.Abs(q.Rotation.Length() - ONE) < EPSILON)));
            Assert.AreEqual(clip.Duration, clip.Tracks.Max(t => Math.Max(t.Positions.Last().Time, t.Rotations.Last().Time)), EPSILON);
        });
    }

    [TestMethod]
    public void GlbReferencesEveryJointAndBothTextures()
    {
        const string SKINS = "skins", JOINTS = "joints", IMAGES = "images", ANIMATIONS = "animations", CHANNELS = "channels";
        const int CHANNELS_PER_BONE = 2, HEADER = 20, LENGTH = 12;
        var rig = _Read();
        var bytes = CrystalGlb.Encode(rig, [TRUNCATED, TRUNCATED]);
        using var json = System.Text.Json.JsonDocument.Parse(bytes.AsMemory(HEADER, BitConverter.ToInt32(bytes, LENGTH)));
        var root = json.RootElement;
        Assert.AreEqual(BONES, root.GetProperty(SKINS)[ZERO].GetProperty(JOINTS).GetArrayLength());
        Assert.AreEqual(TEXTURES, root.GetProperty(IMAGES).GetArrayLength());
        Assert.AreEqual(CLIPS, root.GetProperty(ANIMATIONS).GetArrayLength());
        Assert.AreEqual(BONES * CHANNELS_PER_BONE, root.GetProperty(ANIMATIONS)[ZERO].GetProperty(CHANNELS).GetArrayLength());
    }

    private static CrystalRecipe _Recipe() => CrystalRecipe.Load(Path.Combine(AppContext.BaseDirectory, RECIPE));

    private static CrystalRig _Read()
    {
        const string ABSENT = "Requires a locally prepared SC archive.";
        var path = Path.Combine(AppContext.BaseDirectory, SOURCE);
        if (!File.Exists(path))
            Assert.Inconclusive(ABSENT);

        return CrystalRig.Read(File.ReadAllBytes(path), _Recipe());
    }
}
