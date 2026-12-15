namespace Boom.Core;

[method: System.Text.Json.Serialization.JsonConstructor]
public readonly record struct Run(float X, float Height, float Velocity, int Rings, Page Phase = Page.Movie, bool Cleared = false,
    int Ticks = 0, float Checkpoint = 0, int Guard = 0, int Jumps = 0, bool Fire = false,
    string Collected = Run.EMPTY, int Shards = 0, float Lane = 0, int Best = 0, bool FacingLeft = false, int Boost = 0, float? FootY = null)
{
    public const string EMPTY = ",";
    public const int MAX_HEIGHT = 100, MAX_JUMPS = 2;
    internal const int NO_JUMPS = 0, FIRST_JUMP = 1, NO_RINGS = 0, TIMER_EXPIRED = 0;
    internal const float START_DISTANCE = 0, GROUND_HEIGHT = 0, STATIONARY = 0, CENTER_LANE = 0;
    private const int MAX_LENGTH = 20000, MAX_ITEMS = 5000, MAX_VERTICAL_SPEED = 100, MAX_GUARD_TICKS = 100;
    private const int MAX_LANE_OFFSET = 5, MAX_LEDGER = 50000, MAX_TIME = 2000000000;
    public static readonly Run NEW = new(START_DISTANCE, GROUND_HEIGHT, STATIONARY, NO_RINGS);

    private bool _Vertical => Height is >= 0 and <= MAX_HEIGHT && Velocity is >= -MAX_VERTICAL_SPEED and <= MAX_VERTICAL_SPEED
        && (FootY == null || FootY is >= -MAX_LENGTH and <= MAX_LENGTH);

    public bool Valid => Phase is >= Page.Map and <= Page.Encounter && X is >= -MAX_LENGTH and <= MAX_LENGTH
        && _Vertical
        && Rings is >= 0 and <= MAX_ITEMS && Checkpoint is >= 0 and <= MAX_LENGTH
        && Ticks is >= 0 and <= MAX_TIME && Best is >= 0 and <= MAX_TIME
        && Boost is >= 0 and <= Course.FPS
        && Guard is >= 0 and <= MAX_GUARD_TICKS && Jumps is >= 0 and <= MAX_JUMPS
        && Shards is >= 0 and <= MAX_ITEMS && Lane is >= -MAX_LANE_OFFSET and <= MAX_LANE_OFFSET
        && Collected is { Length: > 0 and <= MAX_LEDGER };

    public bool Taken(int index) => Collected.Contains(_Token(index), StringComparison.Ordinal);

    public Run Take(int index)
    {
        const string SEPARATOR = ",";
        return this with { Collected = Collected + index + SEPARATOR };
    }

    private static string _Token(int index)
    {
        const string PATTERN = ",{0},";
        return string.Format(PATTERN, index);
    }
}
