using System.Numerics;
using System.Text;
using System.Text.Json;
using Boom.Core;

namespace Boom.Pipeline;

public static class TitleArchive
{
    private const int WORD = sizeof(int), CHUNK_HEADER_BYTES = WORD + WORD;
    private const int HEADER = 120, NAME = 62, FLAGS = 50;
    private const string PROFILE = "PROF", FORM = "FORM", INSTANCE = "GINS", INFO = "GINH";
    private static readonly byte[] WORLD = "ASWW"u8.ToArray(), ANIMATION = "ANIM"u8.ToArray();

    public static void Export(string file, string archive, string output)
    {
        const string SELECT = "selectors", ACTION = "action", CAMERA = "title-camera";
        using var recipe = JsonDocument.Parse(File.ReadAllBytes(file));
        var names = recipe.RootElement.GetProperty(SELECT).Deserialize<string[]>();
        if (names is not { Length: > 0 })
            throw new InvalidDataException("Missing title selectors.");

        var data = File.ReadAllBytes(archive);
        if (recipe.RootElement.GetProperty(ACTION).GetString() == CAMERA)
        {
            var options = new JsonSerializerOptions { IgnoreReadOnlyProperties = true };
            File.WriteAllBytes(output, JsonSerializer.SerializeToUtf8Bytes(names.Select(n => Camera(data, n)), options));
            return;
        }

        File.WriteAllBytes(output, World(data, names));
    }

    public static byte[] World(byte[] archive, string[] names)
    {
        var world = archive.AsSpan().IndexOf(WORLD);
        if (world < 0)
            throw new InvalidDataException("Missing frontend world.");

        var headers = names.Select(name => _Object(archive.AsSpan(world), name)).SelectMany(bytes => bytes);
        return _Chunk(FORM, _Chunk(PROFILE, headers.ToArray()));
    }

    private static byte[] _Object(ReadOnlySpan<byte> world, string name)
    {
        const string END = "\0";
        var start = world.IndexOf(Encoding.ASCII.GetBytes(name + END)) - NAME;
        if (start < CHUNK_HEADER_BYTES || start > world.Length - HEADER ||
            !world.Slice(start - CHUNK_HEADER_BYTES, WORD).SequenceEqual(Encoding.ASCII.GetBytes(INFO)))
            throw new InvalidDataException($"Missing title object {name}.");

        var header = world.Slice(start, HEADER).ToArray();
        if (byte.IsEvenInteger(header[FLAGS]))
            header[FLAGS]++;

        return _Chunk(INSTANCE, _Chunk(INFO, header));
    }

    private static byte[] _Chunk(string name, byte[] bytes) =>
        [.. Encoding.ASCII.GetBytes(name), .. BitConverter.GetBytes(bytes.Length + WORD), .. bytes];

