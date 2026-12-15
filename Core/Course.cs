using System.Numerics;

namespace Boom.Core;

public enum Item { Ring, Post, Spring, Enemy, Spikes, Ice, Mist, Crystal, Crate, Chase, Encounter, Boost }
public readonly record struct PickupArea(Vector2 Min, Vector2 Max)
{
    public bool Contains(Vector3 p) => p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y;
}

public readonly record struct Marker(Item Kind, float X, float Height, string Name, float Lane = Run.ZERO, float Resume = Run.ZERO, PickupArea? Pickup = null);
public readonly record struct Controls(float Axis, bool Jump, bool Dash = false, bool Toggle = false, float Side = Run.ZERO);

public sealed class Course
{
    private const int ZERO = 0, ONE = 1, TWO = 2, GUARD = 90, BUCKET = 8;
    public const int FPS = 60;
    private const float SPEED = 20, BOOST = 31, GRAVITY = 34.5f, JUMP = 17.62f, DOUBLE = 11.75f;
    private const float WIDTH = 1.35f, REACH = 2.1f, SPRING = 26, SIDE = 3, LANE_SPEED = 9;
    private readonly Coast? _coast;
    private readonly Vector3[] _path;
    private readonly ILookup<int, int> _buckets;
    public IReadOnlyList<Marker> Objects { get; }
    public float Minimum => _coast == null ? ZERO : Math.Min(ZERO, _coast.Left - _path[ZERO].X);
    public float Length => _distances[^ONE];
    private readonly float[] _distances;
    public bool FreeSide { get; }
    internal IReadOnlyList<Vector3> Route => _path;
    internal IReadOnlyList<CoastEdge>? Surfaces => _coast?.Surfaces;

    public Course(Vector3[] points, Marker[] objects, bool freeSide = false, Coast? coast = null)
    {
        if (points.Length < TWO)
            throw new InvalidDataException("A route needs two or more waypoints.");

        _coast = coast;
        FreeSide = freeSide;
        _path = points;
        _distances = new float[points.Length];
        Array.ForEach(Enumerable.Range(ONE, points.Length - ONE).ToArray(), i =>
        {
            var span = points[i] - points[i - ONE];
            var length = freeSide ? span.Length() : span.X;
            if (length <= ZERO)
                throw new InvalidDataException("Route points must advance.");

            _distances[i] = _distances[i - ONE] + length;
        });
        Objects = Array.AsReadOnly(objects);
        _buckets = Enumerable.Range(ZERO, objects.Length).SelectMany(index =>
            Enumerable.Range(_Cell(objects[index].X) - ONE, TWO + ONE).Select(cell => (cell, index)))
            .ToLookup(pair => pair.cell, pair => pair.index);
    }

    public static Course Practice()
    {
        const int COUNT = 12, SPACE = 8;
        const string PREFIX = "practice";
        var rings = Enumerable.Range(ONE, COUNT).Select(i => new Marker(Item.Ring, i * SPACE, ONE, PREFIX + i));
        return new([Vector3.Zero, Vector3.UnitX * ((COUNT + ONE) * SPACE)], rings.ToArray());
    }

    private static int _Cell(float x) => (int)(x / BUCKET);

    public Vector3 Position(float x)
    {
        var distance = Math.Clamp(x, Minimum, Length);
        if (distance < ZERO)
            return _path[ZERO] + Vector3.UnitX * distance;

        var index = Array.BinarySearch(_distances, distance);
        if (index >= ZERO)
            return _path[index];

        var right = -index - ONE;
        var left = right - ONE;
        var t = (distance - _distances[left]) / (_distances[right] - _distances[left]);
        return Vector3.Lerp(_path[left], _path[right], t);
    }

    public Vector3 Feet(Run run)
    {
        var guide = Position(run.X);
        if (_coast == null)
            return guide + Vector3.UnitY * run.Height;

        if (run.FootY is { } y)
            return guide with { Y = y };

        if (run.Checkpoint == run.X && run.X > ZERO)
            guide.Y += _buckets[_Cell(run.X)].Select(i => Objects[i])
                .FirstOrDefault(m => m.Kind == Item.Post && m.X == run.X).Height;

        return guide with { Y = _coast.Restore(guide) + run.Height };
    }

    public bool Blocked(Run run) => _buckets[_Cell(run.X)].Any(i =>
        _Barrier(Objects[i], run) && Math.Abs(Objects[i].X - run.X) <= WIDTH + ONE && !run.Taken(i));

    private static bool _Barrier(Marker marker, Run run) => marker.Kind switch
    {
        Item.Ice => !run.Fire,
        Item.Mist => run.Fire,
        _ => false
    };

