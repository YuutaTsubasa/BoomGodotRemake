using Boom.Core;
using Godot;

namespace Boom;

public partial class Main : Control
{
    private const int FIRST = 0, STEP = 1;
    private const float WIDTH = 1280, HEIGHT = 720, HALF = 0.5f, TOP = 88, BOTTOM = 656;
    private const float ACTIVE = 0.42f, REST = (STEP - ACTIVE) * HALF, SPEED = 8, GAP = 4;
    private const string SAVES = "user://slots", ERROR = "Save unavailable. Check the file and try again.";
    private const string LEFT = "ui_left", RIGHT = "ui_right", ACCEPT = "ui_accept", BACK = "ui_cancel";
    private static readonly Title[] TITLES = Enum.GetValues<Title>();
    private static readonly int[] SLOTS = Enumerable.Range(FIRST, Session.SLOTS).ToArray();
    private readonly Panorama[] _panels = new Panorama[TITLES.Length];
    private readonly float[] _widths = Enumerable.Repeat(WIDTH / TITLES.Length, TITLES.Length).ToArray();
    private readonly string[] _previews = new string[Session.SLOTS];
    private readonly bool[] _used = new bool[Session.SLOTS];
    private Page? _lastPage;
    private Library _library = null!;
    private string? _error;
    private bool _jump;
    private float _time;
    private Session State => _library.Current;

    public override void _Ready()
    {
        GetTree().AutoAcceptQuit = false;
        _library = new Library(new Saves(ProjectSettings.GlobalizePath(_SaveDirectory())));
        _library.Changed += _Changed;
        Array.ForEach(TITLES, _CreatePanel);
        _Changed(State);
        _Layout(FIRST);
        _Smoke();
    }

    private void _CreatePanel(Title title)
    {
        var panel = new Panorama(title);
        _panels[(int)title] = panel;
        AddChild(panel.Surface);
        const string NO_MEDIA = "--no-media";
        panel.Start(OS.GetCmdlineUserArgs().Contains(NO_MEDIA));
    }

    private void _Changed(Session session)
    {
        if (_lastPage == session.Page)
            return;

        _lastPage = session.Page;
        _error = null;
        if (session.Page == Page.Slots)
            Array.ForEach(SLOTS, _Preview);

        _ChangeScene();
        Array.ForEach(_panels, panel => panel.Display(session));
        QueueRedraw();
    }

    private void _Preview(int slot)
    {
        const string EMPTY = "New game", CORRUPT = "Unreadable";
        _used[slot] = false;
        try
        {
            var save = _library.Preview(slot);
            _used[slot] = save.HasValue;
            _previews[slot] = save is { } run ? _Progress(run) : EMPTY;
        }
        catch (Exception error) when (_IsStorageError(error))
        {
            _previews[slot] = CORRUPT;
        }
    }

    public override void _Process(double delta)
    {
        _AdvanceScene(delta);
        _time += (float)delta;
        _Layout((float)delta);
        QueueRedraw();
    }

    private void _Layout(float delta)
    {
        const float OPENING = 0.6f;
        var x = (float)FIRST;
        var library = State.Page == Page.Library;
        var blend = _time < OPENING ? FIRST : STEP - Mathf.Exp(-SPEED * delta);
        Array.ForEach(TITLES, title =>
        {
            var index = (int)title;
            var target = WIDTH * (title == State.Game ? ACTIVE : REST);
            var w = Mathf.Lerp(_widths[index], target, blend);
            _widths[index] = w;
            var divider = index == TITLES.Length - STEP ? FIRST : GAP;
            var area = library ? new Rect2(x, FIRST, w - divider, HEIGHT) : new Rect2(FIRST, FIRST, WIDTH, HEIGHT);
            _panels[index].Layout(area, library || title == State.Game);
            x += w;
        });
    }

    public override void _PhysicsProcess(double delta)
    {
        if (State.Page == Page.Playing)
            _Tick();
        _jump = false;
    }

    private void _Tick()
    {
        try
        {
            _library.Tick(Input.GetAxis(LEFT, RIGHT), _jump);
        }
        catch (Exception error) when (_IsStorageError(error))
        {
            _error = ERROR;
            GD.PushError(error.Message);
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input.IsActionPressed(BACK))
        {
            if (State.Page == Page.Library)
                GetTree().Quit();
            else
                _Try(_library.Back);

            return;
        }

        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Y }
            or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Y })
        {
            _Try(_library.RequestDelete);
            return;
        }

        if (input.IsActionPressed(ACCEPT) || input is InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Start })
        {
            _Accept();
            return;
        }

        if (input is InputEventMouseButton { Pressed: true } click)
        {
            _Click(click);
            return;
        }

        if (input.IsActionPressed(LEFT))
            _library.Move(-STEP);
        else if (input.IsActionPressed(RIGHT))
            _library.Move(STEP);
    }

    private void _Accept()
    {
        if (State.Page == Page.Playing)
        {
            _jump = true;
            return;
        }

        _Try(_library.Accept);
    }

    private void _Click(InputEventMouseButton click)
    {
        if (click.ButtonIndex == MouseButton.Right)
        {
            _Try(_library.Back);
            return;
        }

        if (click.ButtonIndex != MouseButton.Left || State.Page == Page.ConfirmDelete)
            return;

        if (State.Page == Page.Start || State.Page >= Page.Map)
        {
            _Accept();
            return;
        }

        var carousel = State.Page == Page.Library;
        var index = carousel
            ? Array.FindIndex(_panels, panel => panel.Surface.GetRect().HasPoint(click.Position))
            : Array.FindIndex(SLOTS, slot => _SlotRect(slot).HasPoint(click.Position));
        if (index < FIRST)
            return;

        var current = carousel ? (int)State.Game : State.Slot;
        var count = carousel ? TITLES.Length : SLOTS.Length;
        if (index != current)
            _library.Move((index + count - current) % count == STEP ? STEP : -STEP);

        _Accept();
    }

    private static bool _IsStorageError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException;

    private void _Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception error) when (_IsStorageError(error))
        {
            _error = ERROR;
            GD.PushError(error.Message);
        }
    }

    public override void _Notification(int what)
    {
        if (what != NotificationWMCloseRequest || _library is null)
            return;

        _Try(() =>
        {
            _library.Save();
            GetTree().Quit();
        });
    }
}
