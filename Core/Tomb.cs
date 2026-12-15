using System.Numerics;
using System.Text.Json;

namespace Boom.Core;

internal sealed class Tomb
{
    private readonly record struct Knot(Vector3 Center, Vector3 In, Vector3 Out);
    private const string OPENING = "Opening.json", LEVEL = "RiseOfLyric.json", POSITION = "position";
    private const string FIRST_ROAD = "firstRoad", SECOND_ROAD = "secondRoad", POINTS = "points", IN = "incoming", OUT = "outgoing";
    private const string FILMS = "films", TRIGGER = "trigger", RESUME = "resume", ARRIVAL = "arrival";
    private const string EXITS = "exits", AREAS = "areas", POSTS = "arrivals", ID = "savepoint", SPAWN = "spawn";
    private const string ITEMS = "items", RINGS = "rings", PADS = "boostPads", NAME = "name", MATRIX = "matrix";
    private const string BATTLE = "battle", WAVE = "opening", ENEMIES = "enemies", NODES = "nodes";
    private const int LANE_COUNT = 3, CENTER_LANE_INDEX = 1, ARENA = 20, FINAL = 98;
    private const float INTERVAL = 2, CLOSE = .05f, RADIUS = 4, SIDE = 3;
    private static readonly string[] ESCAPE = ["S12_SPAccRing_58", "S12_AccRing_59", "S12_SPAccRing_59", "S12_SPAccRing_60"];
    private readonly List<Vector3> _points = [];
    private readonly List<float> _distance = [];
    private readonly List<Marker> _objects = [];
    private float Length => _distance[^1];