    public Run Step(Run current, Controls input)
    {
        var run = _Move(current, input);
        if (_coast?.BelowStage(run) == true)
            return _Respawn(run);

        return _buckets[_Cell(run.X)].Aggregate(run, (state, i) => _Touch(current, state, input, i));
    }

    private Run _Move(Run run, Controls input)
    {
        var jump = input.Jump && run.Jumps < TWO && (_coast == null || run.Velocity <= DOUBLE);
        var launch = run.Jumps == ZERO ? JUMP : DOUBLE;
        var velocity = jump ? launch : run.Velocity - GRAVITY / FPS;
        var height = Math.Max(ZERO, run.Height + velocity / FPS);
        var jumps = jump ? run.Jumps + ONE : run.Jumps;
        const float LAUNCH = 48;
        var baseSpeed = input.Dash ? BOOST : SPEED;
        var speed = run.Boost > ZERO ? LAUNCH : baseSpeed;
        var axis = Math.Clamp(input.Axis, -ONE, ONE);
        var lane = Math.Clamp(run.Lane + input.Side * LANE_SPEED / FPS, -SIDE, SIDE);
        var next = run with
        {
            Boost = Math.Max(ZERO, run.Boost - ONE),
            X = Math.Clamp(run.X + axis * speed / FPS, Minimum, Length),
            Jumps = jumps, Guard = Math.Max(ZERO, run.Guard - ONE),
            Ticks = run.Ticks + ONE, Fire = input.Toggle != run.Fire,
            Lane = FreeSide ? lane : ZERO, FacingLeft = axis == ZERO ? run.FacingLeft : axis < ZERO
        };
        if (_coast != null)
            return _coast.Move(run, next, Feet(run).Y, velocity, _path[ZERO].X, GRAVITY, input.Dash);

        return next with
        {
            Velocity = height == ZERO ? ZERO : velocity, Height = height,
            Jumps = height == ZERO ? ZERO : jumps
        };
    }

    private Run _Touch(Run previous, Run run, Controls input, int index)
    {
        var marker = Objects[index];
        if (run.Taken(index))
            return run;

        if (marker.Pickup is { } area)
            return area.Contains(Feet(run)) ? run.Take(index) with { Rings = run.Rings + ONE } : run;

        return Math.Abs(marker.X - run.X) > WIDTH ? run : _Interact(previous, run, input, marker, index);
    }

    private Run _Interact(Run previous, Run run, Controls input, Marker marker, int index)
    {
        if (_coast != null && Math.Abs(Feet(run).Y - Position(marker.X).Y - marker.Height) > REACH)
            return run;

        if (marker.Kind == Item.Post)
            return run with { Checkpoint = Math.Max(run.Checkpoint, marker.X) };

        if (marker.Kind is Item.Chase or Item.Encounter)
            return run.Take(index) with
            {
                Phase = marker.Kind == Item.Chase ? Page.Chase : Page.Encounter,
                X = marker.Resume, Checkpoint = marker.Resume, Height = ZERO, Velocity = ZERO, Jumps = ZERO, Lane = ZERO
            };

        if (_Barrier(marker, run))
            return run with { X = previous.X };

        if (marker.Kind is Item.Ice or Item.Mist)
            return run.Take(index);

        if (_coast == null && Math.Abs(marker.Height - run.Height) > REACH)
            return run;

        return _Contact(previous, run, input, marker, index);
    }

    private static Run _Contact(Run previous, Run run, Controls input, Marker marker, int index)
    {
        if (Math.Abs(marker.Lane - run.Lane) > WIDTH)
            return run;

        return marker.Kind switch
        {
            Item.Boost => run.Take(index) with { Boost = FPS },
            Item.Ring => run.Take(index) with { Rings = run.Rings + ONE },
            Item.Crystal when input.Dash || run.Height > ZERO => run.Take(index) with { Shards = run.Shards + ONE },
            Item.Spring when run.Height == ZERO => run with { Velocity = SPRING, Jumps = ONE },
            Item.Crate when input.Dash => run.Take(index),
            Item.Crate => run with { X = previous.X },
            Item.Enemy when input.Dash || run.Height > ZERO => run.Take(index),
            Item.Spikes or Item.Enemy when run.Guard == ZERO => _Hurt(run),
            _ => run
        };
    }

    private static Run _Hurt(Run run) => run.Rings > ZERO
        ? run with { Rings = ZERO, Guard = GUARD, Velocity = DOUBLE }
        : _Respawn(run);

    private static Run _Respawn(Run run) => run with
    {
        X = run.Checkpoint, FootY = null, Height = ZERO, Velocity = ZERO, Guard = GUARD, Lane = ZERO, Jumps = ZERO
    };
}
