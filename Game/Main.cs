using Boom.Core;
using Godot;

namespace Boom;

public partial class Main : Control
{
    private const string STAGES_PATH = "res://Generated/Stages", NO_MEDIA = "--no-media";
    private const int PRIMARY_CONTROLLER = 0, NEXT_OPTION = 1, PREVIOUS_OPTION = -1;
    private const float SCREEN_LEFT = 0, SCREEN_TOP = 0, FULL_WIDTH_RATIO = 1, KEY_UNDERLINE = 1;
    private static readonly Rect2 SCREEN = new(Vector2.Zero, new Vector2(WIDTH, HEIGHT));
    private const float WIDTH = 1280, HEIGHT = 720, HALF = 0.5f, TOP = 88, BOTTOM = 656;
    private const float ACTIVE = 0.42f, REST = (FULL_WIDTH_RATIO - ACTIVE) * HALF, SPEED = 8, GAP = 4;
    private const float SLIDE_DURATION = .36f, SLIDE_START = 0;
    private const string SAVES = "user://slots", ERROR = "Save unavailable. Check the file and try again.";
    internal const string LEFT = "ui_left", RIGHT = "ui_right", ACCEPT = "ui_accept", BACK = "ui_cancel";
    private static readonly Title[] TITLES = Enum.GetValues<Title>();
    private static readonly int[] SLOTS = Enumerable.Range(0, Session.SLOTS).ToArray();
    private readonly Panorama[] _panels = new Panorama[TITLES.Length];
    private readonly float[] _widths = Enumerable.Repeat(WIDTH / TITLES.Length, TITLES.Length).ToArray();
    private readonly Rect2[] _slideFrom = new Rect2[TITLES.Length];
    private float _slideTime;
    private readonly string[] _previews = new string[Session.SLOTS];
    private readonly bool[] _used = new bool[Session.SLOTS];
    private Page? _lastPage;
    private Library _library = null!;
    private GameAudio? _audio;
    private bool _dashing;
    private string? _error;
    private bool _jump;
    private bool _toggle;
    private StageView? _stage;
    private static string StageDirectory => ProjectSettings.GlobalizePath(STAGES_PATH);
    private static bool Media => !OS.GetCmdlineUserArgs().Contains(NO_MEDIA);
    private static bool Dash => Input.IsKeyPressed(Key.Shift) || Input.IsJoyButtonPressed(PRIMARY_CONTROLLER, JoyButton.X);
    private float _time;
    private Session State => _library.Current;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        GetTree().AutoAcceptQuit = false;
        _library = new Library(new Saves(ProjectSettings.GlobalizePath(_SaveDirectory())),
            title => Media ? StageReader.Read(StageDirectory, title) : Course.Practice());
        _library.Changed += _Changed;
        if (Media)
            _audio = new GameAudio(this);

