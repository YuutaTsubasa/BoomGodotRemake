using System.Security.Cryptography;
using System.Text.Json;
using Godot;

namespace Boom;

internal static class StageModel
{
    public const string IDLE = "idle", RUN = "run_8_notran", AIR = "jump_idle", DASH = "run_fast", GUARD = "nav_guard", CLEAR = "nav_celebrate";
    private const string ANIMATIONS = "animations", IMAGES = "images", NAME = "name", TYPE = "mimeType";
    private const string USED = "extensionsUsed", REQUIRED = "extensionsRequired", TEXTURES = "textures";
    private const string SOURCE = "source", PNG = "image/png";
    private const int HASH_OFFSET = 0, FILE_START = 0, DEFAULT_BYTE_OFFSET = 0;
    private const int HEADER = 12, CHUNK = 8, ALIGN = 4;
    private static readonly string[] CLIPS = [IDLE, RUN, AIR, DASH, CLEAR, GUARD];

    public static Node3D Load(string path, bool adapt = false)
    {
        using var document = new GltfDocument();
        using var state = new GltfState();
        var error = adapt
            ? document.AppendFromBuffer(_Prepare(path), string.Empty, state)
            : document.AppendFromFile(path, state);
        if (error != Error.Ok || document.GenerateScene(state) is not Node3D scene)
            throw new InvalidDataException($"Cannot load stage model {Path.GetFileName(path)}.");

        return scene;
    }

    private static byte[] _Prepare(string path)
    {
        const string SUFFIX = ".godot-v1", TEMP = ".tmp";
        var bytes = File.ReadAllBytes(path);
        var cache = path + SUFFIX;
        var hash = SHA256.HashData(bytes);
        if (File.Exists(cache))
        {
            var saved = File.ReadAllBytes(cache);
            if (saved.Length > hash.Length && saved.AsSpan(HASH_OFFSET, hash.Length).SequenceEqual(hash))
                return saved[hash.Length..];
        }

        var result = _Adapt(bytes);
        using (var stream = File.Create(cache + TEMP))
        {
            stream.Write(hash);
            stream.Write(result);
        }

        File.Move(cache + TEMP, cache, true);
        return result;
    }

    private static byte[] _Adapt(byte[] bytes)
    {
        const int SIZE = 8, JSON_START = HEADER + CHUNK;
        const byte SPACE = 32;
        var length = BitConverter.ToInt32(bytes, HEADER);
        using var json = JsonDocument.Parse(bytes.AsMemory(JSON_START, length));
        var body = bytes.AsMemory(JSON_START + length + CHUNK);
        using var output = new MemoryStream();
        output.Write(bytes, FILE_START, JSON_START);
        using (var writer = new Utf8JsonWriter(output))
        {
            writer.WriteStartObject();
            Array.ForEach(json.RootElement.EnumerateObject().ToArray(), p => _Property(p, writer, json.RootElement, body));
            writer.WriteEndObject();
        }

        var pad = (ALIGN - (int)output.Length % ALIGN) % ALIGN;
        output.Write(Enumerable.Repeat(SPACE, pad).ToArray());
        var size = (int)output.Length - JSON_START;
        output.Write(bytes.AsSpan(JSON_START + length));
        output.Position = SIZE;
        output.Write(BitConverter.GetBytes((int)output.Length));
        output.Write(BitConverter.GetBytes(size));
        return output.ToArray();
    }

    private static void _Texture(JsonElement image, Utf8JsonWriter writer, JsonElement root, ReadOnlyMemory<byte> body)
    {
        const string VIEW = "bufferView", VIEWS = "bufferViews", START = "byteOffset", LENGTH = "byteLength";
        const string URI = "uri", DATA = "data:image/png;base64,";
        var view = root.GetProperty(VIEWS)[image.GetProperty(VIEW).GetInt32()];
        var offset = view.TryGetProperty(START, out var start) ? start.GetInt32() : DEFAULT_BYTE_OFFSET;
        var dds = body.Slice(offset, view.GetProperty(LENGTH).GetInt32());
        const int HEIGHT = 12, WIDTH = 16, CODE = 84, DXT1 = 0x31545844, DXT5 = 0x35545844;
        const int DATA_START = 128, MIN = 4, PAIR = 2, MAX = 4096;
        var width = BitConverter.ToInt32(dds.Span[WIDTH..]);
        var height = BitConverter.ToInt32(dds.Span[HEIGHT..]);
        var code = BitConverter.ToInt32(dds.Span[CODE..]);
        if (width is < MIN or > MAX || height is < MIN or > MAX || code is not (DXT1 or DXT5))
            throw new InvalidDataException("Unsupported stage texture.");

        var size = code == DXT1 ? width * height / PAIR : width * height;
        var format = code == DXT1 ? Image.Format.Dxt1 : Image.Format.Dxt5;
        using var texture = Image.CreateFromData(width, height, false, format, dds.Span.Slice(DATA_START, size));
        if (texture.Decompress() != Error.Ok)
            throw new InvalidDataException("Cannot decode stage texture.");

        writer.WriteStartObject();
        writer.WriteString(URI, DATA + Convert.ToBase64String(texture.SavePngToBuffer()));
        writer.WriteEndObject();
    }

    private static void _Property(JsonProperty property, Utf8JsonWriter writer, JsonElement root, ReadOnlyMemory<byte> body)
    {
        if (property.Name is USED or REQUIRED)
            return;

        if (property.Name is not (IMAGES or TEXTURES or ANIMATIONS))
        {
            property.WriteTo(writer);
            return;
        }

        writer.WriteStartArray(property.Name);
        var elements = property.Value.EnumerateArray().ToArray();
        switch (property.Name)
        {
            case IMAGES:
                var png = elements.Where(e => e.GetProperty(TYPE).GetString() == PNG).ToArray();
                if (png.Length == 0)
                    Array.ForEach(elements, e => _Texture(e, writer, root, body));
                else
                    Array.ForEach(png, e => e.WriteTo(writer));

                break;
            case ANIMATIONS:
                Array.ForEach(elements.Where(e => CLIPS.Contains(e.GetProperty(NAME).GetString())).ToArray(), e => e.WriteTo(writer));
                break;
            case TEXTURES:
                Array.ForEach(Enumerable.Range(0, elements.Length).ToArray(), index =>
                {
                    writer.WriteStartObject();
                    writer.WriteNumber(SOURCE, index);
                    writer.WriteEndObject();
                });
                break;
        }

        writer.WriteEndArray();
    }
}
