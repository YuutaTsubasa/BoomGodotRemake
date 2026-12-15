using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const int LABEL_X = 32, VALUE_X = 131, ROW = 34, FIRST_ROW = 49;
    private static readonly Color OUTLINE = new("081831");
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
        _Collection(run);
        _Alert(run);
    }

    private void _Collection(Run run)
    {
        const int THIRD_ROW = FIRST_ROW + ROW + ROW;
        const string SHARDS = "SHARDS", CRATES = "CRATES", COUNTER = "{0} / {1}", ELEMENT = "MODE", ICE = "ICE", FIRE = "FIRE";
        var crystal = State.Game == Title.ShatteredCrystal;
        var (found, total) = _minimap.Collection;
        if (total > 0)
            _Stat(crystal ? SHARDS : CRATES, string.Format(COUNTER, found, total), THIRD_ROW);

        if (State.Game != Title.FireAndIce)
            return;

        var y = total > 0 ? THIRD_ROW + ROW : THIRD_ROW;
        var tint = run.Fire ? Colors.Orange : Colors.LightSkyBlue;
        _Stat(ELEMENT, run.Fire ? FIRE : ICE, y, tint);
    }

    private void _Alert(Run run)
    {
        const int Y = 66;
        const string SWITCH = "X    Switch element", HIT = "Recovering";
        var blocked = _library.Track.Blocked(run);
        if (!blocked && run.Guard == 0)
            return;

        var text = blocked ? SWITCH : HIT;
        var w = TEXT.GetStringSize(text, fontSize: SMALL).X;
        _Outlined(text, new(CENTER - w * HALF, Y), SMALL, GOLD);
    }

    private void _Stat(string label, string value, int y, Color? tint = null)
    {
        const int VALUE = 30, CAPTION = 25, RAISE = 1;
        _Outlined(label, new(LABEL_X, y - RAISE), CAPTION, GOLD, true);
        _Outlined(value, new(VALUE_X, y), VALUE, tint ?? WHITE, true);
    }

    private void _Outlined(string text, Vector2 at, int size, Color color, bool heavy = false)
    {
        const int THIN = 4, THICK = 6;
        var font = heavy ? STAT_FONT : TEXT;
        DrawStringOutline(font, at, text, HorizontalAlignment.Left, FULL, size, heavy ? THICK : THIN, OUTLINE);
        DrawString(font, at, text, HorizontalAlignment.Left, FULL, size, color);
    }

    private void _Controls((string Key, string Text)[] hints)
    {
        const int FONT = 18, HINT_BASELINE = 696, KEY_PAD = 14, SPACE_AFTER = 22, PAD = 7, LIFT = 18, KEY_HEIGHT = 24;
        const float SHADE = .65f;
        float Measure(string text) => TEXT.GetStringSize(text, fontSize: FONT).X;
        float Span((string Key, string Text) hint) => Measure(hint.Key) + KEY_PAD + PAD + Measure(hint.Text) + SPACE_AFTER;
        var x = (WIDTH - hints.Sum(Span) + SPACE_AFTER) * HALF;
        Array.ForEach(hints, hint =>
        {
            var w = Measure(hint.Key) + KEY_PAD;
            DrawRect(new(x, HINT_BASELINE - LIFT, w, KEY_HEIGHT), new Color(OUTLINE, SHADE));
            DrawRect(new(x, HINT_BASELINE - LIFT + KEY_HEIGHT, w, KEY_UNDERLINE), MIST);
            _Outlined(hint.Key, new(x + KEY_PAD * HALF, HINT_BASELINE), FONT, WHITE);
            _Outlined(hint.Text, new(x + w + PAD, HINT_BASELINE), FONT, WHITE);
            x += Span(hint);
        });
    }
}
