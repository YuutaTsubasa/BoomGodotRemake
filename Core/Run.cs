namespace Boom.Core;

[method: System.Text.Json.Serialization.JsonConstructor]
public readonly record struct Run(float X, float Height, float Velocity, int Rings, Page Phase = Page.Movie, bool Cleared = false,
    int Ticks = Run.ZERO, float Checkpoint = Run.ZERO, int Guard = Run.ZERO, int Jumps = Run.ZERO, bool Fire = false,
    string Collected = Run.EMPTY, int Shards = Run.ZERO, float Lane = Run.ZERO, int Best = Run.ZERO, bool FacingLeft = false, int Boost = Run.ZERO, float? FootY = null)
{
    public const string EMPTY = ",";
    public const int ZERO = 0, MAX_HEIGHT = 100;
    private const int MAX_LENGTH = 20000, MAX_ITEMS = 5000, LIMIT = 100, MAX_JUMPS = 2;
    private const int SIDE = 5, MAX_LEDGER = 50000, MAX_TIME = 2000000000;
    public static readonly Run NEW = new(ZERO, ZERO, ZERO, ZERO);

    private bool _Vertical => Height is >= ZERO and <= MAX_HEIGHT && Velocity is >= -LIMIT and <= LIMIT
        && (FootY == null || FootY is >= -MAX_LENGTH and <= MAX_LENGTH);

    public bool Valid => Phase is >= Page.Map and <= Page.Encounter && X is >= -MAX_LENGTH and <= MAX_LENGTH
        && _Vertical
        && Rings is >= ZERO and <= MAX_ITEMS && Checkpoint is >= ZERO and <= MAX_LENGTH
        && Ticks is >= ZERO and <= MAX_TIME && Best is >= ZERO and <= MAX_TIME
        && Boost is >= ZERO and <= Course.FPS
        && Guard is >= ZERO and <= LIMIT && Jumps is >= ZERO and <= MAX_JUMPS
        && Shards is >= ZERO and <= MAX_ITEMS && Lane is >= -SIDE and <= SIDE
        && Collected is { Length: > ZERO and <= MAX_LEDGER };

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
