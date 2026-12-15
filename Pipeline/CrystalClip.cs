using Boom.Core;

namespace Boom.Pipeline;

public readonly record struct CrystalTrack(int Joint, Travel[] Positions, Turn[] Rotations);

public readonly record struct CrystalClip(string Name, float Duration, CrystalTrack[] Tracks)
{
    private const int ZERO = 0, ONE = 1, TWO = 2, FOUR = 4, SIX = 6, EIGHT = 8;
    private const int POSITION = 7, ROTATION = 10, TABLE = 5, HEADER = 12, DESCRIPTOR = 20;
    private const float RATE = 30, CENTER = 32768, SCALE = 4096;

    internal static CrystalClip[] Read(CrystalSection archive, string[] names, CrystalBone[] bones)
    {
        const string FILE = "ANIF", INFO = "ANIH", DATA = "ANID", FORM = "FORM", CLIP = "ANIM";
        const string ROOT = @"Actors\PCs\Sonic\Animation\Sonic_", EXTENSION = ".anim";
        const int PATH = 33, LENGTH = 64;
        var files = archive.Children(FILE).ToLookup(s => s.Single(INFO).Name(PATH, LENGTH));
        var joints = bones.Select((b, i) => (b.Id, Index: i)).ToDictionary(item => item.Id, item => item.Index);
        return names.Select(name =>
        {
            var file = files[ROOT + name + EXTENSION].Single();
            var data = file.Single(DATA).Single(FORM).Single(CLIP);
            return _Clip(name, data, joints);
        }).ToArray();
    }

    private static CrystalClip _Clip(string name, CrystalSection data, Dictionary<uint, int> joints)
    {
        const float TOLERANCE = .001f;
        var channels = data.Count(ONE);
        if (channels != joints.Count * TWO)
            throw new InvalidDataException("Unsupported SC animation track count.");

        var header = TABLE + channels * EIGHT;
        var duration = data.Number(header + FOUR);
        var descriptors = header + HEADER;
        var cursor = descriptors + channels * DESCRIPTOR;
        var tracks = Enumerable.Range(ZERO, joints.Count).Select(i =>
        {
            var pair = descriptors + i * TWO * DESCRIPTOR;
            var id = data.Id(pair + EIGHT);
            if (!joints.TryGetValue(id, out var joint) || data.Id(pair + DESCRIPTOR + EIGHT) != id)
                throw new InvalidDataException("SC animation targets a different skeleton.");

            var positions = _Keys(data, pair, POSITION, EIGHT, ref cursor, _Position);
            var rotations = _Keys(data, pair + DESCRIPTOR, ROTATION, SIX, ref cursor, _Rotation);
            return new CrystalTrack(joint, positions, rotations);
        }).ToArray();
        var end = tracks.Max(t => Math.Max(t.Positions.Last().Time, t.Rotations.Last().Time));
        if (duration <= ZERO || Math.Abs(end - duration) > TOLERANCE || data.Data.Length - cursor >= FOUR || tracks.DistinctBy(t => t.Joint).Count() != joints.Count)
            throw new InvalidDataException("Invalid SC clip layout.");

        return new(name, duration, tracks);
    }

    private static T[] _Keys<T>(CrystalSection data, int descriptor, int kind, int stride, ref int cursor, Func<CrystalSection, int, T> read)
    {
        const int COUNT = 16;
        var count = data.Count(descriptor + COUNT);
        if (data.Count(descriptor) != kind || count is <= ZERO or > ushort.MaxValue)
            throw new InvalidDataException("Unsupported SC animation keys.");

        var stream = data.Slice(cursor, count * stride);
        cursor += stream.Data.Length;
        return Enumerable.Range(ZERO, count).Select(i =>
        {
            var p = i * stride;
            if (i == ZERO ? stream.Short(p) != ZERO : stream.Short(p) <= stream.Short(p - stride))
                throw new InvalidDataException("Unordered SC keyframes.");

            return read(stream, p);
        }).ToArray();
    }

    private static Travel _Position(CrystalSection bytes, int p) => new(bytes.Short(p) / RATE,
        (bytes.Short(p + TWO) - CENTER) / SCALE, (bytes.Short(p + FOUR) - CENTER) / SCALE, (bytes.Short(p + SIX) - CENTER) / SCALE);

    private static Turn _Rotation(CrystalSection bytes, int p)
    {
        var q = TitleArchive.Decode(bytes.Id(p + TWO));
        return new(bytes.Short(p) / RATE, q.X, q.Y, q.Z, q.W);
    }
}
