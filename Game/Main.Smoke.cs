using Boom.Core;
using Godot;

namespace Boom;

public partial class Main
{
    private const string SMOKE = "--smoke", TEMP = "user://smoke/";
    private static string _SaveDirectory() => OS.GetCmdlineUserArgs().Contains(SMOKE)
        ? TEMP + Guid.NewGuid()
        : SAVES;

    private async void _Smoke()
    {
        const string PASS = "Passed library, start, slots, suspend and resume for all titles.";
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
        _Press(ACCEPT);
        if (State.Game != title || State.Page != Page.Start)
            throw new InvalidOperationException("Game selection failed.");

        _Press(ACCEPT);
        _Press(RIGHT);
        _Press(ACCEPT);
        _Press(ACCEPT);
        _Press(ACCEPT);
        _Press(ACCEPT);
        _library.Tick(STEP, true);
        var playing = State;
        if (playing.Page != Page.Playing || playing.Slot != STEP || playing.Run.Height <= FIRST)
            throw new InvalidOperationException("Save selection failed.");

        _Press(BACK);
        _Press(ACCEPT);
        _Press(ACCEPT);
        _Press(ACCEPT);
        if (State != playing)
            throw new InvalidOperationException("Did not resume at the saved position.");

        _Press(BACK);
        _Press(RIGHT);
    }

    private void _Press(string action)
    {
        using var input = new InputEventAction { Action = action, Pressed = true };
        _UnhandledInput(input);
    }
}
