using System.Numerics;
using System.Text.Json;

namespace Boom.Core;

public static class StageReader
{
    private readonly record struct Actor(string Name, Vector2 Point, float Z)
    {
        public Item? Kind => _Kind(Name);
        private static Item? _Kind(string name) => ACTORS.Where(pair => name.StartsWith(pair.Prefix, StringComparison.OrdinalIgnoreCase))
            .Select(pair => (Item?)pair.Kind).FirstOrDefault();
    }

    private sealed class Step(Vector2 point, float cost, Step? previous)
    {
        public Vector2 Point => point;
        public float Cost => cost;
        public Step? Previous => previous;
    }

    public const string EXTENSION = ".glb";
    private const string BEACH = "ShatteredCrystal.json", FOREST = "Actors.dat", COLLISION = "Collision.dat";
    private const string TELEPORT = "INST_Teleporter", CRATER = "INST_CraterKodiak", NAME = "name";
    private const string NODES = "nodes", MATRIX = "matrix", SPAWN = "spawn";
    private const int GLB_HEADER_BYTES = 12, TRANSLATION_X = 12, TRANSLATION_Y = 13, TRANSLATION_Z = 14;
    private const float DEPTH = 2, REACH = 6, WALKABLE = .15f, SPACING = .5f;
    private static readonly byte[] PLAYER = "Spawn_Player_Default"u8.ToArray();
    private static readonly (string Prefix, Item Kind)[] ACTORS =
    [
        ("INST_GoldRing", Item.Ring), ("INST_CheckPoint", Item.Post), ("INST_KDKSpikeHazard", Item.Spikes),
        ("INST_SpringFloor", Item.Spring), ("INST_FloorSpring", Item.Spring), ("INST_Crab", Item.Enemy),
        ("INST_Charger", Item.Enemy), ("INST_IceBlock", Item.Ice), ("INST_MistBlock", Item.Mist),
        ("INST_CrystalShardBox", Item.Crystal), ("INST_KDKBreakable", Item.Crate)
    ];

