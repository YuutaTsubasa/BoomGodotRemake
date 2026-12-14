using System.Text.Json;
using Godot;

namespace Boom;

internal static class StageModel
{
    public const string IDLE = "idle", RUN = "run_8_notran", AIR = "jump_idle", DASH = "run_fast", CLEAR = "nav_celebrate";
    private const string ANIMATIONS = "animations", IMAGES = "images", NAME = "name", TYPE = "mimeType";
    private const string USED = "extensionsUsed", REQUIRED = "extensionsRequired", TEXTURES = "textures";
    private const string SOURCE = "source", PNG = "image/png";
    private const int ZERO = 0, ONE = 1, HEADER = 12, CHUNK = 8, ALIGN = 4;
    private static readonly string[] CLIPS = [IDLE, RUN, AIR, DASH, CLEAR];

    public static Node3D Load(string path, bool adapt = false)
    {
        using var document = new GltfDocument();
        using var state = new GltfState();
        var error = adapt
            ? document.AppendFromBuffer(_Adapt(File.ReadAllBytes(path)), string.Empty, state)
            : document.AppendFromFile(path, state);
        if (error != Error.Ok || document.GenerateScene(state) is not Node3D scene)
            throw new InvalidDataException($"Cannot load stage model {Path.GetFileName(path)}.");

        return scene;
    }

    private static byte[] _Adapt(byte[] bytes)
    {
        const int SIZE = 8, JSON_START = HEADER + CHUNK;
        const byte SPACE = 32;
        var length = BitConverter.ToInt32(bytes, HEADER);
        using var json = JsonDocument.Parse(bytes.AsMemory(JSON_START, length));
        using var output = new MemoryStream();
        output.Write(bytes, ZERO, JSON_START);
        using (var writer = new Utf8JsonWriter(output))
        {
            writer.WriteStartObject();
            Array.ForEach(json.RootElement.EnumerateObject().ToArray(), p => _Property(p, writer));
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

    private static void _Property(JsonProperty property, Utf8JsonWriter writer)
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
                Array.ForEach(elements.Where(e => e.GetProperty(TYPE).GetString() == PNG).ToArray(), e => e.WriteTo(writer));
                break;
            case ANIMATIONS:
                Array.ForEach(elements.Where(e => CLIPS.Contains(e.GetProperty(NAME).GetString())).ToArray(), e => e.WriteTo(writer));
                break;
            case TEXTURES:
                Array.ForEach(Enumerable.Range(ZERO, elements.Length).ToArray(), index =>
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
