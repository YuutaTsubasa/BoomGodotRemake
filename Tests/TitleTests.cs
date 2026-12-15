using System.Text.Json;
using Boom.Pipeline;
using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class TitleTests
{
    private const int ZERO = 0, ONE = 1, TWO = 2, TEN = 10, END = 30;
    private const string MISSING = "Absent";
    private const uint IDENTITY = 0xdff7fdff;
    private const float EPSILON = .004f;

    [TestMethod]
    public void PackedCameraRestoresTheLargestComponent()
    {
        var q = TitleArchive.Decode(IDENTITY);
        Assert.AreEqual((float)ONE, q.W, EPSILON);
        Assert.AreEqual((float)ZERO, q.X, EPSILON);
        Assert.AreEqual((float)ZERO, q.Y, EPSILON);
        Assert.AreEqual((float)ZERO, q.Z, EPSILON);
    }

    [TestMethod]
    public void CameraTimeInterpolatesAndWraps()
    {
        var clip = new TitleShot(END,
            [new(ZERO, ZERO, ZERO, ZERO), new(TWO, TEN, ZERO, ZERO)],
            [new(ZERO, ZERO, ZERO, ZERO, ONE)]);
        Assert.AreEqual(TEN / TWO, clip.Sample(ONE).Position.X);
        Assert.AreEqual((float)ZERO, clip.Sample(TWO).Position.X);
    }

    private const int CRYSTAL = 6, FIRE = 4;

    [TestMethod]
    [DataRow(Title.ShatteredCrystal, CRYSTAL)]
    [DataRow(Title.FireAndIce, FIRE)]
    public void LocalCameraCyclesHaveMovingPathsAndUnitRotations(Title game, int count)
    {
        const string ROOT = "../../../../Game/Generated/Stages", SUFFIX = ".Camera.json";
        const string ABSENT = "Requires locally built title references.";
        var file = Path.Combine(AppContext.BaseDirectory, ROOT, game + SUFFIX);
        if (!File.Exists(file))
            Assert.Inconclusive(ABSENT);

        var shots = JsonSerializer.Deserialize<TitleShot[]>(File.ReadAllBytes(file));
        Assert.IsNotNull(shots);
        Assert.AreEqual(count, shots.Length);
        Array.ForEach(shots, shot =>
        {
            Assert.IsGreaterThan((float)ONE, shot.Duration);
            Assert.AreNotEqual(shot.Sample(ZERO).Position, shot.Sample(ONE).Position);
            Assert.AreEqual(shot.Sample(ZERO), shot.Sample(shot.Duration));
            Array.ForEach(shot.Keys, key => Assert.AreEqual((float)ONE, key.Rotation.Length(), EPSILON));
        });
    }

    [TestMethod]
    public void RejectsInvalidCameraBeforeWritingCache()
    {
        const string NAME = "Bad", FILE = "Bad.anim", TAG = "ANIM";
        const int SIZE = 512, TRACKS = 9, INDEX = 9, COUNT = 16, ROTATION = 24;
        var bytes = new byte[SIZE];
        System.Text.Encoding.ASCII.GetBytes(FILE + TAG).CopyTo(bytes, ZERO);
        var data = FILE.Length + INDEX;
        BitConverter.GetBytes(TRACKS).CopyTo(bytes, data);
        BitConverter.GetBytes(TWO).CopyTo(bytes, data + COUNT);
        BitConverter.GetBytes(ONE).CopyTo(bytes, data + ROTATION);
        Assert.ThrowsExactly<InvalidDataException>(() => TitleArchive.Camera(bytes, NAME));
    }

    [TestMethod]
    public void MissingMenuObjectsRejectWrongArchive()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => TitleArchive.World([], [MISSING]));
        Assert.ThrowsExactly<InvalidDataException>(() => TitleArchive.Camera([], MISSING));
    }
}