        Array.ForEach(TITLES, _CreatePanel);
        AddChild(_minimap);
        _Changed(State);
        const float INITIAL_DELTA = 0;
        _Layout(INITIAL_DELTA);
        _Smoke();
    }

    private void _CreatePanel(Title title)
    {
        var panel = new Panorama(title);
        _panels[(int)title] = panel;
        AddChild(panel.Surface);
        panel.Start(!Media);
    }

    private void _Changed(Session session)
    {
        if (_lastPage != session.Page || session.Page == Page.Library)
            _audio?.Display(session);

        if (_lastPage == Page.Playing && session.Page == Page.Outro)
            _audio?.Play(Sound.Clear);

        _minimap.Display(_library.Track, session);
        if (_lastPage == Page.Playing && session.Page is Page.Playing or Page.Outro)
            _stage?.AdvanceCamera(session.Run);

        if (_lastPage == session.Page)
            return;

        _BeginSlide(session.Page);
        _lastPage = session.Page;
        _error = null;
        if (session.Page == Page.Slots)
            Array.ForEach(SLOTS, _Preview);

        _ChangeScene();
        if (_film == null && State.Page is Page.Movie or Page.Chase or Page.Encounter)
        {
            _library.Accept();
            return;
        }

        _LoadStage();
        Array.ForEach(_panels, panel => panel.Display(session));
        QueueRedraw();
    }

    private void _LoadStage()
    {
        _dashing = false;
        _toggle = false;
        _jump = false;
        if (State.Page is not (Page.Playing or Page.Chase or Page.Encounter or Page.Outro or Page.Results))
        {
            _stage?.Close();
            _stage = null;
            return;
        }

        if (_stage != null || !Media || !File.Exists(Path.Combine(StageDirectory, State.Game + StageReader.EXTENSION)))
            return;

        _stage = new StageView(this, _library.Track, State.Game, StageDirectory);
        _stage.AdvanceCamera(State.Run);
        _stage.Display(State.Run, false);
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
        _stage?.Display(State.Run, Dash);
        _time += (float)delta;
        _Layout((float)delta);
        QueueRedraw();
    }

    private void _BeginSlide(Page page)
    {
        _slideTime = SLIDE_DURATION;
        if ((_lastPage, page) is not ((Page.Library, Page.Start) or (Page.Start, Page.Library)))
            return;

        Array.ForEach(_panels, panel => _slideFrom[(int)panel.Game] = panel.Surface.GetRect());
        _slideTime = SLIDE_START;
    }

    private Rect2 _PanelArea(Title title, Rect2 card, float slide)
    {
        const float COLLAPSED = 0;
        var target = card;
        if (State.Page != Page.Library)
        {
            var edge = title < State.Game ? SCREEN_LEFT : WIDTH;
            target = title == State.Game ? SCREEN : new Rect2(edge, SCREEN_TOP, COLLAPSED, HEIGHT);
        }

        if (_slideTime >= SLIDE_DURATION)
            return target;

        var from = _slideFrom[(int)title];
        return new Rect2(from.Position.Lerp(target.Position, slide), from.Size.Lerp(target.Size, slide));
    }

    private void _Layout(float delta)
    {
        const float OPENING = 0.6f;
        const float HOLD = 0, FULL_BLEND = 1, NO_DIVIDER = 0;
        var x = SCREEN_LEFT;
        _slideTime = Mathf.Min(_slideTime + delta, SLIDE_DURATION);
        var slide = Mathf.SmoothStep(SLIDE_START, SLIDE_DURATION, _slideTime);
        var blend = _time < OPENING ? HOLD : FULL_BLEND - Mathf.Exp(-SPEED * delta);
        Array.ForEach(TITLES, title =>
        {
            var index = (int)title;
            var target = WIDTH * (title == State.Game ? ACTIVE : REST);
            var w = State.Page == Page.Library ? Mathf.Lerp(_widths[index], target, blend) : target;
            _widths[index] = w;
            var divider = index == TITLES.Length - 1 ? NO_DIVIDER : GAP;
            var area = _PanelArea(title, new Rect2(x, SCREEN_TOP, w - divider, HEIGHT), slide);
            _panels[index].Layout(area, _stage == null && area.Size.X > 0, State.Page);
            _panels[index].Advance(delta);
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
            const string DOWN = "ui_down", UP = "ui_up";
            var horizontal = Input.GetAxis(LEFT, RIGHT);
            var forward = _library.Track.AllowsLateralMovement ? Input.GetAxis(DOWN, UP) : horizontal;
            var before = State.Run;
            var dash = Dash;
            _library.Tick(new Controls(forward, _jump, dash, _toggle, horizontal));
            if (_audio != null)
                ActionSounds.Play(_library.Track, before, State.Run, dash && !_dashing, _audio.Play);

            _dashing = dash && State.Page == Page.Playing;
            _toggle = false;
        }
        catch (Exception error) when (_IsStorageError(error))
        {
            _error = ERROR;
            GD.PushError(error.Message);
        }
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (State is { Page: Page.Playing, Game: Title.FireAndIce } && input is
            InputEventKey { Pressed: true, Echo: false, Keycode: Key.X }
            or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Y })
        {
            _toggle = true;
            return;
        }

        if (input.IsActionPressed(BACK))
        {
            if (State.Page == Page.Library)
                _Quit();
            else
                _Try(_library.Back, Sound.Back);

            return;
        }

        if (input is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Y }
            or InputEventJoypadButton { Pressed: true, ButtonIndex: JoyButton.Y })
        {
            _Try(_library.RequestDelete, Sound.Select);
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
            _Try(() => _library.Move(PREVIOUS_OPTION), Sound.Move);
        else if (input.IsActionPressed(RIGHT))
            _Try(() => _library.Move(NEXT_OPTION), Sound.Move);
    }

    private void _Accept()
    {
        if (State.Page == Page.Playing)
        {
            _jump = true;
            return;
        }

        _Try(_library.Accept, State.Page is Page.Slots or Page.ConfirmDelete ? Sound.Confirm : Sound.Select);
    }

    private void _Click(InputEventMouseButton click)
    {
        if (click.ButtonIndex == MouseButton.Right)
        {
            _Try(_library.Back, Sound.Back);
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
        if (index < 0)
            return;

        var current = carousel ? (int)State.Game : State.Slot;
        var count = carousel ? TITLES.Length : SLOTS.Length;
        if (index != current)
            _library.Move((index + count - current) % count == NEXT_OPTION ? NEXT_OPTION : PREVIOUS_OPTION);

        _Accept();
    }

    private static bool _IsStorageError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException;

    private void _Try(Action action, Sound? sound = null)
    {
        try
        {
            var before = State;
            action();
            if (sound.HasValue && State != before)
                _audio?.Play(sound.Value);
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
            _Quit();
        });
    }

    private async void _Quit(int code = 0)
    {
        const double AUDIO_DRAIN = .08;
        var tree = GetTree();
        if (_audio != null)
        {
            _audio.Stop();
            ProcessMode = ProcessModeEnum.Disabled;
            await ToSignal(tree.CreateTimer(AUDIO_DRAIN), SceneTreeTimer.SignalName.Timeout);
        }

        tree.Quit(code);
    }
}
