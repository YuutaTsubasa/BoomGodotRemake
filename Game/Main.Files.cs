using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const string FILE_NAME = "File {0}", CHOOSE = "Select a file";
    private const string BACK_LABEL = "Back", ENTER = "Enter", ESC = "Esc", ARROWS = "Left / Right";
    private const string CONFIRM = "Delete", CANCEL = "Cancel", DELETE = "Y", CONTINUE = "Continue";
    private const string SELECT = "Select", GAME = "Choose game", START = "Start", EXIT = "Exit";
    private const string MOVE = "Move", SPACE = "Space", JUMP = "Jump", SAVE = "Save & exit", FILES = "Choose file";
    private static readonly Color KEY = new("35495d"), BAR = new("102033f5"), PLATE = new("0b1835df");

    private Rect2 _SlotRect(int slot)
    {
        const int MIDDLE_SLOT = 1, STRIDE = 296, TALL = 426, SHORT = 106, CARD_W = 248, BOX_W = 256;
        const int BASE = 133, LOW = 514, LIFT = 19, SHIFT = 8;
        var x = CENTER + (slot - MIDDLE_SLOT) * STRIDE;
        var selected = slot == State.Slot;
        return State.Game == Title.RiseOfLyric
            ? new(x - CARD_W * HALF, selected ? BASE - LIFT : BASE, CARD_W, TALL)
            : new(x - BOX_W * HALF, selected ? LOW - SHIFT : LOW, BOX_W, SHORT);
    }

    private void _Slots()
    {
        const int TITLE_TOP = 32, TITLE_WIDTH = 253, TITLE_HEIGHT = 64, LABEL = 71, TEXT_Y = 78;
        DrawRect(new(PADDING, TITLE_TOP, TITLE_WIDTH, TITLE_HEIGHT), BAR);
        DrawRect(new(PADDING, TITLE_TOP, GAP, TITLE_HEIGHT), GOLD);
        _Label(CHOOSE, LABEL, TEXT_Y, LARGE, WHITE);
        Array.ForEach(SLOTS, _File);
        if (State.Page != Page.ConfirmDelete)
            return;

        _ConfirmDelete();
    }

    private void _File(int slot)
    {
        const int INSET = 25, NAME_Y = 42, DATA_Y = 77, CAPTION = 36, DETAILS = 66;
        var box = _SlotRect(slot);
        var active = slot == State.Slot;
        var name = string.Format(FILE_NAME, slot + 1);
        var panel = _panels[(int)State.Game];
        var image = _used[slot] ? panel.Saved : panel.Card;
        if (image != null && State.Game == Title.RiseOfLyric)
        {
            DrawTextureRect(image, box, false);
            _Centered(name, box.GetCenter().X, box.End.Y + CAPTION, MEDIUM, active ? GOLD : WHITE);
            _Centered(_previews[slot], box.GetCenter().X, box.End.Y + DETAILS, SMALL, WHITE);
            return;
        }

        DrawRect(box, PLATE);
        _Label(name, box.Position.X + INSET, box.Position.Y + NAME_Y, MEDIUM, WHITE);
        _Label(_previews[slot], box.Position.X + INSET, box.Position.Y + DATA_Y, SMALL, MIST);
        if (!active)
            return;

        DrawRect(new(box.Position.X, box.End.Y - GAP, box.Size.X, GAP), GOLD);
    }

    private void _ConfirmDelete()
    {
        const int DIALOG_X = 370, DIALOG_Y = 278, DIALOG_WIDTH = 540, DIALOG_HEIGHT = 150, PROMPT_Y = 368;
        const float SHADE = 0.72f;
        const string ASK = "Delete File {0}?";
        DrawRect(SCREEN, new Color(INK, SHADE));
        DrawRect(new(DIALOG_X, DIALOG_Y, DIALOG_WIDTH, DIALOG_HEIGHT), INK);
        _Centered(string.Format(ASK, State.Slot + 1), CENTER, PROMPT_Y, LARGE, GOLD);
    }

    private void _Footer()
    {
        const string STEER = "Arrows", RUN = "Run / steer";
        const string SHIFT = "Shift", DASH = "Dash", ELEMENT = "X", SWITCH = "Fire / Ice";
        const string SKIP = "Skip", MAP = "Map", REPLAY = "Replay", BEGIN = "Enter stage";
        (string Key, string Text)[] hints = State.Page switch
        {
            Page.Library => [(ARROWS, GAME), (ENTER, SELECT), (ESC, EXIT)],
            Page.Start => [(ENTER, START), (ESC, BACK_LABEL)],
            Page.ConfirmDelete => [(ENTER, CONFIRM), (ESC, CANCEL)],
            Page.Map => [(ENTER, State.Run.Cleared ? REPLAY : BEGIN), (ESC, SAVE)],
            Page.Chase or Page.Encounter or Page.Movie or Page.Outro => [(ENTER, SKIP), (ESC, SAVE)],
            Page.Results => [(ENTER, MAP), (ESC, SAVE)],
            Page.Playing when _library.Track.AllowsLateralMovement =>
                [(STEER, RUN), (SPACE, JUMP), (SHIFT, DASH), (ESC, SAVE)],
            Page.Playing when State.Game == Title.FireAndIce =>
                [(ARROWS, MOVE), (SPACE, JUMP), (SHIFT, DASH), (ELEMENT, SWITCH), (ESC, SAVE)],
            Page.Playing => [(ARROWS, MOVE), (SPACE, JUMP), (SHIFT, DASH), (ESC, SAVE)],
            _ => [(ARROWS, FILES), (ENTER, CONTINUE), (DELETE, CONFIRM), (ESC, BACK_LABEL)]
        };
        if (State.Page == Page.Playing)
        {
            _Controls(hints);
            return;
        }

        const int MARGIN = 18, SPACE_AFTER = 26, PAD = 10, KEY_TOP = 673, KEY_HEIGHT = 30, TEXT_BASELINE = 696;
        float Measure(string text) => TEXT.GetStringSize(text, fontSize: SMALL).X;
        float HintWidth((string Key, string Text) hint) => Measure(hint.Key) + MARGIN + PAD + Measure(hint.Text) + SPACE_AFTER;
        var x = (WIDTH - hints.Sum(HintWidth) + SPACE_AFTER) * HALF;
        DrawRect(new(SCREEN_LEFT, BOTTOM, WIDTH, HEIGHT - BOTTOM), BAR);
        Array.ForEach(hints, hint =>
        {
            var w = Measure(hint.Key) + MARGIN;
            DrawRect(new(x, KEY_TOP, w, KEY_HEIGHT), KEY);
            DrawRect(new(x, KEY_TOP + KEY_HEIGHT, w, KEY_UNDERLINE), MIST);
            _Centered(hint.Key, x + w * HALF, TEXT_BASELINE, SMALL, WHITE);
            _Label(hint.Text, x + w + PAD, TEXT_BASELINE, SMALL, WHITE);
            x += HintWidth(hint);
        });
    }
}
