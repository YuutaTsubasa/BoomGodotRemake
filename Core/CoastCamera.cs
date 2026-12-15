using System.Numerics;

namespace Boom.Core;

public readonly record struct CoastCamera(Vector3 Feet, Vector3 Anchor, float LookAhead, int DirectionTicks)
{
    private const float LEAD = 4.5f, REBASE_DISTANCE = 24, HORIZONTAL_RESPONSE = .2f, MAX_DRIFT = 2;
    private const float RISE_ROOM = 4.8f, FALL_ROOM = 2.4f, GROUND_RESPONSE = .12f, GROUND_TOLERANCE = .1f;
    private const float TURN_RESPONSE = .09f;
    private const int TURN_DELAY = 5;

    public static CoastCamera Start(Vector3 feet, bool facingLeft) =>
        new(feet, feet, facingLeft ? -LEAD : LEAD, facingLeft ? -TURN_DELAY : TURN_DELAY);

    public CoastCamera Step(Vector3 feet, bool airborne, bool facingLeft)
    {
        if (_Rebased(feet))
            return Start(feet, facingLeft);

        var direction = facingLeft ? Math.Max(DirectionTicks - 1, -TURN_DELAY) : Math.Min(DirectionTicks + 1, TURN_DELAY);
        var target = direction switch
        {
            TURN_DELAY => LEAD,
            -TURN_DELAY => -LEAD,
            _ => LookAhead
        };
        var horizontal = float.Lerp(Anchor.X, feet.X, HORIZONTAL_RESPONSE);
        var vertical = airborne || Math.Abs(feet.Y - Anchor.Y) <= GROUND_TOLERANCE
            ? Anchor.Y : float.Lerp(Anchor.Y, feet.Y, GROUND_RESPONSE);
        var anchor = new Vector3(Math.Clamp(horizontal, feet.X - MAX_DRIFT, feet.X + MAX_DRIFT),
            Math.Clamp(vertical, feet.Y - RISE_ROOM, feet.Y + FALL_ROOM), feet.Z);
        return new(feet, anchor, float.Lerp(LookAhead, target, TURN_RESPONSE), direction);
    }

    public CoastCamera Interpolate(CoastCamera next, float fraction) => _Rebased(next.Feet) ? next : next with
    {
        Feet = Vector3.Lerp(Feet, next.Feet, fraction),
        Anchor = Vector3.Lerp(Anchor, next.Anchor, fraction),
        LookAhead = float.Lerp(LookAhead, next.LookAhead, fraction)
    };

    private bool _Rebased(Vector3 feet) => Vector3.DistanceSquared(feet, Feet) > REBASE_DISTANCE * REBASE_DISTANCE;
}
