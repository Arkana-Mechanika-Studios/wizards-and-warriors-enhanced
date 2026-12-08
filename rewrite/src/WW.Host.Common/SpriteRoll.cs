using System.Numerics;

namespace WW.Host.Common;

/// <summary>
/// The turn a camera-facing sprite takes against the camera's lean (its roll): the square is built upright on the screen and turned by the camera's roll, so it
/// stays upright in the world while the view leans.
/// </summary>
// orig: Part_DrawSprite_ (model.c): the square's four corners go through Vec2_MulMat2_ with the matrix of the camera's angle[2] (gCos, gSin of its
// whole steps) before the transformed vertex is added
internal static class SpriteRoll
{
    /// <summary>
    /// The sine and cosine of the roll, from where the world's up falls in the camera's own x and y (the camera's right and up axes' height): a view that does not
    /// lean gives (0, 1); one looking straight up or down has no lean to read and gives the same.
    /// </summary>
    public static (float Sin, float Cos) Of(float rightHeight, float upHeight)
    {
        var length = MathF.Sqrt((rightHeight * rightHeight) + (upHeight * upHeight));
        return length < 1e-4f ? (0f, 1f) : (rightHeight / length, upHeight / length);
    }

    /// <summary>The camera's right and up turned by the roll: where a sprite's x and y go in the world.</summary>
    public static (Vector3 Right, Vector3 Up) Axes(Vector3 right, Vector3 up)
    {
        var (sin, cos) = Of(right.Y, up.Y);
        return ((cos * right) - (sin * up), (sin * right) + (cos * up));
    }
}
