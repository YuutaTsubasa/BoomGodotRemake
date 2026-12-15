using Boom.Core;

namespace Boom.Pipeline;

public readonly record struct CrystalTrack(int Joint, Travel[] Positions, Turn[] Rotations);

public readonly record struct CrystalClip(string Name, float Duration, CrystalTrack[] Tracks)
{
    private const int POSITION_FORMAT = 7, ROTATION_FORMAT = 10;
    private const int POSITION_KEY_BYTES = 8, ROTATION_KEY_BYTES = 6;
    private const int FRAME_BYTES = sizeof(ushort);
    private const float FRAMES_PER_SECOND = 30, POSITION_BIAS = 32768, POSITION_SCALE = 4096;

    internal static CrystalClip[] Read(CrystalSection archive, string[] names, CrystalBone[] bones)
    {
        const string FILE = "ANIF", INFO = "ANIH", DATA = "ANID", FORM = "FORM", CLIP = "ANIM";
        const string ROOT = @"Actors\PCs\Sonic\Animation\Sonic_", EXTENSION = ".anim";
        const int PATH_OFFSET = 33, PATH_BYTES = 64;
        var files = archive.Children(FILE).ToLookup(s => s.Single(INFO).Name(PATH_OFFSET, PATH_BYTES));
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
        const int CHANNEL_COUNT_OFFSET = 1, CHANNEL_TABLE_OFFSET = 5, CHANNEL_ENTRY_BYTES = 8;
        const int DURATION_OFFSET = 4, CLIP_HEADER_BYTES = 12, CLIP_ALIGNMENT = 4;
        const int CHANNELS_PER_JOINT = 2, DESCRIPTOR_BYTES = 20, JOINT_ID_OFFSET = 8;
        const int FIRST_TRACK = 0;
        const float MIN_DURATION = 0, DURATION_TOLERANCE = .001f;
        var channels = data.Count(CHANNEL_COUNT_OFFSET);
        if (channels != joints.Count * CHANNELS_PER_JOINT)
            throw new InvalidDataException("Unsupported SC animation track count.");

        var header = CHANNEL_TABLE_OFFSET + channels * CHANNEL_ENTRY_BYTES;
        var duration = data.Number(header + DURATION_OFFSET);
        var descriptors = header + CLIP_HEADER_BYTES;
        var cursor = descriptors + channels * DESCRIPTOR_BYTES;
        var tracks = Enumerable.Range(FIRST_TRACK, joints.Count).Select(trackIndex =>
        {
            var positionDescriptor = descriptors + trackIndex * CHANNELS_PER_JOINT * DESCRIPTOR_BYTES;
            var rotationDescriptor = positionDescriptor + DESCRIPTOR_BYTES;
            var id = data.Id(positionDescriptor + JOINT_ID_OFFSET);
            if (!joints.TryGetValue(id, out var joint) || data.Id(rotationDescriptor + JOINT_ID_OFFSET) != id)
                throw new InvalidDataException("SC animation targets a different skeleton.");

            var positions = _Keys(data, positionDescriptor, POSITION_FORMAT, POSITION_KEY_BYTES, ref cursor, _Position);
            var rotations = _Keys(data, rotationDescriptor, ROTATION_FORMAT, ROTATION_KEY_BYTES, ref cursor, _Rotation);
            return new CrystalTrack(joint, positions, rotations);
        }).ToArray();
        var end = tracks.Max(t => Math.Max(t.Positions.Last().Time, t.Rotations.Last().Time));
        if (duration <= MIN_DURATION || Math.Abs(end - duration) > DURATION_TOLERANCE ||
            data.Data.Length - cursor >= CLIP_ALIGNMENT || tracks.DistinctBy(t => t.Joint).Count() != joints.Count)
            throw new InvalidDataException("Invalid SC clip layout.");

        return new(name, duration, tracks);
    }

    private static T[] _Keys<T>(CrystalSection data, int descriptor, int kind, int stride, ref int cursor, Func<CrystalSection, int, T> read)
    {
        const int KEY_COUNT_OFFSET = 16, MIN_KEY_COUNT = 1, FIRST_KEY = 0, START_FRAME = 0;
        var count = data.Count(descriptor + KEY_COUNT_OFFSET);
        if (data.Count(descriptor) != kind || count is < MIN_KEY_COUNT or > ushort.MaxValue)
            throw new InvalidDataException("Unsupported SC animation keys.");

        var stream = data.Slice(cursor, count * stride);
        cursor += stream.Data.Length;
        return Enumerable.Range(FIRST_KEY, count).Select(keyIndex =>
        {
            var offset = keyIndex * stride;
            if (keyIndex == FIRST_KEY ? stream.Short(offset) != START_FRAME : stream.Short(offset) <= stream.Short(offset - stride))
                throw new InvalidDataException("Unordered SC keyframes.");

            return read(stream, offset);
        }).ToArray();
    }

    private static Travel _Position(CrystalSection bytes, int offset)
    {
        const int X_OFFSET = FRAME_BYTES, Y_OFFSET = X_OFFSET + sizeof(ushort), Z_OFFSET = Y_OFFSET + sizeof(ushort);
        float Coordinate(int axisOffset) => (bytes.Short(offset + axisOffset) - POSITION_BIAS) / POSITION_SCALE;
        return new(bytes.Short(offset) / FRAMES_PER_SECOND, Coordinate(X_OFFSET), Coordinate(Y_OFFSET), Coordinate(Z_OFFSET));
    }

    private static Turn _Rotation(CrystalSection bytes, int offset)
    {
        var rotation = TitleArchive.Decode(bytes.Id(offset + FRAME_BYTES));
        return new(bytes.Short(offset) / FRAMES_PER_SECOND, rotation.X, rotation.Y, rotation.Z, rotation.W);
    }
}
