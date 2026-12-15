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
    private const string FAN_REFERENCE = "Fan.glb.asset.json", DEVICE_OUTPUT = "output";
    private const string ARCHIVE = "Levels/Test/Parts.asan.cooked", MESH_NAME = "TestFan";
    private const string PAINT = "Finish_C.tga", MAPPED_TEXTURE = "Finish_C.png";
    private const string REFERENCE = """
        {"source":"/Levels/Test/Parts.asan.cooked","geometry":"TestFan",
        "textures":{"paint.png":"Finish_C.tga","unused.png":"Unused_C.tga"},
        "motionNode":"Rotor","output":"Fan.glb"}
        """;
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
    public void ArchiveReferencePrefersNamedGeometryAndOnlyReadsReferencedTextures()
    {
        const string MODEL = "TestFan.glb";
        var folder = Directory.CreateTempSubdirectory().FullName;
        var directory = Directory.CreateDirectory(Path.Combine(folder, ARCHIVE)).FullName;
        var reference = Path.Combine(folder, FAN_REFERENCE);
        var destination = Path.Combine(folder, DEVICE_OUTPUT);
        var output = Path.Combine(destination, DeviceMotion.FAN);
        var model = Path.Combine(directory, MODEL);
        var png = Path.Combine(directory, MAPPED_TEXTURE);
        var legacy = _Model(TEXTURE);
        byte[] mapped = [.. PNG, .. PNG];
        File.WriteAllText(reference, REFERENCE);
        File.WriteAllBytes(Path.Combine(folder, DeviceMotion.FAN), legacy);
        File.WriteAllBytes(Path.Combine(folder, TEXTURE), PNG);
        DeviceAsset.Build(reference, folder, destination);
        var original = File.ReadAllBytes(output);
        CollectionAssert.AreEqual(DeviceAsset.Pack(legacy, ROTOR, _ => PNG), original);

        File.WriteAllBytes(model, legacy);
        File.WriteAllBytes(png, mapped);
        DeviceAsset.Build(reference, folder, destination);
        CollectionAssert.AreEqual(DeviceAsset.Pack(legacy, ROTOR, _ => mapped), File.ReadAllBytes(output));
        File.Delete(png);
        DeviceAsset.Build(reference, folder, destination);
        Assert.IsFalse(File.Exists(output));
        File.Delete(model);
        DeviceAsset.Build(reference, folder, destination);
        CollectionAssert.AreEqual(original, File.ReadAllBytes(output));
    }

    [TestMethod]
    [DataRow(ARCHIVE, "../Parts.asan.cooked")]
    [DataRow(ARCHIVE, "/host/share/Parts.asan.cooked")]
    [DataRow(ARCHIVE, "C:/Parts.asan.cooked")]
    [DataRow(MESH_NAME, "../TestFan")]
    [DataRow(PAINT, "../Finish_C.tga")]
    [DataRow(TEXTURE, "file:///paint.png")]
    [DataRow(DeviceMotion.FAN, DeviceMotion.ANCHOR)]
    public void UnsafeOrMismatchedReferencesCannotRemoveCachedModels(string token, string invalid)
    {
        var folder = Directory.CreateTempSubdirectory().FullName;
        var destination = Directory.CreateDirectory(Path.Combine(folder, DEVICE_OUTPUT)).FullName;
        var output = Path.Combine(destination, DeviceMotion.FAN);
        var reference = Path.Combine(folder, FAN_REFERENCE);
        var original = _Model(TEXTURE);
        File.WriteAllBytes(output, original);
        File.WriteAllText(reference, REFERENCE.Replace(token, invalid));
        Assert.ThrowsExactly<InvalidDataException>(() => DeviceAsset.Build(reference, folder, destination));
        CollectionAssert.AreEqual(original, File.ReadAllBytes(output));
    }

    [TestMethod]
    public void UpdatingTheTextureRebuildsTheModelAndMissingSourcesRemoveOnlyItsOutput()
    {
        const string CONFIG = """{"source":"Fan.glb","motionNode":"Rotor"}""";
        var folder = Directory.CreateTempSubdirectory().FullName;
        var destination = Path.Combine(folder, DEVICE_OUTPUT);
        var reference = Path.Combine(folder, FAN_REFERENCE);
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

    [TestMethod]
    public void RejectsUnsafePartNamesInDeviceRecipes()
    {
        const string UNSAFE = """
            {"source":"/Levels/Test/Parts.asan.cooked","geometry":"TestFan",
            "staticParts":["../BadPart"],"movingParts":["GoodPart"],
            "textures":{"paint.png":"Finish_C.tga"},"motionNode":"Rotor","output":"Fan.glb"}
            """;
        var folder = Directory.CreateTempSubdirectory().FullName;
        var reference = Path.Combine(folder, FAN_REFERENCE);
        File.WriteAllText(reference, UNSAFE);
        Assert.ThrowsExactly<InvalidDataException>(() => DeviceRecipe.Load(reference));
    }

    [TestMethod]
    public void LocalAnchorAndFanRecipesExtractAndPackFromBeachArchive()
    {
        const string ARCHIVE_PATH = "../../../../private/stages/sc-beach.asan";
        const string ANCHOR_RECIPE = "../../../../Assets/Devices/Anchor.glb.asset.json";
        const string FAN_RECIPE = "../../../../Assets/Devices/Fan.glb.asset.json";
        const string ABSENT = "Requires a locally prepared SC archive.";
        const string TRANSLATION = "translation", ROTATION = "rotation";
        const int ANCHOR_TEXTURES = 4, FAN_TEXTURES = 3, DEVICE_NODES = 2, EXPECTED_PIVOTS = 1;
        var source = Path.Combine(AppContext.BaseDirectory, ARCHIVE_PATH);
        if (!File.Exists(source))
            Assert.Inconclusive(ABSENT);

        var bytes = File.ReadAllBytes(source);
        _VerifyExtracted(bytes, Path.Combine(AppContext.BaseDirectory, ANCHOR_RECIPE), ANCHOR_TEXTURES, TRANSLATION);
        _VerifyExtracted(bytes, Path.Combine(AppContext.BaseDirectory, FAN_RECIPE), FAN_TEXTURES, ROTATION);

        static void _VerifyExtracted(byte[] archiveBytes, string recipePath, int expectedTextures, string pivotTransform)
        {
            var recipe = DeviceRecipe.Load(recipePath);
            var extracted = CrystalDevice.Extract(archiveBytes, recipe);
            using (var raw = JsonDocument.Parse(extracted.AsMemory(JSON_OFFSET, BitConverter.ToInt32(extracted, JSON_LENGTH))))
            {
                var root = raw.RootElement;
                Assert.AreEqual(DEVICE_NODES, root.GetProperty(NODES).GetArrayLength());
                Assert.AreEqual(expectedTextures, root.GetProperty(IMAGES).GetArrayLength());
                var moving = root.GetProperty(NODES).EnumerateArray()
                    .Single(node => node.GetProperty(NAME).GetString() == recipe.MotionNode);
                Assert.IsTrue(moving.TryGetProperty(pivotTransform, out _));
            }

            var packed = DeviceAsset.Pack(extracted, recipe.MotionNode, _ => PNG);
            using var final = JsonDocument.Parse(packed.AsMemory(JSON_OFFSET, BitConverter.ToInt32(packed, JSON_LENGTH)));
            var finalRoot = final.RootElement;
            Assert.AreEqual(EXPECTED_PIVOTS, finalRoot.GetProperty(NODES).EnumerateArray()
                .Count(node => node.GetProperty(NAME).GetString() == DeviceMotion.PIVOT));
            Assert.IsTrue(finalRoot.GetProperty(IMAGES).EnumerateArray()
                .All(image => image.GetProperty(URI).GetString()!.StartsWith(PREFIX, StringComparison.Ordinal)));
        }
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