    public static Course Read(string folder, string scene)
    {
        using var opening = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, OPENING)));
        using var level = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(folder, LEVEL)));
        var route = new Tomb();
        route._Chase(opening.RootElement);
        route._Escape(level.RootElement, _Anchors(scene));
        route._Pickups(level.RootElement.GetProperty(RINGS).GetProperty(ITEMS), Item.Ring);
        route._Pickups(opening.RootElement.GetProperty(PADS), Item.Boost);
        route._Encounter(opening.RootElement.GetProperty(BATTLE).GetProperty(WAVE).GetProperty(ENEMIES));
        route._BridgeChallenges();
        return new(route._points.ToArray(), route._objects.ToArray(), true);
    }

    private static Vector3 _World(JsonElement point)
    {
        const int SOURCE_X = 0, SOURCE_Y = 1, SOURCE_Z = 2;
        return new(point[SOURCE_X].GetSingle(), point[SOURCE_Z].GetSingle(), -point[SOURCE_Y].GetSingle());
    }

    private static Vector3 _At(JsonElement p) => _World(p.GetProperty(POSITION));

    private static Dictionary<string, Vector3> _Anchors(string scene)
    {
        const int HEADER = 12, Y = 13, Z = 14, MAX = 16777216;
        using var stream = new BinaryReader(File.OpenRead(scene));
        stream.BaseStream.Position = HEADER;
        var length = stream.ReadInt32();
        stream.ReadInt32();
        if (length is <= 0 or > MAX)
            throw new InvalidDataException("Invalid tomb scene header.");

        using var document = JsonDocument.Parse(stream.ReadBytes(length));
        return document.RootElement.GetProperty(NODES).EnumerateArray()
            .Where(e => e.TryGetProperty(NAME, out var name) && ESCAPE.Contains(name.GetString()))
            .ToDictionary(e => e.GetProperty(NAME).GetString()!, e =>
            {
                var p = e.GetProperty(MATRIX);
                return new Vector3(p[HEADER].GetSingle(), p[Z].GetSingle(), -p[Y].GetSingle());
            });
    }

    private void _Chase(JsonElement source)
    {
        _Road(source.GetProperty(FIRST_ROAD));
        const int CHASE_FILM = 0, ENCOUNTER_FILM = 1;
        var chase = source.GetProperty(FILMS)[CHASE_FILM];
        _Film(chase, Item.Chase, _World(chase.GetProperty(RESUME)));
        _Road(source.GetProperty(SECOND_ROAD));
        var encounter = source.GetProperty(FILMS)[ENCOUNTER_FILM];
        _Append(_At(encounter.GetProperty(ARRIVAL)));
        _Film(encounter, Item.Encounter, _points[^1]);
    }

    private void _Film(JsonElement scene, Item kind, Vector3 destination)
    {
        var trigger = _Nearest(_At(scene.GetProperty(TRIGGER)));
        var target = _Nearest(destination);
        if (target <= trigger)
            throw new InvalidDataException("Invalid film route.");

        _objects.Add(new(kind, _distance[trigger], Run.GROUND_HEIGHT, kind.ToString(), Run.CENTER_LANE, _distance[target]));
    }

    private void _Road(JsonElement road)
    {
        var knots = road.GetProperty(POINTS).EnumerateArray()
            .Select(p => new Knot(_At(p), _World(p.GetProperty(IN)), _World(p.GetProperty(OUT)))).ToArray();
        _Append(knots[0].Center);
        Array.ForEach(Enumerable.Range(1, knots.Length - 1).ToArray(), index =>
        {
            var a = knots[index - 1];
            var b = knots[index];
            const int MIN_SEGMENTS = 1, BEZIER_COEFFICIENT = 3;
            const float CURVE_END = 1;
            var count = Math.Max(MIN_SEGMENTS, (int)Math.Ceiling(Vector3.Distance(a.Center, b.Center) / INTERVAL));
            Array.ForEach(Enumerable.Range(1, count).ToArray(), step =>
            {
                var t = (float)step / count;
                var u = CURVE_END - t;
                _Append(a.Center * (u * u * u) + a.Out * (BEZIER_COEFFICIENT * t * u * u)
                    + b.In * (BEZIER_COEFFICIENT * u * t * t) + b.Center * (t * t * t));
            });
        });
    }

    private void _Escape(JsonElement source, Dictionary<string, Vector3> anchors)
    {
        var posts = source.GetProperty(POSTS).EnumerateArray().OrderBy(p => p.GetProperty(ID).GetInt32()).ToArray();
        Array.ForEach(posts, post =>
        {
            var id = post.GetProperty(ID).GetInt32();
            var point = _World(post.GetProperty(SPAWN));
            if (id == FINAL)
                Array.ForEach(ESCAPE, name => _Connect(anchors[name]));

            if (id >= ARENA)
                _Connect(point);

            var distance = id < ARENA ? _distance[_Nearest(point)] : Length;
            _objects.Add(new(Item.Post, distance, Run.GROUND_HEIGHT, post.GetProperty(NAME).GetString()!));
        });
        _Connect(_At(source.GetProperty(EXITS)[0].GetProperty(AREAS)[0]));
    }

    private void _Connect(Vector3 destination)
    {
        var start = _points[^1];
        var count = (int)Math.Ceiling(Vector3.Distance(start, destination) / INTERVAL);
        Array.ForEach(Enumerable.Range(1, count).ToArray(), i =>
            _Append(Vector3.Lerp(start, destination, (float)i / count)));
    }

    private void _Append(Vector3 p)
    {
        var first = _points.Count == 0;
        var length = first ? Run.START_DISTANCE : Vector3.Distance(_points[^1], p);
        if (!first && length < CLOSE)
            return;

        _distance.Add(first ? Run.START_DISTANCE : Length + length);
        _points.Add(p);
    }

    private int _Nearest(Vector3 p) => Enumerable.Range(0, _points.Count)
        .MinBy(i => Vector3.DistanceSquared(_points[i], p));

    private void _Pickups(JsonElement items, Item kind)
    {
        Array.ForEach(items.EnumerateArray().ToArray(), item =>
        {
            var p = _At(item);
            var i = _Nearest(p);
            var delta = p - _points[i];
            if (delta.Length() > RADIUS)
                return;

            const int FIRST_POINT = 0;
            const float MIN_PICKUP_HEIGHT = 1;
            var forward = _points[Math.Min(_points.Count - 1, i + 1)] - _points[Math.Max(FIRST_POINT, i - 1)];
            var side = Vector3.Cross(forward, Vector3.UnitY);
            var lane = side.Length() < CLOSE ? Run.CENTER_LANE : Vector3.Dot(Vector3.Normalize(side), delta);
            _objects.Add(new(kind, _distance[i], Math.Max(MIN_PICKUP_HEIGHT, delta.Y), item.GetProperty(NAME).GetString()!,
                Math.Clamp(lane, -SIDE, SIDE)));
        });
    }

    private void _BridgeChallenges()
    {
        const int SPACING = 70, GAP = 4, COUNT = 6, OFFSET = 38, LANE = 2, RING_HEIGHT = 1;
        const string REWARD = "bridge-ring-", GUARD = "bridge-guardian-";
        var start = _objects.Single(item => item.Kind == Item.Encounter).Resume;
        var groups = (int)((Length - start) / SPACING);
        Array.ForEach(Enumerable.Range(0, groups).ToArray(), group =>
        {
            var position = start + SPACING * group + OFFSET;
            var side = LANE * (group % LANE_COUNT - CENTER_LANE_INDEX);
            _objects.Add(new(Item.Enemy, position, Run.GROUND_HEIGHT, GUARD + group, -side));
            Array.ForEach(Enumerable.Range(0, COUNT).ToArray(), i =>
            {
                var name = REWARD + (group * COUNT + i);
                _objects.Add(new(Item.Ring, position + GAP * i, RING_HEIGHT, name, side));
            });
        });
    }

    private void _Encounter(JsonElement enemies)
    {
        const string PREFIX = "encounter";
        const int GAP = 7;
        var start = _objects.Single(item => item.Kind == Item.Encounter).Resume;
        Array.ForEach(enemies.EnumerateArray().ToArray(), enemy =>
        {
            var index = _objects.Count(item => item.Kind == Item.Enemy);
            var x = start + Vector3.Distance(_At(enemy), _points[_Nearest(_At(enemy))]) + (index + 1) * GAP;
            _objects.Add(new(Item.Enemy, x, Run.GROUND_HEIGHT, PREFIX + index, index % LANE_COUNT - CENTER_LANE_INDEX));
        });
    }
}
