using System.Numerics;
using System.Text;
using System.Text.Json;
using Boom.Core;

namespace Boom.Pipeline;

public static class TitleArchive
{
    private const int ZERO = 0, ONE = 1, TWO = 2, THREE = 3, WORD = sizeof(int);
    private const int HEADER = 120, NAME = 62, FLAGS = 50;
    private const string PROFILE = "PROF", FORM = "FORM", INSTANCE = "GINS", INFO = "GINH";
    private static readonly byte[] WORLD = "ASWW"u8.ToArray(), ANIMATION = "ANIM"u8.ToArray();

    public static void Export(string file, string archive, string output)
    {
        const string SELECT = "selectors", ACTION = "action", CAMERA = "title-camera";
        using var recipe = JsonDocument.Parse(File.ReadAllBytes(file));
        var names = recipe.RootElement.GetProperty(SELECT).Deserialize<string[]>();
        if (names is not { Length: > ZERO })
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
        if (world < ZERO)
            throw new InvalidDataException("Missing frontend world.");

        var headers = names.Select(name => _Object(archive.AsSpan(world), name)).SelectMany(bytes => bytes);
        return _Chunk(FORM, _Chunk(PROFILE, headers.ToArray()));
    }

    private static byte[] _Object(ReadOnlySpan<byte> world, string name)
    {
        const string END = "\0";
        var start = world.IndexOf(Encoding.ASCII.GetBytes(name + END)) - NAME;
        if (start < TWO * WORD || start > world.Length - HEADER ||
            !world.Slice(start - TWO * WORD, WORD).SequenceEqual(Encoding.ASCII.GetBytes(INFO)))
            throw new InvalidDataException($"Missing title object {name}.");

        var header = world.Slice(start, HEADER).ToArray();
        if (header[FLAGS] % TWO == ZERO)
            header[FLAGS]++;

        return _Chunk(INSTANCE, _Chunk(INFO, header));
    }

    private static byte[] _Chunk(string name, byte[] bytes) =>
        [.. Encoding.ASCII.GetBytes(name), .. BitConverter.GetBytes(bytes.Length + WORD), .. bytes];

    public static TitleShot Camera(byte[] archive, string name)
    {
        const string END = ".anim";
        const int LOOKAHEAD = 128, TRACKS = 9, FORMAT = 9, BASE = 272, CRYSTAL_KEY_BYTES = 14;
        const int POSITION = 16, ROTATION = 6, MAX_KEYS = 512, SC = 7, COUNT = 16, CRYSTAL_TRACK_BYTES = 16;
        var index = archive.AsSpan().IndexOf(Encoding.ASCII.GetBytes(name + END));
        if (index < ZERO || index > archive.Length - LOOKAHEAD)
            throw new InvalidDataException($"Missing animation {name}.");

        var offset = archive.AsSpan(index, LOOKAHEAD).IndexOf(ANIMATION);
        var data = index + offset + FORMAT;
        if (offset < ZERO || data > archive.Length - BASE || BitConverter.ToInt32(archive, data) != TRACKS)
            throw new InvalidDataException("Unsupported camera animation.");

        var channel = BitConverter.ToInt32(archive, data + WORD);
        if (channel is not (ZERO or SC))
            throw new InvalidDataException("Unsupported title camera channel.");

        var crystal = channel == SC;
        var counts = data + COUNT + (crystal ? CRYSTAL_TRACK_BYTES : ZERO);
        var positions = BitConverter.ToInt32(archive, counts);
        var rotations = BitConverter.ToInt32(archive, counts + TWO * WORD);
        var fov = data + BASE + (crystal ? CRYSTAL_KEY_BYTES : ZERO);
        var travel = fov + WORD;
        var turns = travel + positions * POSITION;
        if (positions is < TWO or > MAX_KEYS || rotations is < ONE or > MAX_KEYS || turns + rotations * ROTATION > archive.Length)
            throw new InvalidDataException("Invalid title camera keys.");

        var path = Enumerable.Range(ZERO, positions).Select(i => _Travel(archive, travel + i * POSITION)).ToArray();
        var keys = Enumerable.Range(ZERO, rotations).Select(i => _Turn(archive, turns + i * ROTATION)).ToArray();
        return _ValidatedShot(BitConverter.ToSingle(archive, fov), path, keys);
    }

    private static TitleShot _ValidatedShot(float degrees, Travel[] path, Turn[] keys)
    {
        const int LIMIT = 180;
        if (!(degrees is > ZERO and < LIMIT) || path[ZERO].Time != ZERO ||
            !path.All(p => float.IsFinite(p.Time) && float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z)) ||
            path.Zip(path.Skip(ONE)).Any(pair => pair.First.Time >= pair.Second.Time) ||
            keys.Zip(keys.Skip(ONE)).Any(pair => pair.First.Time >= pair.Second.Time))
            throw new InvalidDataException("Invalid title camera path.");

        return new(degrees, path, keys);
    }

    private static Travel _Travel(byte[] bytes, int p) => new(BitConverter.ToSingle(bytes, p),
        BitConverter.ToSingle(bytes, p + WORD), BitConverter.ToSingle(bytes, p + TWO * WORD),
        BitConverter.ToSingle(bytes, p + THREE * WORD));

    private static Turn _Turn(byte[] bytes, int p)
    {
        const float RATE = 30;
        var rotation = Decode(BitConverter.ToUInt32(bytes, p + TWO));
        return new(BitConverter.ToUInt16(bytes, p) / RATE, rotation.X, rotation.Y, rotation.Z, rotation.W);
    }

    public static Quaternion Decode(uint packed)
    {
        const int RANGE = 1024, ELEMENTS = 4;
        const float MID = (RANGE - ONE) / 2f;
        var missing = (int)(packed / (RANGE * RANGE * RANGE));
        var values = new float[ELEMENTS];
        Array.ForEach(Enumerable.Range(ZERO, ELEMENTS).Where(i => i != missing).ToArray(), i =>
        {
            values[i] = (packed % RANGE - MID) / (MID * MathF.Sqrt(TWO));
            packed /= RANGE;
        });
        values[missing] = MathF.Sqrt(Math.Max(ZERO, ONE - values.Sum(x => x * x)));
        return Quaternion.Normalize(new(values[ZERO], values[ONE], values[TWO], values[THREE]));
    }
}
