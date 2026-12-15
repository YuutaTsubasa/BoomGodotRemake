namespace Boom.Core;

public readonly record struct DeviceMotion(float Rotation, float Pulse)
{
    public const string PIVOT = "DevicePivot", DIRECTORY = "Devices", ANCHOR = "Anchor.glb", FAN = "Fan.glb";
    private const int TICKS_PER_TURN = 75, TICKS_PER_PULSE = 100;
    private const float REST_SCALE = 1, AMPLITUDE = .08f;

    public static DeviceMotion Sample(int ticks, float fraction)
    {
        float Phase(int period) => (ticks % period + fraction) * (MathF.Tau / period);
        return new(Phase(TICKS_PER_TURN), REST_SCALE + AMPLITUDE * MathF.Sin(Phase(TICKS_PER_PULSE)));
    }
}
