using System.Numerics;

namespace Boom.Core;

public enum Item { Ring, Post, Spring, Enemy, Spikes, Ice, Mist, Crystal, Crate, Chase, Encounter, Boost }
public readonly record struct PickupArea(Vector2 Min, Vector2 Max)
{
    public bool Contains(Vector3 p) => p.X >= Min.X && p.X <= Max.X && p.Y >= Min.Y && p.Y <= Max.Y;
}

public readonly record struct Marker(Item Kind, float X, float Height, string Name, float Lane = 0, float Resume = 0, PickupArea? Pickup = null);
public readonly record struct Controls(float Axis, bool Jump, bool Dash = false, bool Toggle = false, float Side = 0);

public sealed class Course
{
    private const int INVINCIBILITY_TICKS = 90, SPATIAL_CELL_WIDTH = 8, NEIGHBOR_RADIUS = 1;
    private const int MIN_WAYPOINTS = 2, NEIGHBOR_COUNT = NEIGHBOR_RADIUS + 1 + NEIGHBOR_RADIUS;
    private const float AXIS_LIMIT = 1, BARRIER_LOOKAHEAD = 1, DAMAGE_KNOCKBACK_VELOCITY = 11.75f;
    public const int FPS = 60;
    private const float RUN_SPEED = 20, DASH_SPEED = 31, GRAVITY = 34.5f;
    private const float JUMP_VELOCITY = 17.62f, DOUBLE_JUMP_VELOCITY = 11.75f;
    internal const float SPRING_VELOCITY = 26;
    private const float CONTACT_HALF_WIDTH = 1.35f, VERTICAL_REACH = 2.1f, LANE_LIMIT = 3, LANE_SPEED = 9;
    private readonly Coast? _coast;
    private readonly Vector3[] _path;
    private readonly ILookup<int, int> _buckets;
    public IReadOnlyList<Marker> Objects { get; }
    public float Minimum => _coast == null ? Run.START_DISTANCE : Math.Min(Run.START_DISTANCE, _coast.Left - _path[0].X);
    public float Length => _distances[^1];
    private readonly float[] _distances;
    public bool AllowsLateralMovement { get; }
    internal IReadOnlyList<Vector3> Route => _path;
    internal IReadOnlyList<CoastEdge>? Surfaces => _coast?.Surfaces;

    public Course(Vector3[] points, Marker[] objects, bool allowsLateralMovement = false, Coast? coast = null)
    {
        if (points.Length < MIN_WAYPOINTS)
            throw new InvalidDataException("A route needs two or more waypoints.");

        _coast = coast;
        AllowsLateralMovement = allowsLateralMovement;
        _path = points;
        _distances = new float[points.Length];
        Array.ForEach(Enumerable.Range(1, points.Length - 1).ToArray(), i =>
        {
            var span = points[i] - points[i - 1];
            var length = allowsLateralMovement ? span.Length() : span.X;
            if (length <= 0)
                throw new InvalidDataException("Route points must advance.");

            _distances[i] = _distances[i - 1] + length;
        });
        Objects = Array.AsReadOnly(objects);
        _buckets = Enumerable.Range(0, objects.Length).SelectMany(index =>
            Enumerable.Range(_Cell(objects[index].X) - NEIGHBOR_RADIUS, NEIGHBOR_COUNT).Select(cell => (cell, index)))
            .ToLookup(pair => pair.cell, pair => pair.index);
    }

    public static Course Practice()
    {
        const int COUNT = 12, SPACE = 8, RING_HEIGHT = 1;
        const string PREFIX = "practice";
        var rings = Enumerable.Range(1, COUNT).Select(i => new Marker(Item.Ring, i * SPACE, RING_HEIGHT, PREFIX + i));
        return new([Vector3.Zero, Vector3.UnitX * ((COUNT + 1) * SPACE)], rings.ToArray());
    }

    private static int _Cell(float x) => (int)(x / SPATIAL_CELL_WIDTH);

    public Vector3 Position(float x)
    {
        var distance = Math.Clamp(x, Minimum, Length);
        if (distance < 0)
            return _path[0] + Vector3.UnitX * distance;

        var index = Array.BinarySearch(_distances, distance);
        if (index >= 0)
            return _path[index];

        var right = -index - 1;
        var left = right - 1;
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

        if (run.Checkpoint == run.X && run.X > 0)
            guide.Y += _buckets[_Cell(run.X)].Select(i => Objects[i])
                .FirstOrDefault(m => m.Kind == Item.Post && m.X == run.X).Height;

        return guide with { Y = _coast.Restore(guide) + run.Height };
    }

