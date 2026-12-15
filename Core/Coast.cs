using System.Numerics;

namespace Boom.Core;

public readonly record struct CoastEdge(Vector2 A, Vector2 B, float Up)
{
    public bool Covers(float x) => A.X <= x && B.X >= x && A.X < B.X;
    public float Height(float x) => A.Y + (B.Y - A.Y) * (x - A.X) / (B.X - A.X);
}

public sealed class Coast
{
    private const int SPATIAL_CELL_WIDTH = 8, NEIGHBOR_RADIUS = 1, CELL_SPAN = NEIGHBOR_RADIUS + 1 + NEIGHBOR_RADIUS;
    private const float KINETIC_ENERGY_FACTOR = 2;
    private const float EPSILON = .002f, CLEARANCE = 2.5f;
    private readonly float _radius, _body, _snap, _terminal, _bottom;
    private readonly ILookup<int, CoastEdge> _floors, _walls;
    internal float Left { get; }
    internal IReadOnlyList<CoastEdge> Surfaces { get; }

    public Coast(CoastEdge[] edges, float radius, float body, float snap, float walkable, float terminal)
    {
        _radius = radius;
        _body = body;
        _snap = snap;
        _terminal = terminal;
        _bottom = edges.Min(edge => Math.Min(edge.A.Y, edge.B.Y)) - body;
        var floors = edges.Where(e => e.Up > walkable && e.A.X < e.B.X).ToArray();
        var walls = edges.Where(e => Math.Abs(e.A.X - e.B.X) < EPSILON && e.A.Y != e.B.Y).ToArray();
        Left = floors.Min(e => e.A.X);
        _floors = _Index(floors);
        _walls = _Index(walls);
        bool MeetsFloor(Vector2 p) => _Heights(p.X).Any(y => Math.Abs(p.Y - y) <= EPSILON);
        var sides = walls.Where(edge => MeetsFloor(edge.A) || MeetsFloor(edge.B));
        Surfaces = Array.AsReadOnly(floors.Concat(sides).ToArray());
    }

    private static int _Cell(float x) => (int)MathF.Floor(x / SPATIAL_CELL_WIDTH);

    private static ILookup<int, CoastEdge> _Index(IEnumerable<CoastEdge> edges) =>
        edges.SelectMany(edge => Enumerable.Range(_Cell(edge.A.X) - NEIGHBOR_RADIUS, _Cell(edge.B.X) - _Cell(edge.A.X) + CELL_SPAN)
            .Select(cell => (cell, edge))).ToLookup(pair => pair.cell, pair => pair.edge);

    private IEnumerable<float> _Heights(float x) =>
        _floors[_Cell(x)].Where(edge => edge.Covers(x)).Select(edge => edge.Height(x));

    public bool BelowStage(Run run) => run.FootY < _bottom;

    public float Restore(Vector3 guide)
    {
        var heights = _Heights(guide.X).ToArray();
        var nearest = heights.DefaultIfEmpty(guide.Y).MinBy(y => Math.Abs(y - guide.Y));
        return heights.Where(y => y <= nearest + CLEARANCE + EPSILON).DefaultIfEmpty(nearest).Max();
    }

    public Run Move(Run previous, Run next, float feet, float velocity, float origin, float gravity, bool assist)
    {
        var x = previous.X + origin;
        var destination = next.X + origin;
        var direction = Math.Sign(destination - x);
        var wall = _Wall(x, destination, feet, direction);
        if (wall != null)
        {
            var barrier = wall.Value;
            destination = Math.Clamp(barrier.A.X - direction * _radius, Math.Min(x, destination), Math.Max(x, destination));
            next = next with { X = destination - origin };
            if (assist && previous.Height == 0)
            {
                var top = Math.Max(barrier.A.Y, barrier.B.Y);
                var ledge = _Heights(barrier.A.X).Where(h => h >= top - EPSILON).DefaultIfEmpty(top).Min();
                var rise = ledge - feet + _snap;
                velocity = Math.Max(velocity, MathF.Sqrt(KINETIC_ENERGY_FACTOR * gravity * rise));
                next = next with { Jumps = Run.FIRST_JUMP };
            }
        }

        return _Land(previous, next, x, destination, feet, Math.Max(-_terminal, velocity));
    }

    private CoastEdge? _Wall(float x, float destination, float feet, int direction)
    {
        if (direction == 0)
            return null;

        return _walls[_Cell(x)].Where(edge => Math.Sign(edge.B.Y - edge.A.Y) == direction &&
                Math.Min(edge.A.Y, edge.B.Y) <= feet + _body && Math.Max(edge.A.Y, edge.B.Y) > feet + EPSILON &&
                direction * (edge.A.X - x) >= -EPSILON && direction * (edge.A.X - destination) < _radius)
            .OrderBy(edge => Math.Abs(edge.A.X - x)).Select(edge => (CoastEdge?)edge).FirstOrDefault();
    }

    private bool _ApproachedFromAbove(CoastEdge edge, float start, float limit)
    {
        if (edge.Covers(start))
            return edge.Height(start) <= limit;

        var forward = start < edge.A.X;
        var joint = forward ? edge.A : edge.B;
        return joint.Y <= limit || _floors[_Cell(start)].Any(other =>
            other.Covers(start) && other.Height(start) <= limit &&
            Vector2.Distance(forward ? other.B : other.A, joint) <= EPSILON);
    }

    private Run _Land(Run previous, Run next, float start, float x, float feet, float velocity)
    {
        var y = feet + velocity / Course.FPS;
        var tolerance = previous.Height == 0 && velocity <= 0 ? _snap : EPSILON;
        var floor = _floors[_Cell(x)].Where(edge => edge.Covers(x) &&
                _ApproachedFromAbove(edge, start, feet + tolerance))
            .Select(edge => edge.Height(x)).DefaultIfEmpty(float.NegativeInfinity).Max();
        if (floor >= y - tolerance && (velocity <= 0 || floor > feet + EPSILON))
            return next with { FootY = floor, Height = Run.GROUND_HEIGHT, Velocity = Run.STATIONARY, Jumps = Run.NO_JUMPS };

        var height = float.IsFinite(floor) ? Math.Clamp(y - floor, EPSILON, Run.MAX_HEIGHT) : EPSILON;
        return next with { FootY = y, Height = height, Velocity = velocity, Jumps = Math.Max(Run.FIRST_JUMP, next.Jumps) };
    }
}
