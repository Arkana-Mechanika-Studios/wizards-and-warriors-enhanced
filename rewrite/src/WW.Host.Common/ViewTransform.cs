using WW.HostApi;

namespace WW.Host.Common;

/// <summary>Where the viewer is and how it projects: world points become camera space (x right, y up, z forward) and then pixels.</summary>
/// <param name="Eye">Eye position.</param>
/// <param name="Axes">Camera rotation: a world offset times this matrix (row vector) gives camera-space coordinates.</param>
/// <param name="FocalLength">Pixels from the eye to the picture plane.</param>
/// <param name="CenterX">Pixel column of the view axis.</param>
/// <param name="CenterY">Pixel row of the view axis.</param>
// orig: D6ProcessSpoke_ (d6spoke.c) draw half reads gCamera (orient, zoom)
// the projection here is the textbook one (UNCERTAIN: the original's exact zoom use)
public readonly record struct ViewTransform(SceneVec3 Eye, SceneMatrix Axes, float FocalLength, float CenterX, float CenterY)
{
    /// <summary>Nearest distance drawn, in world units.</summary>
    public const float NearPlane = 64f;

    /// <summary>The view for a camera and picture size: the zoom factor 2 is a 90 degree view across the picture width.</summary>
    public static ViewTransform For(SceneCamera camera, int width, int height) =>
        new(camera.Position, camera.ViewMatrix, camera.Zoom * width / 4f, width / 2f, height / 2f);

    /// <summary>The camera-space position of a world point.</summary>
    public (float X, float Y, float Z) ToCamera(float x, float y, float z)
    {
        float dx = x - Eye.X, dy = y - Eye.Y, dz = z - Eye.Z;
        return (
            (dx * Axes.M11) + (dy * Axes.M21) + (dz * Axes.M31),
            (dx * Axes.M12) + (dy * Axes.M22) + (dz * Axes.M32),
            (dx * Axes.M13) + (dy * Axes.M23) + (dz * Axes.M33));
    }
}
