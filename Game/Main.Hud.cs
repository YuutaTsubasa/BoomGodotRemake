using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const int ICON_X = 42, LABEL_X = 68, VALUE_X = 171, ROW = 38, FIRST_ROW = 51;
    private static readonly Color OUTLINE = new("081831"), LILAC = new("dba3ff");
    private static readonly Color FACE = new("164776"), INDIGO = new("6851df"), PURPLE = new("aa52fc");
    private readonly Minimap _minimap = new();

    private void _Stage()
    {
        const string TIME = "TIME", RINGS = "RINGS", FORMAT = @"mm\:ss\.ff";
        const int SECOND_ROW = FIRST_ROW + ROW;
        var run = State.Run;
        if (_stage == null)
            _Practice(run);

        var clock = TimeSpan.FromSeconds((double)run.Ticks / Course.FPS);
        _Stat(TIME, clock.ToString(FORMAT), FIRST_ROW);
        _Stat(RINGS, run.Rings.ToString(), SECOND_ROW);
        _Watch(new(ICON_X, FIRST_ROW - ICON_LIFT));
        _Ring(new(ICON_X, SECOND_ROW - ICON_LIFT));
        _Collection(run);
        _Alert(run);
    }

    private void _Collection(Run run)
    {
        const int THIRD_ROW = FIRST_ROW + ROW + ROW;
        const string SHARDS = "SHARDS", CRATES = "CRATES", COUNTER = "{0} / {1}", ELEMENT = "X", ICE = "ICE", FIRE = "FIRE";
        var crystal = State.Game == Title.ShatteredCrystal;
        var (found, total) = _minimap.Collection;
        var origin = new Vector2(ICON_X, THIRD_ROW - ICON_LIFT);
        if (total > FIRST)
        {
            _Stat(crystal ? SHARDS : CRATES, string.Format(COUNTER, found, total), THIRD_ROW);
            if (crystal)
                _Gem(origin);
            else
                _Box(origin);
        }

        if (State.Game != Title.FireAndIce)
            return;

        var y = total > FIRST ? THIRD_ROW + ROW : THIRD_ROW;
        var tint = run.Fire ? Colors.Orange : Colors.LightSkyBlue;
        var center = new Vector2(ICON_X, y - ICON_LIFT);
        DrawCircle(center, ICON + GAP, OUTLINE, true, FULL, true);
        DrawCircle(center, ICON, tint, true, FULL, true);
        _Centered(ELEMENT, ICON_X, y - STEP, SMALL, INK);
        _Outlined(run.Fire ? FIRE : ICE, new(LABEL_X, y), SMALL, tint, true);
    }

    private void _Alert(Run run)
    {
        const int Y = 66;
        const string SWITCH = "X    Switch element", HIT = "Recovering";
        var blocked = _library.Track.Blocked(run);
        if (!blocked && run.Guard == FIRST)
            return;

        var text = blocked ? SWITCH : HIT;
        var w = TEXT.GetStringSize(text, fontSize: SMALL).X;
        _Outlined(text, new(CENTER - w * HALF, Y), SMALL, GOLD);
    }

    private void _Stat(string label, string value, int y)
    {
        const int VALUE = 28, CAPTION = 19, RAISE = 2;
        _Outlined(label, new(LABEL_X, y - RAISE), CAPTION, GOLD, true);
        _Outlined(value, new(VALUE_X, y), VALUE, WHITE, true);
    }

    private void _Outlined(string text, Vector2 at, int size, Color color, bool heavy = false)
    {
        const int THIN = 4, THICK = 6;
        var font = heavy ? BOLD : TEXT;
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, FULL, size, heavy ? THICK : THIN, OUTLINE);
        DrawString(font, at, text, HorizontalAlignment.Left, FULL, size, color);
    }

    private const int ICON_LIFT = 10, ICON = 12;

    private void _Watch(Vector2 p)
    {
        const int CAP = 16, HAND = 7, SHORT = 4;
        var top = p + Vector2.Up * CAP;
        DrawLine(top + Vector2.Left * SHORT, top + Vector2.Right * SHORT, OUTLINE, HAND, true);
        DrawLine(top + Vector2.Left * SHORT, top + Vector2.Right * SHORT, WHITE, SHORT, true);
        DrawCircle(p, ICON + GAP, OUTLINE, true, FULL, true);
        DrawCircle(p, ICON, WHITE, true, FULL, true);
        DrawCircle(p, ICON_LIFT, FACE, true, FULL, true);
        DrawPolyline([p + Vector2.Up * HAND, p, p + new Vector2(SHORT, SHORT)], WHITE, GAP - STEP, true);
    }

    private void _Ring(Vector2 p)
    {
        const int STROKE = 6, SHINE = 2;
        DrawCircle(p, ICON_LIFT, OUTLINE, false, ICON, true);
        DrawCircle(p, ICON_LIFT, Colors.DarkOrange, false, STROKE + STEP, true);
        DrawCircle(p, ICON_LIFT, GOLD, false, STROKE - STEP, true);
        DrawArc(p, ICON, Mathf.Pi, Mathf.Tau - HALF, SMALL, WHITE, SHINE, true);
    }

    private void _Gem(Vector2 p)
    {
        const int TALL = 16;
        var top = p + Vector2.Up * TALL;
        var basePoint = p + Vector2.Down * TALL;
        var left = p + Vector2.Left * ICON;
        var right = p + Vector2.Right * ICON;
        DrawPolyline([top, left, basePoint, right, top], OUTLINE, GAP + GAP, true);
        DrawColoredPolygon([top, left, basePoint, right], LILAC);
        DrawColoredPolygon([left, p, basePoint], INDIGO);
        DrawColoredPolygon([right, p, basePoint], PURPLE);
        DrawColoredPolygon([top, p, left], WHITE);
    }

    private void _Box(Vector2 p)
    {
        var box = new Rect2(p - Vector2.One * ICON, Vector2.One * ICON / HALF);
        DrawRect(box.Grow(GAP), OUTLINE);
        DrawRect(box, GOLD);
        DrawRect(box.Grow(-GAP), Colors.SaddleBrown);
        DrawLine(box.Position, box.End, GOLD, GAP, true);
    }

    private void _Controls((string Key, string Text)[] hints)
    {
        const int FONT = 17, Y = 696, KEY_PAD = 14, SPACE_AFTER = 22, PAD = 7, LIFT = 18, H = 24;
        const float SHADE = .65f;
        float Measure(string text) => TEXT.GetStringSize(text, fontSize: FONT).X;
        float Span((string Key, string Text) hint) => Measure(hint.Key) + KEY_PAD + PAD + Measure(hint.Text) + SPACE_AFTER;
        var x = (WIDTH - hints.Sum(Span) + SPACE_AFTER) * HALF;
        Array.ForEach(hints, hint =>
        {
            var w = Measure(hint.Key) + KEY_PAD;
            DrawRect(new(x, Y - LIFT, w, H), new Color(OUTLINE, SHADE));
            DrawRect(new(x, Y - LIFT + H, w, STEP), MIST);
            _Outlined(hint.Key, new(x + KEY_PAD * HALF, Y), FONT, WHITE);
            _Outlined(hint.Text, new(x + w + PAD, Y), FONT, WHITE);
            x += Span(hint);
        });
    }
}
