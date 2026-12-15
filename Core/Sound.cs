namespace Boom.Core;

public enum Sound
{
    Theme, Move, Select, Back, Confirm, Jump, DoubleJump, Land, Step, Dash, Spring, Boost,
    Ring, Loss, Hurt, Enemy, Crystal, Crate, Ice, Mist, FireMode, IceMode, Checkpoint, Clear
}

public static class ActionSounds
{
    public static void Play(Course track, Run before, Run after, bool dashStarted, Action<Sound> play)
    {
        if (after.Guard > before.Guard)
            play(after.Rings < before.Rings ? Sound.Loss : Sound.Hurt);
        else
            _Movement(track, before, after, dashStarted, play);

        if (after.Fire != before.Fire)
            play(after.Fire ? Sound.FireMode : Sound.IceMode);

        if (after.Checkpoint > before.Checkpoint && after.Phase == Page.Playing)
            play(Sound.Checkpoint);

        if (after.Collected.Length <= before.Collected.Length)
            return;

        _Pickups(track, after.Collected[before.Collected.Length..], play);
    }

    private static void _Movement(Course track, Run before, Run after, bool dashStarted, Action<Sound> play)
    {
        const int STEP_INTERVAL = 12;
        if (dashStarted)
            play(Sound.Dash);

        if (after.Velocity == Course.SPRING_VELOCITY)
            play(Sound.Spring);
        else if (after.Jumps > before.Jumps && after.Velocity > 0)
            play(after.Jumps == Run.MAX_JUMPS ? Sound.DoubleJump : Sound.Jump);
        else if (before.Height > 0 && after.Height == 0 && after.Phase == Page.Playing)
            play(Sound.Land);
        else if (track.AllowsLateralMovement && after.Height == 0 && after.Ticks % STEP_INTERVAL == 0 &&
            (after.X != before.X || after.Lane != before.Lane))
            play(Sound.Step);
    }

    private static void _Pickups(Course track, string added, Action<Sound> play)
    {
        const char SEPARATOR = ',';
        var kinds = added.Split(SEPARATOR, StringSplitOptions.RemoveEmptyEntries)
            .Select(id => track.Objects[int.Parse(id)].Kind).Distinct().ToArray();
        Array.ForEach(kinds, kind =>
        {
            Sound? sound = kind switch
            {
                Item.Ring => Sound.Ring,
                Item.Crystal => Sound.Crystal,
                Item.Crate => Sound.Crate,
                Item.Enemy => Sound.Enemy,
                Item.Ice => Sound.Ice,
                Item.Mist => Sound.Mist,
                Item.Boost => Sound.Boost,
                _ => null
            };
            if (sound.HasValue)
                play(sound.Value);
        });
    }
}
