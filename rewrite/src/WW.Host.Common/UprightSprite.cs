using System.Numerics;

namespace WW.Host.Common;

/// <summary>
/// A y-locked sprite (<c>MeshSprite.YLocked</c>: the first part of a tree's, a plant's, a sconce's model) turns about the vertical only: an upright square whose right
/// lies level and across the line from the object's place to the eye, its up the world's up. Looking down on a tree its pictures stay upright, where a
/// camera-facing sprite would lean back with the view. The GPU's world shader (world.hlsl, VSMain) builds the same square.
/// </summary>
// orig: Part_DrawSpriteLocY_ (model.c); the line from the object's place (+0x08) to the camera, unit; the right (-z, 0, x) of it made unit is the
// picture's left (its texel 0 there), the half height along the world's y; corners built in world space, then moved by the pull and taken to the camera
internal static class UprightSprite
{
    /// <summary>
    /// The square's right in world space for an object at <paramref name="place"/> seen from <paramref name="eye"/>; <paramref name="fallback"/> (the camera's
    /// right) when the eye stands straight over or under the place.
    /// </summary>
    public static Vector3 Right(Vector3 place, Vector3 eye, Vector3 fallback)
    {
        var (dx, dz) = (place.X - eye.X, place.Z - eye.Z);
        var length = MathF.Sqrt((dx * dx) + (dz * dz));
        return length < 1e-3f ? fallback : new Vector3(dz / length, 0f, -dx / length);
    }
}
