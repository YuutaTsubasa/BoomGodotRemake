using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const string BRAND = "SONIC", BOOM = "BOOM", SELECT = "SELECT A GAME";
    private const string START = "PRESS START", CHOOSE = "SELECT A SAVE", NUMBER = "0{0}";
    private const string MOVE = "←   →    Select", OPEN = "Enter    Confirm", RETURN = "Esc    Back";
    private const string EXIT = "Esc    Save & exit", PLAY = "←   →    Move          Space    Jump";
    private const int SMALL = 18, MEDIUM = 24, LARGE = 38, HERO = 64, FOOT = 684;
    private const float PADDING = 40, FULL = -1;
    private static readonly string[] NAMES = ["RISE OF LYRIC", "SHATTERED CRYSTAL", "FIRE & ICE"];
    private static readonly string[] HEADS = ["RISE OF", "SHATTERED", "FIRE"];
    private static readonly string[] TAILS = ["LYRIC", "CRYSTAL", "& ICE"];
    private static readonly string[] PLATFORM = ["Wii U", "Nintendo 3DS", "Nintendo 3DS"];
    private static readonly Color INK = new("07132b"), GOLD = new("ffe045"), WHITE = Colors.White, MIST = new("aac7dd");
    private static readonly Color[] ACCENTS = [new("57ffdc"), new("ecafff"), new("ffb050")];
    private static readonly SystemFont BOLD = new() { FontNames = ["Arial Black", "Segoe UI", "DejaVu Sans"], FontWeight = 900, FontItalic = true };
    private static readonly SystemFont TEXT = new() { FontNames = ["Segoe UI", "DejaVu Sans"], FontWeight = 650 };

    public override void _Draw()
    {
        const int ERROR_Y = 610;
        switch (State.Page)
        {
            case Page.Library:
                _Carousel();
                break;
            case Page.Start:
                _Start();
                break;
            case Page.Slots:
                _Slots();
                break;
            case Page.Playing:
                _Stage();
                break;
        }

        _Footer();
        if (_error == null)
            return;

        _Label(_error, PADDING, ERROR_Y, MEDIUM, GOLD);
    }

    private void _Label(string caption, float x, float y, int size, Color color, bool bold = false) =>
        DrawString(bold ? BOLD : TEXT, new(x, y), caption, HorizontalAlignment.Left, FULL, size, color);

    private void _Brand()
    {
        const int SECOND = 183, BASE = 58;
        _Label(BRAND, PADDING, BASE, LARGE, WHITE, true);
        _Label(BOOM, SECOND, BASE, LARGE, GOLD, true);
    }

    private void _Carousel()
    {
        const int HEADER_X = 1050, HEADER_Y = 54;
        DrawRect(new(FIRST, FIRST, WIDTH, TOP), INK);
        _Brand();
        _Label(SELECT, HEADER_X, HEADER_Y, SMALL, WHITE, true);
        Array.ForEach(_panels, _Card);
    }

    private void _Card(Panorama panel)
    {
        const int INSET = 27, TAB = 58, BADGE_Y = 144, BADGE_W = 61, BADGE_H = 42, SHIFT = 11;
        const int BASE = 506, SUB = 563, LIGHT = 6, LINE = 594, SMALLER = 34, BIG = 54, LIMIT = 465;
        const float DIM = 0.31f;
        var index = (int)panel.Game;
        var active = panel.Game == State.Game;
        var box = panel.Surface.GetRect();
        var x = box.Position.X + INSET;
        if (!active)
            DrawRect(box, new Color(INK, DIM));

        var accent = active ? GOLD : ACCENTS[index];
        DrawRect(new(x, TOP + INSET, BADGE_W, BADGE_H), accent);
        _Label(string.Format(NUMBER, index + STEP), x + SHIFT, BADGE_Y, MEDIUM, INK, true);
        _Label(PLATFORM[index], x, LINE, SMALL, accent);
        var size = box.Size.X > LIMIT ? LARGE : SMALLER;
        _Label(HEADS[index], x, BASE, size, WHITE, true);
        _Label(TAILS[index], x, SUB, BIG, WHITE, true);
        if (!active)
            return;

        DrawRect(box, GOLD, false, LIGHT);
        var right = box.End.X;
        DrawColoredPolygon([new(right - TAB, BOTTOM), new(right, BOTTOM - TAB), new(right, BOTTOM)], GOLD);
    }

    private void _Start()
    {
        const int BASE = 446, BUTTON = 501, SIZE = 289, HIGH = 69, OFFSET = 30, TEXT_Y = 546;
        const float PULSE = 3.5f, LIGHT = 0.15f;
        _Brand();
        _Label(NAMES[(int)State.Game], PADDING, BASE, HERO, WHITE, true);
        DrawRect(new(PADDING, BUTTON, SIZE, HIGH), GOLD.Lerp(WHITE, LIGHT + LIGHT * Mathf.Sin(_time * PULSE)));
        _Label(START, PADDING + OFFSET, TEXT_Y, MEDIUM, INK, true);
    }

    private static Rect2 _SlotRect(int slot)
    {
        const int HORIZONTAL = 402, Y = 293, W = 388, H = 186;
        return new(PADDING + slot * HORIZONTAL, Y, W, H);
    }

    private void _Slots()
    {
        const int CAPTION = 192, HEADING = 244, OFFSET = 32, BASE = 93, STATUS = 146;
        _Brand();
        _Label(NAMES[(int)State.Game], PADDING, CAPTION, MEDIUM, ACCENTS[(int)State.Game], true);
        _Label(CHOOSE, PADDING, HEADING, LARGE, WHITE, true);
        Array.ForEach(SLOTS, index =>
        {
            var box = _SlotRect(index);
            var active = index == State.Slot;
            DrawRect(box, active ? GOLD : INK);
            var x = box.Position.X + OFFSET;
            _Label(string.Format(NUMBER, index + STEP), x, box.Position.Y + BASE, HERO, active ? INK : WHITE, true);
            _Label(_previews[index], x, box.Position.Y + STATUS, MEDIUM, active ? INK : MIST);
        });
    }

    private void _Footer()
    {
        const int RIGHT_EDGE = 1030, PREVIOUS = 838;
        DrawRect(new(FIRST, BOTTOM, WIDTH, HEIGHT - BOTTOM), INK);
        var playing = State.Page == Page.Playing;
        if (State.Page is Page.Slots or Page.Library)
            _Label(MOVE, PADDING, FOOT, SMALL, MIST);

        if (playing)
            _Label(PLAY, PADDING, FOOT, SMALL, MIST);

        if (State.Page is Page.Start or Page.Slots)
            _Label(RETURN, PREVIOUS, FOOT, SMALL, WHITE);

        _Label(playing ? EXIT : OPEN, RIGHT_EDGE, FOOT, SMALL, GOLD);
    }

    private void _Stage()
    {
        const int GROUND = 525, EDGE = 8, HUD = 58, INFO = 928, RADIUS = 26, SPACING = 48;
        const int ORIGIN = 116, CAMERA = 370, TRACK = 250, Y = GROUND - RADIUS;
        const string COUNTER = "TEST RUN    /    {0} of {1} rings";
        var run = State.Run;
        var offset = ORIGIN - Mathf.Clamp(run.X - CAMERA, FIRST, Run.END - WIDTH + TRACK);
        DrawRect(new(FIRST, FIRST, WIDTH, TOP), INK);
        _Label(NAMES[(int)State.Game], PADDING, HUD, MEDIUM, WHITE, true);
        _Label(string.Format(COUNTER, run.Rings, Run.TOTAL), INFO, HUD, MEDIUM, GOLD);
        DrawRect(new(FIRST, GROUND, WIDTH, BOTTOM - GROUND), INK);
        DrawRect(new(FIRST, GROUND, WIDTH, EDGE), ACCENTS[(int)State.Game]);
        Array.ForEach(Enumerable.Range(run.Rings + STEP, Run.TOTAL - run.Rings).ToArray(), ring =>
            DrawCircle(new(offset + ring * Run.INTERVAL, GROUND - SPACING), RADIUS * HALF, GOLD, false, GAP, true));
        var center = new Vector2(offset + run.X, Y - run.Height);
        DrawCircle(center, RADIUS, Colors.DodgerBlue, true, FULL, true);
        DrawCircle(center, RADIUS, WHITE, false, GAP, true);
        DrawArc(center, RADIUS * HALF, _time, _time + Mathf.Pi, SPACING, WHITE, GAP, true);
    }
}
