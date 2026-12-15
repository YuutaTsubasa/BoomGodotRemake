using System.Numerics;
using System.Text.Json.Serialization;

namespace Boom.Core;

[method: JsonConstructor]
public readonly record struct Travel(float Time, float X, float Y, float Z)
{
    public Vector3 Position => new(X, Y, Z);
}

[method: JsonConstructor]
public readonly record struct Turn(float Time, float X, float Y, float Z, float W)
{
    public Quaternion Rotation => new(X, Y, Z, W);
}

[method: JsonConstructor]
public readonly record struct TitleShot(float Fov, Travel[] Path, Turn[] Keys)
{
    private const int FIRST = 0, STEP = 1;
    public float Duration => Path[^STEP].Time;

    public (Vector3 Position, Quaternion Rotation) Sample(float elapsed)
    {
        var time = elapsed % Duration;
        var right = Array.FindIndex(Path, key => key.Time >= time);
        var left = Math.Max(FIRST, right - STEP);
        var a = Path[left];
        var b = Path[right];
        var t = right == left ? FIRST : (time - a.Time) / (b.Time - a.Time);
        return (Vector3.Lerp(a.Position, b.Position, t), _Rotation(time));
    }

    private Quaternion _Rotation(float time)
    {
        var next = Array.FindIndex(Keys, key => key.Time > time);
        if (next < FIRST)
            return Keys[^STEP].Rotation;

        if (next == FIRST)
            return Keys[FIRST].Rotation;

        var a = Keys[next - STEP];
        var b = Keys[next];
        return Quaternion.Slerp(a.Rotation, b.Rotation, (time - a.Time) / (b.Time - a.Time));
    }
}
