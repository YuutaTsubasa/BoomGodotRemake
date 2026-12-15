using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const int TEST_SLOT = 1;
    private const float FORWARD_INPUT = 1;
    private const string SMOKE = "--smoke", TEMP = "user://smoke/", TRIAL = "--trial";
    private static string _SaveDirectory() => OS.GetCmdlineUserArgs().Any(arg => arg is SMOKE or TRIAL)
        ? TEMP + Guid.NewGuid()
        : _UserSlots();

    private static string _UserSlots()
    {
        const string PRACTICE = "user://practice";
        return Media ? SAVES : PRACTICE;
    }

    private async void _Smoke()
    {
        const string PASS = "Passed library, map, suspend, resume, clear and replay map for all titles.";
        const int FAILURE = 1;
        const double WAIT = 0.25;
        if (!OS.GetCmdlineUserArgs().Contains(SMOKE))
            return;

        try
        {
            await ToSignal(GetTree().CreateTimer(WAIT), SceneTreeTimer.SignalName.Timeout);
            Array.ForEach(TITLES, _Exercise);
            GD.Print(PASS);
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(FAILURE);
        }
    }

    private void _Exercise(Title title)
    {
        _CheckPanelTransition(title);
        _Press(ACCEPT);
        if (State.Game != title || State.Page != Page.Start)
            throw new InvalidOperationException("Game selection failed.");

        _Press(ACCEPT);
        _Press(RIGHT);
        _Press(ACCEPT);
        if (State.Page == Page.Movie)
            _Press(ACCEPT);

        if (State.Page != Page.Playing || !_minimap.Visible)
            throw new InvalidOperationException("New files should enter gameplay immediately after the intro.");

        if (title == Title.ShatteredCrystal && _stage != null)
            _CheckCoastDevices();

        _library.Tick(FORWARD_INPUT, true);
        var playing = State;
        if (playing.Page != Page.Playing || playing.Slot != TEST_SLOT || playing.Run.Height <= 0)
            throw new InvalidOperationException("Save selection failed.");

        _Press(BACK);
        _Press(ACCEPT);
        _Press(ACCEPT);
        _Press(ACCEPT);
        if (State != playing || !_minimap.Visible)
            throw new InvalidOperationException("Did not resume at the saved position.");

        _Finish();
        _Press(BACK);
        _Press(RIGHT);
    }

    private void _CheckPanelTransition(Title title)
    {
        const float STEP = .12f, SETTLE = 1;
        var panel = _panels[(int)title].Surface;
        _Press(LEFT);
        _Layout(SETTLE);
        var initial = panel.Size.X;
        using var click = new InputEventMouseButton
        {
            ButtonIndex = MouseButton.Left, Pressed = true, Position = panel.GetRect().GetCenter()
        };
        GetViewport().PushInput(click, true);
        _Layout(STEP);
        var opening = panel.Size.X;
        if (State.Page != Page.Start || opening <= initial || opening >= WIDTH || _panels.Any(p => !p.Surface.Visible))
            throw new InvalidOperationException("Library panels should animate into the start screen.");

        _Layout(SETTLE);
        if (panel.GetRect() != SCREEN || _panels.Any(p => p.Surface.Visible != (p.Game == title)))
            throw new InvalidOperationException("Only the selected title should fill the screen.");

        click.ButtonIndex = MouseButton.Right;
        click.Position = panel.GetRect().GetCenter();
        GetViewport().PushInput(click, true);
        _Layout(STEP);
        var closing = panel.Size.X;
        if (State.Page != Page.Library || closing <= initial || closing >= WIDTH || _panels.Any(p => !p.Surface.Visible))
            throw new InvalidOperationException("Returning should animate back to three panels.");

        _Press(ACCEPT);
        _Layout(STEP);
        if (panel.Size.X <= closing || panel.Size.X >= WIDTH)
            throw new InvalidOperationException("Reopening should reverse the current transition.");

        _Press(BACK);
        _Layout(SETTLE);
        if (panel.Size.X <= initial || panel.Size.X >= closing || _panels.Any(p => !p.Surface.Visible))
            throw new InvalidOperationException("The clicked title should remain highlighted in the library.");
    }

    private void _CheckCoastDevices()
    {
        const string ANCHORS = "INST_BungeeAnchor*", FANS = "INST_TailsFan*", MESH = "MeshInstance3D", ALL = "*";
        const float MIN_HEIGHT = .5f, LANE_DEPTH = 2;
        var scene = GetViewport().GetCamera3D().GetParent();
        Array.ForEach(new[] { ANCHORS, FANS }, pattern =>
        {
            var devices = scene.FindChildren(pattern, MESH, true, false).OfType<MeshInstance3D>()
                .Where(node => Math.Abs(node.GlobalPosition.Z) < LANE_DEPTH).ToArray();
            if (devices.Length == 0)
                throw new InvalidOperationException($"Missing SC devices matching {pattern}.");

            Array.ForEach(devices, device =>
            {
                var parts = device.FindChildren(ALL, MESH, true, false).OfType<MeshInstance3D>().Prepend(device);
                if (!parts.Any(part => part.Mesh != null && part.IsVisibleInTree() &&
                    (part.GlobalTransform * part.GetAabb()).Size.Y >= MIN_HEIGHT))
                    throw new InvalidOperationException($"No visible side profile for {device.Name}.");
            });
        });
    }

    private void _Finish()
    {
        const int INTERVAL = 54, LIMIT = 30000;
        Array.ForEach(Enumerable.Range(0, LIMIT).ToArray(), tick =>
        {
            if (State.Page is Page.Chase or Page.Encounter)
                _Press(ACCEPT);

            if (State.Page != Page.Playing)
                return;

            _library.Tick(new Controls(FORWARD_INPUT, tick % INTERVAL == 0, true, _library.Track.Blocked(State.Run)));
        });
        if (State.Page != Page.Outro || !State.Run.Cleared)
            throw new InvalidOperationException("Could not clear the route.");

        const string LOG = "{0} cleared after {1} ticks, {2} rings.";
        GD.Print(string.Format(LOG, State.Game, State.Run.Ticks, State.Run.Rings));
        _Press(ACCEPT);
        _Press(ACCEPT);
        _Press(BACK);
        _Press(ACCEPT);
        _Press(ACCEPT);
        _Press(ACCEPT);
        if (State.Page != Page.Map || !State.Run.Cleared || _minimap.Visible)
            throw new InvalidOperationException("Cleared save was not restored.");
    }

    private void _Press(string action)
    {
        using var input = new InputEventAction { Action = action, Pressed = true };
        _UnhandledInput(input);
    }
}
