using System.Text;
using System.Text.Json;
using Boom.Core;
using Boom.Pipeline;

namespace Boom.Tests;

[TestClass]
public sealed class DeviceAssetTests
{
    private const string ROTOR = "Rotor", MISSING = "Missing", TEXTURE = "paint.png", URI = "uri";
    private const string NODES = "nodes", NAME = "name", IMAGES = "images", PREFIX = "data:image/png;base64,";
    private const int JSON_OFFSET = 20, JSON_LENGTH = 12;
    private static readonly byte[] PNG = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [TestMethod]
    public void PackingPreservesBinaryDataAndAttachesTheTextureToTheMovingModel()
    {
        var model = _Model(TEXTURE);
        var result = DeviceAsset.Pack(model, ROTOR, name =>
        {
            Assert.AreEqual(TEXTURE, name);
            return PNG;
        });
        using var json = JsonDocument.Parse(result.AsMemory(JSON_OFFSET, BitConverter.ToInt32(result, JSON_LENGTH)));
        var root = json.RootElement;
        Assert.AreEqual(DeviceMotion.PIVOT, root.GetProperty(NODES)[0].GetProperty(NAME).GetString());
        Assert.AreEqual(PREFIX + Convert.ToBase64String(PNG), root.GetProperty(IMAGES)[0].GetProperty(URI).GetString());
        var tail = model.AsSpan(JSON_OFFSET + BitConverter.ToInt32(model, JSON_LENGTH));
        Assert.IsTrue(result.AsSpan().EndsWith(tail));
    }

    [TestMethod]
    [DataRow("../other.png")]
    [DataRow("https://example.org/image.png")]
    [DataRow("C:/image.png")]
    public void ExternalPathsAreRejectedBeforeOpeningTheTexture(string path)
    {
        var opened = false;
        Assert.ThrowsExactly<InvalidDataException>(() => DeviceAsset.Pack(_Model(path), ROTOR, _ =>
        {
            opened = true;
            return PNG;
        }));
        Assert.IsFalse(opened);
    }

    [TestMethod]
    public void RejectsTruncatedInputsAndMissingPivots()
    {
        Assert.ThrowsExactly<InvalidDataException>(() => DeviceAsset.Pack([], ROTOR, _ => PNG));
        Assert.ThrowsExactly<InvalidDataException>(() => DeviceAsset.Pack(_Model(TEXTURE), MISSING, _ => PNG));
        Assert.ThrowsExactly<InvalidDataException>(() => DeviceAsset.Pack(_Model(TEXTURE), ROTOR, _ => []));
    }

    [TestMethod]
    public void MotionUsesSavedTicksAndInterpolatesBetweenUpdates()
    {
        const int REPEAT_TICKS = 300, SAMPLE_TICK = 12;
        const float HALF_TICK = .5f, START = 0;
        var pose = DeviceMotion.Sample(SAMPLE_TICK, HALF_TICK);
        Assert.AreEqual(pose, DeviceMotion.Sample(SAMPLE_TICK + REPEAT_TICKS, HALF_TICK));
        Assert.AreNotEqual(pose.Rotation, DeviceMotion.Sample(SAMPLE_TICK, START).Rotation);
        Assert.AreNotEqual(pose.Pulse, DeviceMotion.Sample(SAMPLE_TICK, START).Pulse);
    }

    [TestMethod]
    public void UpdatingTheTextureRebuildsTheModelAndMissingSourcesRemoveOnlyItsOutput()
    {
        const string RECIPE = "Fan.glb.asset.json", CONFIG = """{"source":"Fan.glb","motionNode":"Rotor"}""";
        const string OUTPUT = "output";
        var folder = Directory.CreateTempSubdirectory().FullName;
        var destination = Path.Combine(folder, OUTPUT);
        var reference = Path.Combine(folder, RECIPE);
        var fan = Path.Combine(folder, DeviceMotion.FAN);
        var texture = Path.Combine(folder, TEXTURE);
        var output = Path.Combine(destination, DeviceMotion.FAN);
        var other = Path.Combine(destination, DeviceMotion.ANCHOR);
        File.WriteAllText(reference, CONFIG);
        File.WriteAllBytes(fan, _Model(TEXTURE));
        File.WriteAllBytes(texture, PNG);
        DeviceAsset.Build(reference, folder, destination);
        var initial = File.ReadAllBytes(output);
        File.WriteAllBytes(texture, [.. PNG, .. PNG]);
        DeviceAsset.Build(reference, folder, destination);
        Assert.IsFalse(initial.SequenceEqual(File.ReadAllBytes(output)));
        File.WriteAllBytes(other, initial);
        File.Delete(texture);
        DeviceAsset.Build(reference, folder, destination);
        Assert.IsFalse(File.Exists(output));
        File.WriteAllBytes(texture, PNG);
        DeviceAsset.Build(reference, folder, destination);
        Assert.IsTrue(File.Exists(output));
        File.Delete(fan);
        DeviceAsset.Build(reference, folder, destination);
        Assert.IsFalse(File.Exists(output));
        CollectionAssert.AreEqual(initial, File.ReadAllBytes(other));
    }

    private static byte[] _Model(string texture)
    {
        const int MAGIC = 0x46546c67, VERSION = 2, JSON = 0x4e4f534a, BINARY = 0x004e4942;
        const int ALIGNMENT = 4, CHUNK_HEADER = 8, BUFFER_SIZE = 4, BUFFER_VALUE = 123456;
        const string TEMPLATE = """
            {"asset":{"version":"2.0"},"nodes":[{"name":"Rotor","mesh":0}],"meshes":[{"primitives":[]}],
            "images":[{"uri":"$image"}],"buffers":[{"byteLength":4}]}
            """;
        const string IMAGE = "$image";
        var text = TEMPLATE.Replace(IMAGE, texture);
        var length = (text.Length + ALIGNMENT - 1) / ALIGNMENT * ALIGNMENT;
        using var output = new MemoryStream();
        using var writer = new BinaryWriter(output);
        writer.Write(MAGIC);
        writer.Write(VERSION);
        writer.Write(JSON_OFFSET + length + CHUNK_HEADER + BUFFER_SIZE);
        writer.Write(length);
        writer.Write(JSON);
        writer.Write(Encoding.UTF8.GetBytes(text.PadRight(length)));
        writer.Write(BUFFER_SIZE);
        writer.Write(BINARY);
        writer.Write(BUFFER_VALUE);
        return output.ToArray();
    }
}
