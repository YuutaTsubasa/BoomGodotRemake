using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Boom.Core;

namespace Boom.Pipeline;

public static class DeviceAsset
{
    private const int MAGIC = 0x46546c67, VERSION = 2, JSON_CHUNK = 0x4e4f534a, BIN_CHUNK = 0x004e4942;
    private const int JSON_OFFSET = 20, CHUNK_HEADER = 8, ALIGNMENT = 4;
    private const string URI = "uri", IMAGES = "images", BUFFERS = "buffers", NODES = "nodes", NAME = "name";
    private const string PNG_URI = "data:image/png;base64,", JPEG_URI = "data:image/jpeg;base64,";
    private static readonly byte[] PNG_HEADER = [137, 80, 78, 71, 13, 10, 26, 10];

    public static void Build(string reference, string inputFolder, string outputFolder)
    {
        const string SUFFIX = ".asset.json", SOURCE = "source", MOTION = "motionNode", TEMP = ".tmp";
        using var recipe = JsonDocument.Parse(File.ReadAllBytes(reference));
        var source = recipe.RootElement.GetProperty(SOURCE).GetString();
        var pivot = recipe.RootElement.GetProperty(MOTION).GetString();
        if (source is not (DeviceMotion.ANCHOR or DeviceMotion.FAN) ||
            Path.GetFileName(reference) != source + SUFFIX || string.IsNullOrWhiteSpace(pivot))
            throw new InvalidDataException("Invalid device reference.");

        var input = Path.Combine(inputFolder, source);
        var output = Path.Combine(outputFolder, source);
        var bytes = _ReadModel(input, inputFolder, pivot);
        if (bytes == null)
        {
            if (File.Exists(output))
                File.Delete(output);

            return;
        }

        if (File.Exists(output) && File.ReadAllBytes(output).AsSpan().SequenceEqual(bytes))
            return;

        Directory.CreateDirectory(outputFolder);
        File.WriteAllBytes(output + TEMP, bytes);
        File.Move(output + TEMP, output, true);
    }

    private static byte[]? _ReadModel(string input, string folder, string pivot)
    {
        if (!File.Exists(input))
            return null;

        try
        {
            return Pack(File.ReadAllBytes(input), pivot, image => File.ReadAllBytes(Path.Combine(folder, image)));
        }
        catch (FileNotFoundException missing)
        {
            Console.WriteLine($"Skipping {input}. Missing {missing.FileName}.");
            return null;
        }
    }

    public static byte[] Pack(byte[] glb, string motionNode, Func<string, byte[]> readImage)
    {
        using var reader = new BinaryReader(new MemoryStream(glb));
        if (glb.Length < JSON_OFFSET + CHUNK_HEADER || reader.ReadInt32() != MAGIC ||
            reader.ReadInt32() != VERSION || reader.ReadInt32() != glb.Length)
            throw new InvalidDataException("Invalid device GLB header.");

        var length = reader.ReadInt32();
        if (length <= 0 || length % ALIGNMENT != 0 || length > glb.Length - JSON_OFFSET - CHUNK_HEADER ||
            reader.ReadInt32() != JSON_CHUNK)
            throw new InvalidDataException("Invalid device JSON chunk.");

        var json = JsonNode.Parse(reader.ReadBytes(length));
        var binaryLength = reader.ReadInt32();
        if (binaryLength != glb.Length - JSON_OFFSET - length - CHUNK_HEADER || binaryLength <= 0 ||
            binaryLength % ALIGNMENT != 0 || reader.ReadInt32() != BIN_CHUNK || json?[BUFFERS] is not JsonArray buffers ||
            buffers is not [JsonObject buffer] || buffer[URI] != null || json[NODES] is not JsonArray nodes)
            throw new InvalidDataException("Expected a single embedded mesh buffer and scene nodes.");

        var parts = nodes.Where(n => n?[NAME]?.GetValue<string>() == motionNode).ToArray();
        if (parts is not [JsonObject moving] || nodes.Any(n => n != moving && n?[NAME]?.GetValue<string>() == DeviceMotion.PIVOT))
            throw new InvalidDataException($"Expected one device pivot named {motionNode}.");

        moving[NAME] = DeviceMotion.PIVOT;
        if (json[IMAGES] is JsonArray images)
            Array.ForEach(images.ToArray(), image => _Embed(image, readImage));

        return _Write(JsonSerializer.SerializeToUtf8Bytes(json), glb.AsSpan(JSON_OFFSET + length));
    }

    private static void _Embed(JsonNode? image, Func<string, byte[]> readImage)
    {
        const string LOCAL_PNG = @"(?i)\A[A-Za-z0-9_][A-Za-z0-9_. -]*\.png\z";
        if (image?[URI]?.GetValue<string>() is not { } name || name.StartsWith(PNG_URI, StringComparison.Ordinal)
            || name.StartsWith(JPEG_URI, StringComparison.Ordinal))
            return;

        if (!Regex.IsMatch(name, LOCAL_PNG, RegexOptions.CultureInvariant))
            throw new InvalidDataException("Use embedded textures or a local PNG filename.");

        var bytes = readImage(name);
        if (!bytes.AsSpan().StartsWith(PNG_HEADER))
            throw new InvalidDataException($"Invalid device PNG {name}.");

        image[URI] = PNG_URI + Convert.ToBase64String(bytes);
    }

    private static byte[] _Write(byte[] json, ReadOnlySpan<byte> binaryChunk)
    {
        const byte SPACE = 32;
        var padding = (ALIGNMENT - json.Length % ALIGNMENT) % ALIGNMENT;
        using var result = new MemoryStream();
        using var writer = new BinaryWriter(result);
        writer.Write(MAGIC);
        writer.Write(VERSION);
        writer.Write(checked(JSON_OFFSET + json.Length + padding + binaryChunk.Length));
        writer.Write(json.Length + padding);
        writer.Write(JSON_CHUNK);
        writer.Write(json);
        writer.Write(Enumerable.Repeat(SPACE, padding).ToArray());
        writer.Write(binaryChunk);
        return result.ToArray();
    }
}
