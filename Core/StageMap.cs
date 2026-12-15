using System.Numerics;

namespace Boom.Core;

public readonly record struct MapLine(Vector2 A, Vector2 B);
public readonly record struct MapPin(int Index, Item Kind, Vector2 Position);

public sealed class StageMap
{
    private const int SEGMENT_OFFSET = 1, LOOK = 2;
    private readonly Course _course;
    private readonly ILookup<Item, int> _indices;
    public IReadOnlyList<MapLine> Lines { get; }
    public IReadOnlyList<MapPin> Pins { get; }
    public Vector2 Goal { get; }

    public StageMap(Course course)
    {
        _course = course;
        Lines = Array.AsReadOnly(_Lines().ToArray());
        Pins = Array.AsReadOnly(course.Objects.Select((item, i) => (item, i))
            .Where(pair => pair.item.Kind is Item.Ring or Item.Post or Item.Crystal or Item.Crate)
            .Select(pair => new MapPin(pair.i, pair.item.Kind, _Marker(pair.item))).ToArray());
        _indices = Pins.ToLookup(pin => pin.Kind, pin => pin.Index);
        Goal = _Project(course.Position(course.Length));
    }

    private IEnumerable<MapLine> _Lines()
    {
        if (_course.Surfaces is { } surfaces)
            return surfaces.Select(e => new MapLine(new(e.A.X, -e.A.Y), new(e.B.X, -e.B.Y)));

        var route = _course.Route.Select(_Project);
        return route.Zip(route.Skip(SEGMENT_OFFSET), (a, b) => new MapLine(a, b));
    }

    public (int Collected, int Total) Count(Item kind, Run run)
    {
        var indices = _indices[kind];
        return (kind == Item.Crystal ? run.Shards : indices.Count(run.Taken), indices.Count());
    }

    public Vector2 Player(Run run) => _course.AllowsLateralMovement
        ? _Lane(run.X, run.Lane)
        : _Project(_course.Feet(run));

    public Vector2 Direction(Run run)
    {
        var forward = _course.AllowsLateralMovement ? _Forward(run.X) : Vector2.UnitX;
        return run.FacingLeft ? -forward : forward;
    }

    private Vector2 _Marker(Marker marker) => _course.AllowsLateralMovement
        ? _Lane(marker.X, marker.Lane)
        : _Project(_course.Position(marker.X) + Vector3.UnitY * marker.Height);

    private Vector2 _Project(Vector3 p) => new(p.X, _course.AllowsLateralMovement ? p.Z : -p.Y);

    private Vector2 _Lane(float x, float lane)
    {
        var axis = _Forward(x);
        return _Project(_course.Position(x)) + new Vector2(-axis.Y, axis.X) * lane;
    }

    private Vector2 _Forward(float x)
    {
        var delta = _Project(_course.Position(x + LOOK) - _course.Position(x - LOOK));
        return delta.LengthSquared() > 0 ? Vector2.Normalize(delta) : -Vector2.UnitY;
    }
}
