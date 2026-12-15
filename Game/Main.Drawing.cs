using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const int SMALL = 21, MEDIUM = 29, LARGE = 38, PADDING = 44;
    private const float FULL = -1, CENTER = WIDTH * HALF;
    private static readonly string[] NAMES = ["RISE OF LYRIC", "SHATTERED CRYSTAL", "FIRE & ICE"];
    private static readonly Color INK = new("0f2034"), GOLD = new("ffd452"), WHITE = Colors.White, MIST = new("d0e1ee");
    private static readonly Color[] ACCENTS = [new("57ffdc"), new("ecafff"), new("ffb050")];
    private static readonly string[] FALLBACKS = ["Barlow Semi Condensed", "Bahnschrift", "Segoe UI", "DejaVu Sans"];
    private const int EXTRA_BOLD = 800, SEMI_BOLD = 600;
    private const string HEADING_FACE = "ExtraBoldItalic.ttf", STAT_FACE = "ExtraBold.ttf", BODY_FACE = "SemiBold.ttf";
    private static readonly Font HEADING = _Font(HEADING_FACE, EXTRA_BOLD, italic: true);
    private static readonly Font STAT_FONT = _Font(STAT_FACE, EXTRA_BOLD);
    private static readonly Font TEXT = _Font(BODY_FACE, SEMI_BOLD);

    private static Font _Font(string face, int weight, bool italic = false)
    {
        const string ROOT = "res://Generated/Fonts/BarlowSemiCondensed-";
        var path = ROOT + face;
        if (ResourceLoader.Exists(path))
            return GD.Load<FontFile>(path);

        return new SystemFont
        {
            FontNames = FALLBACKS,
            FontWeight = weight, FontItalic = italic
        };
    }

    public override void _Draw()
    {
        const int ERROR_Y = 642;
        switch (State.Page)
        {
            case Page.Library:
            case Page.Start:
                Array.ForEach(_panels, _Card);
                break;
            case Page.Slots:
            case Page.ConfirmDelete:
                _Slots();
                break;
            case Page.Map:
                _Map();
                break;
            case Page.Chase:
            case Page.Encounter:
            case Page.Movie:
            case Page.Outro:
            case Page.Results:
                _Scene();
                break;
            case Page.Playing:
                _Stage();
                break;
        }

        if (_film == null)
            _Footer();

        if (_error == null)
            return;

        _Label(_error, PADDING, ERROR_Y, SMALL, GOLD);
    }

    private void _Label(string caption, float x, float y, int size, Color color, bool bold = false) =>
        DrawString(bold ? HEADING : TEXT, new(x, y), caption, HorizontalAlignment.Left, FULL, size, color);

    private void _Centered(string caption, float x, float y, int size, Color color, bool bold = false)
    {
        var font = bold ? HEADING : TEXT;
        var width = font.GetStringSize(caption, fontSize: size).X;
        _Label(caption, x - width * HALF, y, size, color, bold);
    }

    private void _Card(Panorama panel)
    {
        const float DIM = 0.32f, MARGIN = 0.94f, LOGO_Y = 345, START_Y = 301, START_SIZE = 662;
        const float MIN_LOGO = 18, CARD_WIDTH = WIDTH * ACTIVE;
        var box = panel.Surface.GetRect();
        if (!panel.Surface.Visible)
            return;

        var expansion = Mathf.InverseLerp(CARD_WIDTH, WIDTH, Mathf.Max(CARD_WIDTH, box.Size.X));
        var width = Mathf.Lerp(Mathf.Min(box.Size.X, CARD_WIDTH) * MARGIN, START_SIZE, expansion);
        if (width >= MIN_LOGO)
            _Logo(panel, box.GetCenter().X, Mathf.Lerp(LOGO_Y, START_Y, expansion), width);

        if (panel.Game != State.Game)
        {
            DrawRect(box, new Color(INK, DIM));
            return;
        }

        DrawRect(new(box.Position.X, BOTTOM - GAP, box.Size.X, GAP), new Color(GOLD, FULL_WIDTH_RATIO - expansion));
    }

    private void _Logo(Panorama panel, float center, float middle, float width)
    {
        const float OFFSET = 0.25f, MARK = 0.412f, SUB_Y = 0.39f, SUB_H = 0.132f;
        const float FIRE_X = 0.304f, FIRE_Y = 0.316f, FIRE_W = 0.67f, FIRE_H = 0.177f;
        var x = center - width * HALF;
        var y = middle - width * OFFSET;
        if (panel.Logo is { } logo)
        {
            var height = width * HEIGHT / WIDTH;
            DrawTextureRect(logo, new(x, middle - height * HALF, width, height), false);
            return;
        }

        if (panel.Brand == null)
        {
            _Fallback(panel.Game, center, middle, width);
            return;
        }

        if (panel.Game == Title.RiseOfLyric)
        {
            _Rise(panel, x, y, width);
            return;
        }

        DrawTextureRect(panel.Brand, new(x, y, width, width * MARK), false);
        var sub = panel.Game == Title.FireAndIce
            ? new Rect2(x + width * FIRE_X, y + width * FIRE_Y, width * FIRE_W, width * FIRE_H)
            : new Rect2(x, y + width * SUB_Y, width, width * SUB_H);
        if (panel.Tag == null)
            return;

        DrawTextureRect(panel.Tag, sub, false);
    }

    private void _Rise(Panorama panel, float x, float y, float width)
    {
        const float DESIGN_WIDTH = 654;
        const int SONIC = 115, B_Y = 84, FIRST_X = 166, FIRST_Y = 111, SECOND_X = 339, SECOND_Y = 113;
        const int M_X = 440, M_Y = 94, RISE_X = 85, LYR_X = 321, LINE = 267, OF_X = 282, OF_Y = 284;
        const float LOGO_ORIGIN = 0, NATURAL_SCALE = 1, OF_SCALE = 0.57f, SUB_SCALE = 0.95f;
        var scale = width / DESIGN_WIDTH;
        void DrawPart(Texture2D? texture, float left, float top, float ratio = NATURAL_SCALE)
        {
            if (texture == null)
                return;

            var point = new Vector2(x + left * scale, y + top * scale);
            DrawTextureRect(texture, new(point, texture.GetSize() * scale * ratio), false);
        }

        DrawPart(panel.Brand, SONIC, LOGO_ORIGIN);
        DrawPart(panel.B, LOGO_ORIGIN, B_Y);
        DrawPart(panel.M, M_X, M_Y);
        DrawPart(panel.SecondO, SECOND_X, SECOND_Y);
        DrawPart(panel.FirstO, FIRST_X, FIRST_Y);
        DrawPart(panel.Rise, RISE_X, LINE, SUB_SCALE);
        DrawPart(panel.Of, OF_X, OF_Y, OF_SCALE);
        DrawPart(panel.Lyric, LYR_X, LINE, SUB_SCALE);
    }

    private void _Fallback(Title game, float center, float middle, float width)
    {
        const string SONIC = "SONIC", BOOM = "BOOM";
        const float HEAD = 0.135f, BODY = 0.225f, SUB = 0.06f, BASE = 0.12f, LAST = 0.20f;
        const float LIFT = 0.07f, DARK = 0.62f, PLATE = 0.29f;
        DrawRect(new(center - width * HALF, middle - width * PLATE, width, width * PLATE / HALF), new Color(INK, DARK));
        _Centered(SONIC, center, middle - width * LIFT, (int)(width * HEAD), GOLD, true);
        _Centered(BOOM, center, middle + width * BASE, (int)(width * BODY), WHITE, true);
        _Centered(NAMES[(int)game], center, middle + width * LAST, (int)(width * SUB), ACCENTS[(int)game], true);
    }

    private void _Practice(Run run)
    {
        const int FLOOR = 528, UNIT = 38, RADIUS = 28, ORIGIN = 310;
        DrawRect(new(SCREEN_LEFT, FLOOR, WIDTH, HEIGHT - FLOOR), INK);
        Array.ForEach(Enumerable.Range(0, _library.Track.Objects.Count).ToArray(), i =>
        {
            if (run.Taken(i))
                return;

            var item = _library.Track.Objects[i];
            DrawCircle(new(ORIGIN + (item.X - run.X) * UNIT, FLOOR - UNIT), RADIUS * HALF, GOLD, false, GAP, true);
        });
        DrawCircle(new(ORIGIN, FLOOR - RADIUS - UNIT * run.Height), RADIUS, Colors.DodgerBlue);
    }
}
