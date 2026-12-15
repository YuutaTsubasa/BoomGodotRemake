using Boom.Core;
using Godot;
using Point = System.Numerics.Vector2;

namespace Boom;

internal sealed partial class Minimap : Control
{
    private const int GRID_ORIGIN = 0, FRAME_INSET = 1, MARKER_STROKE = 2, POINTER_NOTCH = 2;
    private const float NO_ROTATION = 0, FILLED_CIRCLE_WIDTH = -1;
    private const int WIDTH = 244, HEIGHT = 118, RIGHT = 1254, TOP = 24;
    private const float HALF = .5f, SIDE_SCALE = 2.25f, ROAD_SCALE = 1.05f;
    private static readonly Color INK = new("07182c"), ROUTE = new("91efff"), GOLD = new("ffda54");
    private static readonly Color FRAME = new("d3f7ffb3"), GLASS = new("071c36ba");
    private static readonly Color GRID_LINE = new("b6ebff1a"), POINTER = new("2295ff");
    private Course? _course;
    private Run _run;
    private float _scale;
    private Vector2[] _lines = [];
    private MapPin[] _pins = [];
    private StageMap _map = null!;
    public (int Collected, int Total) Collection { get; private set; }

    public Minimap()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        Size = new(WIDTH, HEIGHT);
        Position = new(RIGHT - WIDTH, TOP);
        ClipContents = true;
        Visible = false;
    }

    public void Display(Course course, Session session)
    {
        Visible = session.Page == Page.Playing;
        if (!Visible)
            return;

        var changed = _course != course;
        if (changed)
        {
            _course = course;
            _map = new StageMap(course);
            _scale = course.AllowsLateralMovement ? ROAD_SCALE : SIDE_SCALE;
            _lines = _map.Lines.SelectMany(line => new[] { _World(line.A), _World(line.B) }).ToArray();
        }

        if (changed || session.Run.Collected != _run.Collected || session.Run.Shards != _run.Shards)
        {
            _pins = _map.Pins.Where(pin => !session.Run.Taken(pin.Index)).ToArray();
            var kind = session.Game == Title.ShatteredCrystal ? Item.Crystal : Item.Crate;
            Collection = _map.Count(kind, session.Run);
        }

        _run = session.Run;
        QueueRedraw();
    }

    private Vector2 _World(Point point) => new(point.X * _scale, point.Y * _scale);

    public override void _Draw()
    {
        const int BORDER = 2;
        var rect = new Rect2(Vector2.Zero, Size);
        DrawRect(rect, GLASS);
        var player = _World(_map.Player(_run));
        var focus = _Focus();
        var axis = _map.Direction(_run);
        var forward = new Vector2(axis.X, axis.Y);
        var rotation = _course!.AllowsLateralMovement ? (_run.FacingLeft ? -forward : forward).AngleTo(Vector2.Up) : NO_ROTATION;
        var offset = focus - player.Rotated(rotation);
        Vector2 Project(Point p) => focus + (_World(p) - player).Rotated(rotation);
        _Grid(_course.AllowsLateralMovement ? Vector2.Zero : offset);
        _Terrain(offset, rotation);
        Array.ForEach(_pins, pin => _Pin(pin.Kind, Project(pin.Position)));
        _Flag(Project(_map.Goal), GOLD);
        _Cursor(focus, forward.Rotated(rotation));
        DrawRect(rect.Grow(-FRAME_INSET), FRAME, false, BORDER);
    }

    private void _Grid(Vector2 offset)
    {
        const int GRID = 30;
        Array.ForEach(Enumerable.Range(0, WIDTH / GRID + 1).ToArray(), i =>
        {
            var x = i * GRID + Mathf.PosMod(offset.X, GRID);
            DrawLine(new(x, GRID_ORIGIN), new(x, HEIGHT), GRID_LINE);
        });
        Array.ForEach(Enumerable.Range(0, HEIGHT / GRID + 1).ToArray(), i =>
        {
            var y = i * GRID + Mathf.PosMod(offset.Y, GRID);
            DrawLine(new(GRID_ORIGIN, y), new(WIDTH, y), GRID_LINE);
        });
    }

    private Vector2 _Focus()
    {
        const int PAD = 21, JUMP = 9;
        const float AHEAD = .42f, GROUND = .62f;
        if (_course!.AllowsLateralMovement)
            return new(WIDTH * HALF, HEIGHT - PAD);

        var x = Math.Min(WIDTH * AHEAD, PAD + (_run.X - _course.Minimum) * _scale);
        var goal = WIDTH - PAD - (_course.Length - _run.X) * _scale;
        var y = HEIGHT * GROUND - Math.Min(JUMP, _run.Height) * _scale;
        return new(Math.Max(x, goal), y);
    }

    private void _Terrain(Vector2 offset, float rotation)
    {
        const int DROP = 4, STROKE = 3, ROAD = 7;
        var width = _course!.AllowsLateralMovement ? ROAD : STROKE;
        DrawSetTransform(offset, rotation);
        DrawMultiline(_lines, INK, width + DROP, true);
        DrawMultiline(_lines, ROUTE, width, true);
        DrawSetTransform(Vector2.Zero, NO_ROTATION);
    }

    private void _Pin(Item kind, Vector2 p)
    {
        const int MARGIN = 4, OUTLINE_WIDTH = 1, RADIUS = 3, TIP = 5;
        if (p.X < MARGIN || p.X > WIDTH - MARGIN || p.Y < MARGIN || p.Y > HEIGHT - MARGIN)
            return;

        if (kind == Item.Post)
        {
            _Flag(p, Colors.White);
            return;
        }

        if (kind is Item.Crystal or Item.Crate)
        {
            var color = kind == Item.Crystal ? Colors.Violet : Colors.Orange;
            var at = p + Vector2.Up * TIP;
            DrawColoredPolygon([at + Vector2.Up * TIP, at + Vector2.Right * TIP,
                at + Vector2.Down * TIP, at + Vector2.Left * TIP], color);
            return;
        }

        DrawCircle(p, RADIUS + OUTLINE_WIDTH, INK, true, FILLED_CIRCLE_WIDTH, true);
        DrawCircle(p, RADIUS, GOLD, true, FILLED_CIRCLE_WIDTH, true);
    }

    private void _Flag(Vector2 p, Color color)
    {
        const int STEM = 17, LENGTH = 11, DROP = 8;
        var top = p + Vector2.Up * STEM;
        DrawLine(p, top, color, MARKER_STROKE, true);
        DrawColoredPolygon([top, top + new Vector2(LENGTH, DROP * HALF), top + Vector2.Down * DROP], color);
    }

    private void _Cursor(Vector2 at, Vector2 forward)
    {
        const float TIP = 10, BACK = 6, WING = 7, GLOW = 13, SHADE = .8f;
        var side = forward.Orthogonal() * WING;
        var tip = at + forward * TIP;
        var tail = at - forward * BACK;
        DrawCircle(at, GLOW, new Color(INK, SHADE), true, FILLED_CIRCLE_WIDTH, true);
        DrawPolyline([tip, tail + side, at - forward * POINTER_NOTCH, tail - side, tip], Colors.White, MARKER_STROKE, true);
        DrawColoredPolygon([tip, tail + side, at - forward * POINTER_NOTCH, tail - side], POINTER);
    }
}
