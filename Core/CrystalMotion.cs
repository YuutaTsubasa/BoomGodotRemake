namespace Boom.Core;

public readonly record struct CrystalMotion(string Clip, bool Loop)
{
    private const int DOUBLE_JUMP_COUNT = 2;
    private const float GROUND_HEIGHT = 0, APEX_VELOCITY = 0;
    private const string IDLE = "Idle_A", RUN = "Run", DASH = "Sprint";
    private const string JUMP = "Jump", DOUBLE = "Jump_Double", FALL = "Jump_Fall_Loop";
    private const string LAND = "Jump_Land", LAND_RUN = "Land_Run", LAND_DASH = "Land_Sprint";

    public static CrystalMotion Rest => new(IDLE, true);

    public CrystalMotion Next(Run run, bool moving, bool dash, bool playing)
    {
        if (run.Phase is Page.Outro or Page.Results)
            return Rest;

        if (run.Height > GROUND_HEIGHT)
            return run.Velocity <= APEX_VELOCITY
                ? new(FALL, true)
                : new(run.Jumps >= DOUBLE_JUMP_COUNT ? DOUBLE : JUMP, false);

        return _Ground(moving, dash, playing);
    }

    private CrystalMotion _Ground(bool moving, bool dash, bool playing)
    {
        var (gait, landing) = (moving, dash) switch
        {
            (false, _) => (IDLE, LAND),
            (_, true) => (DASH, LAND_DASH),
            _ => (RUN, LAND_RUN)
        };
        if (Clip is JUMP or DOUBLE or FALL || Clip == landing && playing)
            return new(landing, false);

        return new(gait, true);
    }
}