    public static Course Read(string folder, Title game)
    {
        var scene = Path.Combine(folder, game + EXTENSION);
        if (!File.Exists(scene))
            return Course.Practice();

        if (game == Title.RiseOfLyric)
            return Tomb.Read(folder, scene);

        var actors = _Actors(scene);
        if (game == Title.FireAndIce)
            return _Build(actors, _Spawn(Path.Combine(folder, FOREST)), CRATER, _Forest(Path.Combine(folder, COLLISION)));

        using var level = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, BEACH)));
        var root = level.RootElement;
        var edges = _Coast(root);
        return _Build(actors, _Point(root.GetProperty(SPAWN)), TELEPORT, edges, _Surfaces(root, actors, edges), _Pickups(root));
    }

    private static Actor[] _Actors(string file)
    {
        const int MAX = 16777216;
        using var stream = new BinaryReader(File.OpenRead(file));
        stream.BaseStream.Position = GLB_HEADER_BYTES;
        var length = stream.ReadInt32();
        stream.ReadInt32();
        if (length is <= 0 or > MAX)
            throw new InvalidDataException("Invalid scene header.");

        using var document = JsonDocument.Parse(stream.ReadBytes(length));
        return document.RootElement.GetProperty(NODES).EnumerateArray().Select(node =>
        {
            var matrix = node.GetProperty(MATRIX);
            return new Actor(node.GetProperty(NAME).GetString() ?? string.Empty,
                new(matrix[TRANSLATION_X].GetSingle(), matrix[TRANSLATION_Y].GetSingle()), matrix[TRANSLATION_Z].GetSingle());
        }).Where(actor => Math.Abs(actor.Z) < DEPTH).ToArray();
    }

    private static Vector2 _Point(JsonElement p)
    {
        const string X = "x", Y = "y";
        return new(p.GetProperty(X).GetSingle(), p.GetProperty(Y).GetSingle());
    }

    private static CoastEdge[] _Coast(JsonElement root)
    {
        const string LAYERS = "collisionLayers", EDGES = "edges", START = "start", END = "end", NORMAL = "normal";
        return root.GetProperty(LAYERS)[0].GetProperty(EDGES).EnumerateArray().Select(edge =>
            new CoastEdge(_Point(edge.GetProperty(START)), _Point(edge.GetProperty(END)), _Point(edge.GetProperty(NORMAL)).Y)).ToArray();
    }

    private static Coast _Surfaces(JsonElement root, Actor[] actors, CoastEdge[] edges)
    {
        const string BODY = "body", RADIUS = "radius", SNAP = "groundSnap", WALK = "walkableNormal", HEIGHT = "height";
        const string TUNING = "tuning", TERMINAL = "terminalSpeed", PLATFORM = "INST_CrumblingPlatform";
        const float WIDTH = 5, UPWARD_NORMAL = 1;
        var body = root.GetProperty(BODY);
        var platforms = actors.Where(a => a.Name.StartsWith(PLATFORM, StringComparison.Ordinal))
            .Select(a => new CoastEdge(a.Point, a.Point + Vector2.UnitX * WIDTH, UPWARD_NORMAL));
        return new([.. edges, .. platforms], body.GetProperty(RADIUS).GetSingle(), body.GetProperty(HEIGHT).GetSingle(),
            body.GetProperty(SNAP).GetSingle(),
            body.GetProperty(WALK).GetSingle(), root.GetProperty(TUNING).GetProperty(TERMINAL).GetSingle());
    }

    private static Dictionary<string, PickupArea> _Pickups(JsonElement root)
    {
        const string NAMES = "pickupNodes", PICKUPS = "pickups", MIN = "min", MAX = "max";
        var names = root.GetProperty(NAMES);
        var boxes = root.GetProperty(PICKUPS);
        if (names.GetArrayLength() != boxes.GetArrayLength())
            throw new InvalidDataException("Mismatched Beach01 pickup names and bounds.");

        return names.EnumerateArray().Zip(boxes.EnumerateArray()).ToDictionary(pair => pair.First.GetString()!,
            pair => new PickupArea(_Point(pair.Second.GetProperty(MIN)), _Point(pair.Second.GetProperty(MAX))));
    }

    private static Vector2 _Spawn(string path)
    {
        const int OFFSET = 36, FIELD = sizeof(float);
        var data = File.ReadAllBytes(path);
        var index = data.AsSpan().LastIndexOf(PLAYER) - OFFSET;
        if (index < 0)
            throw new InvalidDataException("Missing player spawn.");

        return new(BitConverter.ToSingle(data, index), BitConverter.ToSingle(data, index + FIELD));
    }

    private static CoastEdge[] _Forest(string path)
    {
        const int VERSION = 2, KIND = 7, MAX = 10000, BOUNDS = 24, SKIP = 20, EXTRA = 28;
        using var stream = new BinaryReader(File.OpenRead(path));
        if (stream.ReadInt32() != VERSION || stream.ReadInt32() <= 0 || stream.ReadInt32() != KIND)
            throw new InvalidDataException("Unknown collision format.");

        var count = stream.ReadInt32();
        if (count is <= 0 or > MAX)
            throw new InvalidDataException("Invalid collision count.");

        stream.BaseStream.Position += BOUNDS;
        return Enumerable.Range(0, count).Select(_ =>
        {
            var start = new Vector2(stream.ReadSingle(), stream.ReadSingle());
            stream.ReadSingle();
            var end = new Vector2(stream.ReadSingle(), stream.ReadSingle());
            stream.BaseStream.Position += SKIP;
            var normal = stream.ReadSingle();
            stream.BaseStream.Position += EXTRA;
            return new CoastEdge(start, end, normal);
        }).ToArray();
    }

    private static Course _Build(Actor[] actors, Vector2 start, string goal, CoastEdge[] edges, Coast? coast = null,
        Dictionary<string, PickupArea>? pickups = null)
    {
        const float MAX = 5000;
        var end = actors.Single(a => a.Name.StartsWith(goal, StringComparison.Ordinal)).Point;
        var distance = end.X - start.X;
        if (!float.IsFinite(distance) || distance is <= 0 or > MAX)
            throw new InvalidDataException("Invalid route length.");

        var posts = actors.Where(a => a.Kind == Item.Post).Select(a => a.Point).Append(end).ToArray();
        var count = (int)Math.Ceiling(distance / SPACING);
        var path = _Trace(start, end, edges, posts, count);
        _Bridge(path);
        var track = new Course(path, []);
        var items = _Markers(actors, track, start.X, end.X, pickups);
        return new Course(path, items, coast: coast);
    }

    private static Marker[] _Markers(Actor[] actors, Course guide, float start, float end,
        Dictionary<string, PickupArea>? pickups)
    {
        const float CRYSTAL_HEIGHT = 1;
        var all = actors.Where(a => a.Kind != null && a.Point.X <= end && (a.Point.X >= start || a.Kind == Item.Ring))
            .Select(a => new Marker(a.Kind!.Value, a.Point.X - start,
                a.Kind == Item.Crystal ? CRYSTAL_HEIGHT : a.Point.Y - guide.Position(a.Point.X - start).Y, a.Name,
                Pickup: a.Kind == Item.Ring ? pickups?[a.Name] : null)).ToArray();
        var legacy = all.Where(m => m.X >= 0 && (m.Kind == Item.Post || Math.Abs(m.Height) <= REACH)).ToArray();
        var extra = all.Where(m => m.Pickup != null && (m.X < 0 || Math.Abs(m.Height) > REACH));
        return [.. legacy, .. extra];
    }

    private static void _Bridge(Vector3[] path)
    {
        const int RADIUS = 10;
        const float RISE = 2;
        var source = path.ToArray();
        const int FIRST_POINT = 0;
        var steep = Enumerable.Range(1, path.Length - 1)
            .Where(i => Math.Abs(source[i].Y - source[i - 1].Y) > RISE).ToArray();
        Array.ForEach(Enumerable.Range(1, path.Length - 1).ToArray(), i =>
        {
            if (!steep.Any(index => Math.Abs(i - index) <= RADIUS))
                return;

            path[i].Y = Enumerable.Range(i - RADIUS, RADIUS + RADIUS + 1)
                .Average(j => source[Math.Clamp(j, FIRST_POINT, path.Length - 1)].Y);
        });
    }

    private static Vector3[] _Trace(Vector2 start, Vector2 end, CoastEdge[] edges, Vector2[] posts, int count)
    {
        const float WEIGHT = 4, SQUARED = 2;
        const float INITIAL_COST = 0, PATH_DEPTH = 0;
        Step[] previous = [new(start, INITIAL_COST, null)];
        Array.ForEach(Enumerable.Range(1, count).ToArray(), index =>
        {
            var x = Math.Min(end.X, start.X + index * SPACING);
            var options = edges.Where(e => e.Up > WALKABLE && e.Covers(x)).Select(e => e.Height(x)).Distinct();
            var anchor = posts.Where(p => Math.Abs(p.X - x) <= SPACING).ToArray();
            previous = options.DefaultIfEmpty(previous.MinBy(step => step.Cost)!.Point.Y).Select(y =>
            {
                float Cost(Step step) => step.Cost + MathF.Pow(step.Point.Y - y, SQUARED);
                var parent = previous.MinBy(Cost)!;
                var penalty = anchor.Sum(post => WEIGHT * Math.Abs(post.Y - y));
                return new Step(new(x, y), Cost(parent) + penalty, parent);
            }).ToArray();
        });
        var tail = previous.MinBy(step => step.Cost)!;
        var path = new Vector3[count + 1];
        Array.ForEach(Enumerable.Range(0, path.Length).Reverse().ToArray(), index =>
        {
            path[index] = new(tail.Point, PATH_DEPTH);
            tail = tail.Previous!;
        });
        return path;
    }
}
