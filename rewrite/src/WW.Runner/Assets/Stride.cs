using System.Collections.Immutable;
using System.Numerics;

namespace WW.Runner.Assets;

// new: an in-place step. Distances are fractions of waist height. A positive pitch lifts the toe.
internal readonly record struct Stride(float Travel, float Lift, float Pitch, float Knee, float Bend)
{
    // Keys every two frames. The legs pass at the start of the clip. Touch down when
    // the opposite hand swings forward, then push off and recover. Pitch is in radians.
    private static readonly ImmutableArray<Stride> Walk =
    [
        new(-0.18f, 0.075f, -0.83f, 0.12f, 0.12f), new(0.13f, 0.065f, -0.24f, 0.18f, 0.10f),
        new(0.36f, 0.01f, 0.22f, 0.20f, 0.045f), new(0.29f, 0, 0.12f, 0.15f, 0.02f),
        new(0.14f, 0, 0, 0.07f, 0), new(0, 0, 0, 0, 0),
        new(-0.14f, 0, 0, -0.10f, 0), new(-0.29f, 0, 0, -0.20f, 0),
        new(-0.34f, 0, -0.28f, -0.16f, 0.01f), new(-0.38f, 0.015f, -0.87f, -0.04f, 0.045f)
    ];

    private static readonly ImmutableArray<Stride> Run =
    [
        new(-0.51f, 0.16f, -1.32f, -0.05f, 0.09f), new(-0.06f, 0.15f, -0.52f, 0.17f, 0.19f),
        new(0.39f, 0.20f, 0.24f, 0.27f, 0.19f), new(0.38f, 0.01f, 0.36f, 0.16f, 0.05f),
        new(-0.03f, 0, 0, 0, 0.02f), new(-0.44f, 0, -0.48f, -0.23f, 0.02f),
        new(-0.58f, 0.085f, -0.77f, -0.27f, 0.045f), new(-0.60f, 0.115f, -1.01f, -0.19f, 0.055f)
    ];

    internal static Stride At(bool running, int index)
    {
        var keys = running ? Run : Walk;
        var a = keys[index / 2 % keys.Length];
        if (index % 2 == 0)
        {
            return a;
        }
        var b = keys[(index / 2 + 1) % keys.Length];
        return new((a.Travel + b.Travel) / 2, (a.Lift + b.Lift) / 2, (a.Pitch + b.Pitch) / 2,
            (a.Knee + b.Knee) / 2, (a.Bend + b.Bend) / 2);
    }

    // Pivot around the sole, then place the lowest corner on the floor before adding lift.
    // The party model already rises and falls with its own movement track.
    internal Matrix4x4 Boot(Vector3[] sole, float rise)
    {
        var pivot = new Vector3(0, 0, sole.Average(v => v.Z));
        var tilt = Matrix4x4.CreateTranslation(-pivot) * Matrix4x4.CreateRotationX(-Pitch);
        var floor = sole.Min(v => Vector3.Transform(v, tilt).Y);
        var narrow = MathF.Min(MathF.Abs(sole.Average(v => v.X)) * 0.43f, sole.Min(v => MathF.Abs(v.X)) * 0.78f);
        return tilt * Matrix4x4.CreateTranslation(-MathF.CopySign(narrow, sole[0].X), 0.02f + Lift - rise - floor, Travel);
    }

    internal Vector3 Leg(Vector3 v, Matrix4x4 boot)
    {
        var foot = Vector3.Transform(v, boot);
        // The idle stance has the right knee slightly behind the left.
        var knee = v + new Vector3(boot.M41 * 0.75f, Bend, Knee + MathF.CopySign(0.065f, v.X));
        return Vector3.Lerp(foot, knee, Math.Clamp((v.Y - 0.15f) / 0.32f, 0, 1));
    }

    // Robes have a single skirt. Its sides follow each knee. Its centre covers both feet.
    internal static Vector3 Hem(Vector3 v, Stride right, Stride left, float rise)
    {
        var side = Math.Clamp(0.5f + v.X * 3, 0, 1);
        var lift = float.Lerp(left.Lift, right.Lift, side) + MathF.Max(0, -float.Lerp(left.Pitch, right.Pitch, side)) * 0.10f;
        var travel = float.Lerp(left.Travel, right.Travel, side);
        var middle = Math.Clamp(1 - MathF.Abs(v.X) * 7, 0, 1);
        var spread = v.Z > 0 ? MathF.Max(left.Travel, right.Travel) : MathF.Min(left.Travel, right.Travel);
        travel = float.Lerp(travel * 0.87f, spread * 0.54f, middle);
        var knee = float.Lerp(left.Knee, right.Knee, side);
        var bend = float.Lerp(left.Bend, right.Bend, side);
        var t = Math.Clamp(v.Y * 2, 0, 1);
        return v + new Vector3(0, float.Lerp(lift - rise, bend, t), float.Lerp(travel + v.X * 0.36f, knee + v.X * 0.21f, t));
    }
}