    public bool Blocked(Run run) => _buckets[_Cell(run.X)].Any(i =>
        _Barrier(Objects[i], run) && Math.Abs(Objects[i].X - run.X) <= CONTACT_HALF_WIDTH + BARRIER_LOOKAHEAD && !run.Taken(i));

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
        var jump = input.Jump && run.Jumps < Run.MAX_JUMPS && (_coast == null || run.Velocity <= DOUBLE_JUMP_VELOCITY);
        var launch = run.Jumps == 0 ? JUMP_VELOCITY : DOUBLE_JUMP_VELOCITY;
        var velocity = jump ? launch : run.Velocity - GRAVITY / FPS;
        var height = Math.Max(Run.GROUND_HEIGHT, run.Height + velocity / FPS);
        var jumps = jump ? run.Jumps + 1 : run.Jumps;
        const float BOOST_PAD_SPEED = 48;
        var baseSpeed = input.Dash ? DASH_SPEED : RUN_SPEED;
        var speed = run.Boost > 0 ? BOOST_PAD_SPEED : baseSpeed;
        var axis = Math.Clamp(input.Axis, -AXIS_LIMIT, AXIS_LIMIT);
        var lane = Math.Clamp(run.Lane + input.Side * LANE_SPEED / FPS, -LANE_LIMIT, LANE_LIMIT);
        var next = run with
        {
            Boost = Math.Max(Run.TIMER_EXPIRED, run.Boost - 1),
            X = Math.Clamp(run.X + axis * speed / FPS, Minimum, Length),
            Jumps = jumps, Guard = Math.Max(Run.TIMER_EXPIRED, run.Guard - 1),
            Ticks = run.Ticks + 1, Fire = input.Toggle != run.Fire,
            Lane = AllowsLateralMovement ? lane : Run.CENTER_LANE, FacingLeft = axis == 0 ? run.FacingLeft : axis < 0
        };
        if (_coast != null)
            return _coast.Move(run, next, Feet(run).Y, velocity, _path[0].X, GRAVITY, input.Dash);

        return next with
        {
            Velocity = height == 0 ? Run.STATIONARY : velocity, Height = height,
            Jumps = height == 0 ? Run.NO_JUMPS : jumps
        };
    }

    private Run _Touch(Run previous, Run run, Controls input, int index)
    {
        var marker = Objects[index];
        if (run.Taken(index))
            return run;

        if (marker.Pickup is { } area)
            return area.Contains(Feet(run)) ? run.Take(index) with { Rings = run.Rings + 1 } : run;

        return Math.Abs(marker.X - run.X) > CONTACT_HALF_WIDTH ? run : _Interact(previous, run, input, marker, index);
    }

    private Run _Interact(Run previous, Run run, Controls input, Marker marker, int index)
    {
        if (_coast != null && Math.Abs(Feet(run).Y - Position(marker.X).Y - marker.Height) > VERTICAL_REACH)
            return run;

        if (marker.Kind == Item.Post)
            return run with { Checkpoint = Math.Max(run.Checkpoint, marker.X) };

        if (marker.Kind is Item.Chase or Item.Encounter)
            return run.Take(index) with
            {
                Phase = marker.Kind == Item.Chase ? Page.Chase : Page.Encounter,
                X = marker.Resume, Checkpoint = marker.Resume, Height = Run.GROUND_HEIGHT, Velocity = Run.STATIONARY, Jumps = Run.NO_JUMPS, Lane = Run.CENTER_LANE
            };

        if (_Barrier(marker, run))
            return run with { X = previous.X };

        if (marker.Kind is Item.Ice or Item.Mist)
            return run.Take(index);

        if (_coast == null && Math.Abs(marker.Height - run.Height) > VERTICAL_REACH)
            return run;

        return _Contact(previous, run, input, marker, index);
    }

    private static Run _Contact(Run previous, Run run, Controls input, Marker marker, int index)
    {
        if (Math.Abs(marker.Lane - run.Lane) > CONTACT_HALF_WIDTH)
            return run;

        return marker.Kind switch
        {
            Item.Boost => run.Take(index) with { Boost = FPS },
            Item.Ring => run.Take(index) with { Rings = run.Rings + 1 },
            Item.Crystal when input.Dash || run.Height > 0 => run.Take(index) with { Shards = run.Shards + 1 },
            Item.Spring when run.Height == 0 => run with { Velocity = SPRING_VELOCITY, Jumps = Run.FIRST_JUMP },
            Item.Crate when input.Dash => run.Take(index),
            Item.Crate => run with { X = previous.X },
            Item.Enemy when input.Dash || run.Height > 0 => run.Take(index),
            Item.Spikes or Item.Enemy when run.Guard == 0 => _Hurt(run),
            _ => run
        };
    }

    private static Run _Hurt(Run run) => run.Rings > 0
        ? run with { Rings = Run.NO_RINGS, Guard = INVINCIBILITY_TICKS, Velocity = DAMAGE_KNOCKBACK_VELOCITY }
        : _Respawn(run);

    private static Run _Respawn(Run run) => run with
    {
        X = run.Checkpoint, FootY = null, Height = Run.GROUND_HEIGHT, Velocity = Run.STATIONARY, Guard = INVINCIBILITY_TICKS, Lane = Run.CENTER_LANE, Jumps = Run.NO_JUMPS
    };
}
