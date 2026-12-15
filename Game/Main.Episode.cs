using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const string CLEAR = "STAGE CLEAR", COMPLETE = "Cleared", MAP_NAME = "WORLD MAP";
    private static readonly string[] STAGES = ["Lyric's Tomb", "Seaside Beach", "Kodiak Frontier"];
    private static readonly string[] ENDINGS =
    [
        "The passage to the excavation site is open.",
        "The teleporter lights up. The trail continues inland.",
        "The ice gives way. The route beyond the crater is clear."
    ];
    private VideoStreamPlayer? _film;
    private double _sceneTime;
    private string StageName => STAGES[(int)State.Game];

    private string _Progress(Run run) => run.Cleared ? COMPLETE : StageName;

    private void _ChangeScene()
    {
        const string OPEN = "res://Generated/{0}.Intro.ogv", END = "res://Generated/{0}.Outro.ogv";
        const string CHASE = "res://Generated/{0}.Chase.ogv", FIGHT = "res://Generated/{0}.Encounter.ogv";
        const double SCENE_START = 0;
        _sceneTime = SCENE_START;
        if (_film != null)
        {
            _film.Finished -= _MovieEnded;
            _film.Stop();
            _film.QueueFree();
            _film = null;
        }

        if (State.Page is not (Page.Movie or Page.Outro or Page.Chase or Page.Encounter) || !Media)
            return;

        var film = State.Page switch
        {
            Page.Chase => CHASE,
            Page.Encounter => FIGHT,
            Page.Outro => END,
            _ => OPEN
        };
        var path = string.Format(film, State.Game);
        if (!Godot.FileAccess.FileExists(path))
            return;

        _film = new VideoStreamPlayer
        {
            Stream = new VideoStreamTheora { File = path },
            Expand = true,
            MouseFilter = MouseFilterEnum.Ignore
        };
        AddChild(_film);
        _film.Finished += _MovieEnded;
        _film.Play();
    }

    private void _MovieEnded() => _Try(_library.Accept);

    private void _AdvanceScene(double delta)
    {
        const double DURATION = 3.5;
        _sceneTime += delta;
        if (_film != null || State.Page != Page.Outro || _sceneTime < DURATION)
            return;

        _MovieEnded();
    }

    private void _Map()
    {
        const int ISLAND_RX = 269, ISLAND_RY = 181, ISLAND_X = 364, ISLAND_Y = 350, TITLE_Y = 88;
        const int PANEL_WIDTH = 546, PANEL_HEIGHT = 302, PANEL_X = 682, PANEL_Y = 198, STAGE_NUMBER = 1;
        const int TEXT_X = 722, REGION_Y = 266, NAME_Y = 337, STATUS_Y = 420, RADIUS = 28;
        const float SHADE = .79f, WAVE = 5, HALO = 46, PULSE = 4;
        const string NEW = "01    /    Ready", DONE = "01    /    Complete";
        DrawRect(SCREEN, new Color(INK, SHADE));
        _Label(MAP_NAME, PADDING, TITLE_Y, LARGE, WHITE, true);
        _Island(new(ISLAND_X, ISLAND_Y), new(ISLAND_RX, ISLAND_RY), (int)State.Game);
        _Route(new(ISLAND_X, ISLAND_Y));
        var point = new Vector2(ISLAND_X, ISLAND_Y);
        DrawCircle(point, HALO + WAVE * Mathf.Sin(PULSE * _time), GOLD, false, GAP, true);
        DrawCircle(point, RADIUS, GOLD);
        _Centered(STAGE_NUMBER.ToString(), ISLAND_X, ISLAND_Y + SMALL * HALF, MEDIUM, INK, true);
        DrawRect(new(PANEL_X, PANEL_Y, PANEL_WIDTH, PANEL_HEIGHT), BAR);
        DrawRect(new(PANEL_X, PANEL_Y, GAP, PANEL_HEIGHT), GOLD);
        _Label(NAMES[(int)State.Game], TEXT_X, REGION_Y, SMALL, ACCENTS[(int)State.Game], true);
        _Label(StageName, TEXT_X, NAME_Y, LARGE, WHITE, true);
        _Label(State.Run.Cleared ? DONE : NEW, TEXT_X, STATUS_Y, MEDIUM, GOLD);
    }

    private void _Route(Vector2 center)
    {
        const int COUNT = 150, ROUTE_WIDTH = 370, ROUTE_HEIGHT = 168, PIN = 7;
        const float MIN_SPAN = 1, STROKE = 9;
        var track = _library.Track;
        var path = Enumerable.Range(0, COUNT + 1)
            .Select(i => track.Position(i * track.Length / COUNT)).ToArray();
        var points = path.Select(p => track.AllowsLateralMovement ? new Vector2(p.X, p.Z) : new Vector2(p.X, -p.Y)).ToArray();
        var left = points.Min(p => p.X);
        var top = points.Min(p => p.Y);
        var width = Math.Max(MIN_SPAN, points.Max(p => p.X) - left);
        var height = Math.Max(MIN_SPAN, points.Max(p => p.Y) - top);
        var line = points.Select(p => center + new Vector2(((p.X - left) / width - HALF) * ROUTE_WIDTH,
            ((p.Y - top) / height - HALF) * ROUTE_HEIGHT)).ToArray();
        DrawPolyline(line, INK, STROKE, true);
        DrawPolyline(line, WHITE, GAP, true);
        DrawCircle(line[0], PIN, INK);
        DrawCircle(line[^1], PIN, GOLD);
    }

    private void _Island(Vector2 at, Vector2 size, int zone)
    {
        const int COUNT = 120, BAYS = 5, ROCKS = 13, EDGES = 3;
        const float OUTER_SCALE = 1, AMOUNT = .09f, BUMP = .045f, INSET = .92f, INNER = .74f, FADE = .45f;
        Vector2 Vertex(int index)
        {
            var a = Mathf.Tau * index / COUNT;
            var r = OUTER_SCALE + AMOUNT * Mathf.Sin(a * BAYS + zone) + BUMP * Mathf.Cos(a * ROCKS);
            return Vector2.FromAngle(a) * size * r;
        }

        var points = Enumerable.Range(0, COUNT).Select(Vertex).ToArray();
        var accent = ACCENTS[zone];
        var scales = new[] { OUTER_SCALE, INSET, INNER };
        var colors = new[] { MIST, accent.Darkened(FADE), accent };
        Array.ForEach(Enumerable.Range(0, EDGES).ToArray(), i =>
        {
            var scale = scales[i];
            DrawColoredPolygon(points.Select(p => at + p * scale).ToArray(), colors[i]);
        });
    }

    private void _Scene()
    {
        const int BAND = 108, TOP_Y = 281, BASE = 367, LINE = 436;
        const float SHADE = .65f, SWEEP = 70, EASE = -3;
        const string STATS = "{0} rings      {1}      Best   {2}", PART = "STAGE  01";
        if (_film?.GetVideoTexture() is { } movie)
        {
            DrawTextureRect(movie, SCREEN, false);
            return;
        }

        if (State.Page is not (Page.Outro or Page.Results))
            return;

        var result = State.Page == Page.Results;
        var heading = result ? CLEAR : StageName;
        var caption = ENDINGS[(int)State.Game];
        var offset = SWEEP * Mathf.Exp(EASE * (float)_sceneTime);
        DrawRect(SCREEN, new Color(INK, SHADE));
        DrawRect(new(SCREEN_LEFT, SCREEN_TOP, WIDTH, BAND), INK);
        DrawRect(new(SCREEN_LEFT, HEIGHT - BAND, WIDTH, BAND), INK);
        _Centered(result ? StageName : PART, CENTER, TOP_Y, MEDIUM, GOLD);
        _Centered(heading, CENTER + offset, BASE, LARGE, WHITE, true);
        const string TIME = @"mm\:ss\.ff";
        string Clock(int ticks) => TimeSpan.FromSeconds((double)ticks / Course.FPS).ToString(TIME);
        var stats = string.Format(STATS, State.Run.Rings, Clock(State.Run.Ticks), Clock(State.Run.Best));
        _Centered(result ? stats : caption, CENTER - offset, LINE, MEDIUM, MIST);
    }
}