    public static TitleShot Camera(byte[] archive, string name)
    {
        const string END = ".anim";
        const int LOOKAHEAD = 128, TRACKS = 9, TRACKS_OFFSET = 9, FOV_OFFSET = 272, CRYSTAL_KEY_BYTES = 14;
        const int POSITION_KEY_BYTES = 16, ROTATION_KEY_BYTES = 6, MAX_KEYS = 512;
        const int SC_CHANNEL = 7, FIRE_AND_ICE_CHANNEL = 0, KEY_COUNTS_OFFSET = 16;
        const int CRYSTAL_TRACK_BYTES = 16, NO_EXTRA_BYTES = 0, ROTATION_COUNT_OFFSET = 8;
        const int MIN_POSITION_KEYS = 2, MIN_ROTATION_KEYS = 1;
        var index = archive.AsSpan().IndexOf(Encoding.ASCII.GetBytes(name + END));
        if (index < 0 || index > archive.Length - LOOKAHEAD)
            throw new InvalidDataException($"Missing animation {name}.");

        var offset = archive.AsSpan(index, LOOKAHEAD).IndexOf(ANIMATION);
        var data = index + offset + TRACKS_OFFSET;
        if (offset < 0 || data > archive.Length - FOV_OFFSET || BitConverter.ToInt32(archive, data) != TRACKS)
            throw new InvalidDataException("Unsupported camera animation.");

        var channel = BitConverter.ToInt32(archive, data + WORD);
        if (channel is not (FIRE_AND_ICE_CHANNEL or SC_CHANNEL))
            throw new InvalidDataException("Unsupported title camera channel.");

        var crystal = channel == SC_CHANNEL;
        var counts = data + KEY_COUNTS_OFFSET + (crystal ? CRYSTAL_TRACK_BYTES : NO_EXTRA_BYTES);
        var positions = BitConverter.ToInt32(archive, counts);
        var rotations = BitConverter.ToInt32(archive, counts + ROTATION_COUNT_OFFSET);
        var fov = data + FOV_OFFSET + (crystal ? CRYSTAL_KEY_BYTES : NO_EXTRA_BYTES);
        var travel = fov + WORD;
        var turns = travel + positions * POSITION_KEY_BYTES;
        if (positions is < MIN_POSITION_KEYS or > MAX_KEYS || rotations is < MIN_ROTATION_KEYS or > MAX_KEYS ||
            turns + rotations * ROTATION_KEY_BYTES > archive.Length)
            throw new InvalidDataException("Invalid title camera keys.");

        var path = Enumerable.Range(0, positions).Select(i => _Travel(archive, travel + i * POSITION_KEY_BYTES)).ToArray();
        var keys = Enumerable.Range(0, rotations).Select(i => _Turn(archive, turns + i * ROTATION_KEY_BYTES)).ToArray();
        return _ValidatedShot(BitConverter.ToSingle(archive, fov), path, keys);
    }

    private static TitleShot _ValidatedShot(float degrees, Travel[] path, Turn[] keys)
    {
        const int LIMIT = 180, NEXT_KEY_OFFSET = 1;
        if (!(degrees is > 0 and < LIMIT) || path[0].Time != 0 ||
            !path.All(p => float.IsFinite(p.Time) && float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)) ||
            path.Zip(path.Skip(NEXT_KEY_OFFSET)).Any(pair => pair.First.Time >= pair.Second.Time) ||
            keys.Zip(keys.Skip(NEXT_KEY_OFFSET)).Any(pair => pair.First.Time >= pair.Second.Time))
            throw new InvalidDataException("Invalid title camera path.");

        return new(degrees, path, keys);
    }

    private static Travel _Travel(byte[] bytes, int offset)
    {
        const int X_OFFSET = sizeof(float), Y_OFFSET = X_OFFSET + sizeof(float), Z_OFFSET = Y_OFFSET + sizeof(float);
        return new(BitConverter.ToSingle(bytes, offset), BitConverter.ToSingle(bytes, offset + X_OFFSET),
            BitConverter.ToSingle(bytes, offset + Y_OFFSET), BitConverter.ToSingle(bytes, offset + Z_OFFSET));
    }

    private static Turn _Turn(byte[] bytes, int p)
    {
        const float RATE = 30;
        const int FRAME_BYTES = sizeof(ushort);
        var rotation = Decode(BitConverter.ToUInt32(bytes, p + FRAME_BYTES));
        return new(BitConverter.ToUInt16(bytes, p) / RATE, rotation.X, rotation.Y, rotation.Z, rotation.W);
    }

    public static Quaternion Decode(uint packed)
    {
        const int RANGE = 1024, ELEMENTS = 4, X = 0, Y = 1, Z = 2, W = 3;
        const float UNIT_NORM_SQUARED = 1, MIN_SQUARED_COMPONENT = 0, DOMINANT_PAIR_SIZE = 2;
        const float MID = (RANGE - 1) / 2f;
        var missing = (int)(packed / (RANGE * RANGE * RANGE));
        var values = new float[ELEMENTS];
        Array.ForEach(Enumerable.Range(0, ELEMENTS).Where(i => i != missing).ToArray(), i =>
        {
            values[i] = (packed % RANGE - MID) / (MID * MathF.Sqrt(DOMINANT_PAIR_SIZE));
            packed /= RANGE;
        });
        values[missing] = MathF.Sqrt(Math.Max(MIN_SQUARED_COMPONENT, UNIT_NORM_SQUARED - values.Sum(x => x * x)));
        return Quaternion.Normalize(new(values[X], values[Y], values[Z], values[W]));
    }
}
