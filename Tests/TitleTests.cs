using System.Numerics;
using System.Text.Json;
using Boom.Pipeline;
using Boom.Core;

namespace Boom.Tests;

[TestClass]
public sealed class TitleTests
{
    private const float START_TIME = 0;
    private const string MISSING = "Absent";
    private const uint IDENTITY = 0xdff7fdff;
    private const float EPSILON = .004f;

    [TestMethod]
    public void PackedCameraRestoresTheLargestComponent()
    {
        var q = TitleArchive.Decode(IDENTITY);
        Assert.AreEqual(Quaternion.Identity.W, q.W, EPSILON);
        Assert.AreEqual(Quaternion.Identity.X, q.X, EPSILON);
        Assert.AreEqual(Quaternion.Identity.Y, q.Y, EPSILON);
        Assert.AreEqual(Quaternion.Identity.Z, q.Z, EPSILON);
    }

    [TestMethod]
    public void CameraTimeInterpolatesAndWraps()
    {
        const float FOV = 30, DURATION = 2, MIDPOINT_TIME = 1, MIDPOINT_X = 5, END_X = 10, ORIGIN = 0;
        var rotation = Quaternion.Identity;
        var clip = new TitleShot(FOV,
            [new(START_TIME, ORIGIN, ORIGIN, ORIGIN), new(DURATION, END_X, ORIGIN, ORIGIN)],
            [new(START_TIME, rotation.X, rotation.Y, rotation.Z, rotation.W)]);
        Assert.AreEqual(MIDPOINT_X, clip.Sample(MIDPOINT_TIME).Position.X);
        Assert.AreEqual(ORIGIN, clip.Sample(DURATION).Position.X);
    }

    private const int CRYSTAL_SHOTS = 6, FIRE_AND_ICE_SHOTS = 4;

    [TestMethod]
    [DataRow(Title.ShatteredCrystal, CRYSTAL_SHOTS)]
    [DataRow(Title.FireAndIce, FIRE_AND_ICE_SHOTS)]
    public void LocalCameraCyclesHaveMovingPathsAndUnitRotations(Title game, int count)
    {
        const float SAMPLE_TIME = 1, UNIT_LENGTH = 1;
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
            Assert.IsGreaterThan(SAMPLE_TIME, shot.Duration);
            Assert.AreNotEqual(shot.Sample(START_TIME).Position, shot.Sample(SAMPLE_TIME).Position);
            Assert.AreEqual(shot.Sample(START_TIME), shot.Sample(shot.Duration));
            Array.ForEach(shot.Keys, key => Assert.AreEqual(UNIT_LENGTH, key.Rotation.Length(), EPSILON));
        });
    }

    [TestMethod]
    public void RejectsInvalidCameraBeforeWritingCache()
    {
        const string NAME = "Bad", FILE = "Bad.anim", TAG = "ANIM";
        const int SIZE = 512, TRACKS = 9, TRACKS_OFFSET = 9, HEADER_START = 0;
        const int POSITION_OFFSET = 16, ROTATION_OFFSET = 24, POSITION_KEYS = 2, ROTATION_KEYS = 1;
        var bytes = new byte[SIZE];
        System.Text.Encoding.ASCII.GetBytes(FILE + TAG).CopyTo(bytes, HEADER_START);
        var data = FILE.Length + TRACKS_OFFSET;
        BitConverter.GetBytes(TRACKS).CopyTo(bytes, data);
        BitConverter.GetBytes(POSITION_KEYS).CopyTo(bytes, data + POSITION_OFFSET);
        BitConverter.GetBytes(ROTATION_KEYS).CopyTo(bytes, data + ROTATION_OFFSET);
        Assert.ThrowsExactly<InvalidDataException>(() => TitleArchive.Camera(bytes, NAME));
    }

    [TestMethod]
    public void MissingMenuObjectsRejectWrongArchive()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => TitleArchive.World([], [MISSING]));
        Assert.ThrowsExactly<InvalidDataException>(() => TitleArchive.Camera([], MISSING));
    }
}
