namespace Boom.Core;

[method: System.Text.Json.Serialization.JsonConstructor]
public readonly record struct Run(float X, float Height, float Velocity, int Rings, Page Phase = Page.Map, bool Cleared = false)
{
    public const int TOTAL = 12, INTERVAL = 150, END = (TOTAL + 1) * INTERVAL;
    private const float FLOOR = 0, SPEED = 5, JUMP = 14, GRAVITY = 0.6f, CEILING = 200;
    private const int NONE = 0, NEXT = 1;
    public static readonly Run NEW = new(FLOOR, FLOOR, FLOOR, NONE);

    public bool Valid => Phase is >= Page.Map and <= Page.Results && X is >= FLOOR and <= END && Height is >= FLOOR and <= CEILING
        && Velocity is >= -JUMP and <= JUMP && Rings is >= NONE and <= TOTAL;

    public Run Step(float axis, bool jump)
    {
        var x = Math.Clamp(X + Math.Clamp(axis, -NEXT, NEXT) * SPEED, FLOOR, END);
        var speed = jump && Height == FLOOR ? JUMP : Velocity - GRAVITY;
        var height = Math.Max(FLOOR, Height + speed);
        var collected = Math.Max(Rings, Math.Min(TOTAL, (int)x / INTERVAL));
        return this with { X = x, Height = height, Velocity = height == FLOOR ? FLOOR : speed, Rings = collected };
    }
}
