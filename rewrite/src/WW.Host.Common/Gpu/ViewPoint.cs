using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common.Gpu;

/// <summary>
/// Where a picture is seen from and how it projects. The field of view keeps the original's 90 degrees across a 4:3 picture at zoom 2 (the software
/// renderer's <see cref="ViewTransform"/>) and widens with a wider picture, its height fixed (so a widescreen sees more at the sides, never less above and below).
/// Depth is reversed and without a far plane: 1 at the near plane, towards 0 at infinity.
/// </summary>
/// <param name="Eye">The eye in world units.</param>
/// <param name="Axes">The view rotation: camera space = (world - eye) * Axes, x right, y up, z forward (the scene's camera matrix).</param>
/// <param name="Zoom">The focal factor: 2 is 90 degrees across a 4:3 picture.</param>
// new: no original counterpart; the hardware projection of our own renderer
internal readonly record struct ViewPoint(Vector3 Eye, SceneMatrix Axes, float Zoom)
{
    public WalkDestination? Destination { get; init; }

    /// <summary>The local character to reveal for this picture only.</summary>
    public FollowSubject? Subject { get; init; }

    /// <summary>The nearest distance drawn, in world units.</summary>
    public const float Near = 32f;

    private const float FourByThree = 4f / 3f;

    /// <summary>The view of the scene's camera.</summary>
    // orig: Camera_Init_, Camera_Rotate_ (camera.c); our renderer's own eye and orientation
    public static ViewPoint Of(SceneCamera camera) => new(new Vector3(camera.Position.X, camera.Position.Y, camera.Position.Z), camera.ViewMatrix, camera.Zoom);

    /// <summary>The camera's right in world space.</summary>
    public Vector3 Right => new(Axes.M11, Axes.M21, Axes.M31);

    /// <summary>The camera's up in world space.</summary>
    public Vector3 Up => new(Axes.M12, Axes.M22, Axes.M32);

    /// <summary>A sprite's x in world space: the camera's right turned against its lean, so that sprites stay upright in the world.</summary>
    // orig: Part_DrawSprite_ (model.c)
    public Vector3 SpriteRight => SpriteRoll.Axes(Right, Up).Right;

    /// <summary>A sprite's y in world space (see <see cref="SpriteRight"/>).</summary>
    // orig: Part_DrawSprite_ (model.c)
    public Vector3 SpriteUp => SpriteRoll.Axes(Right, Up).Up;

    /// <summary>The camera's forward in world space.</summary>
    public Vector3 Forward => new(Axes.M13, Axes.M23, Axes.M33);

    /// <summary>
    /// The tangents of half the view's width and height for a picture of this aspect (width / height): at 4:3 and zoom 2 both edges are 45 and 36.9 degrees out;
    /// a wider picture widens, a taller one grows taller, the 4:3 view always inside.
    /// </summary>
    public (float Across, float Up) HalfTangents(float aspect)
    {
        var across = 2f / Zoom;
        var up = across / FourByThree;
        return aspect >= FourByThree ? (up * aspect, up) : (across, across / aspect);
    }

    /// <summary>
    /// How far a far plane <paramref name="far"/> ahead reaches at the corners of a picture of this aspect: the distance all round the world is drawn to, so
    /// that nothing such a plane would show anywhere in the view is lost, whichever way the view looks.
    /// </summary>
    public float Reach(float far, float aspect)
    {
        var (across, up) = HalfTangents(aspect);
        return far * MathF.Sqrt(1 + (across * across) + (up * up));
    }

    /// <summary>World (row vector, w = 1) to clip space.</summary>
    // orig: Camera_ProjectVert3_jp_, Camera_ProjectVertD3D_ (camera.c); our renderer's own view and projection matrix
    // orig: Camera_ProjectVert_, Camera_ProjectVert3_ (camera.c); our renderer's own view and projection matrix
    // orig: Camera_TransformVert_ (camera.c); our renderer's own view and projection matrix
    public Matrix4x4 ViewProjection(float aspect)
    {
        var view = new Matrix4x4(
            Axes.M11, Axes.M12, Axes.M13, 0,
            Axes.M21, Axes.M22, Axes.M23, 0,
            Axes.M31, Axes.M32, Axes.M33, 0,
            0, 0, 0, 1);
        view.Translation = -Vector3.Transform(Eye, new Matrix4x4(Axes.M11, Axes.M12, Axes.M13, 0, Axes.M21, Axes.M22, Axes.M23, 0, Axes.M31, Axes.M32, Axes.M33, 0, 0, 0, 0, 1));
        var (across, up) = HalfTangents(aspect);
        // clip = (x / across, y / up, Near, z): depth = Near / z
        var projection = new Matrix4x4(
            1 / across, 0, 0, 0,
            0, 1 / up, 0, 0,
            0, 0, 0, 1,
            0, 0, Near, 0);
        return view * projection;
    }

    /// <summary>
    /// Clip space narrowed to one pixel of a picture (column <paramref name="x"/>, row <paramref name="y"/> from the top): appended to <see cref="ViewProjection"/> it
    /// makes that pixel the whole of a 1 x 1 target (the pick pass).
    /// </summary>
    public static Matrix4x4 PixelCrop(int x, int y, int width, int height)
    {
        var (left, right, bottom, top) = PixelWindow(x, y, width, height);
        float sx = 2 / (right - left), sy = 2 / (top - bottom);
        float cx = (left + right) / 2, cy = (bottom + top) / 2;
        return new Matrix4x4(
            sx, 0, 0, 0,
            0, sy, 0, 0,
            0, 0, 1, 0,
            -cx * sx, -cy * sy, 0, 1);
    }

    /// <summary>The part of normalised device space (x and y from -1 to 1, y up) one pixel covers.</summary>
    public static (float Left, float Right, float Bottom, float Top) PixelWindow(int x, int y, int width, int height) =>
        ((2f * x / width) - 1, (2f * (x + 1) / width) - 1, 1 - (2f * (y + 1) / height), 1 - (2f * y / height));

    /// <summary>
    /// Whether a sphere may show in the part of the view between the given device-space edges (the whole view by default) and at a depth nearer than
    /// <paramref name="farthest"/> (the far plane is a plane, as the original's frustum has it: SetUpFrustum_ puts it at gYonDist along the view).
    /// </summary>
    // orig: Camera_UpdateFrustum_ (camera.c); our renderer's own frustum tests
    public bool Sees(Vector3 centre, float radius, float aspect, float farthest, float left = -1, float right = 1, float bottom = -1, float top = 1)
    {
        var d = centre - Eye;
        var (x, y, z) = (Vector3.Dot(d, Right), Vector3.Dot(d, Up), Vector3.Dot(d, Forward));
        if (z > farthest + radius || z < Near - radius)
        {
            return false;
        }
        var (across, up) = HalfTangents(aspect);
        // a plane through the eye: x / across >= left * z, and so on; each normal made unit so the radius compares
        return Inside(1 / across, -left, x, z, radius) && Inside(-1 / across, right, x, z, radius)
            && Inside(1 / up, -bottom, y, z, radius) && Inside(-1 / up, top, y, z, radius);
    }

    /// <summary>
    /// The view turned about the world's vertical through the eye by <paramref name="turn"/> 1,024ths of a turn, the way the heading grows (the forward
    /// (sin, 0, cos) of the heading): a turning sweep's pictures (<c>--sweep</c>) and its tests.
    /// </summary>
    public ViewPoint Turned(float turn)
    {
        if (turn == 0f)
        {
            return this;
        }
        var (sin, cos) = MathF.SinCos(turn * MathF.Tau / 1024f);
        Vector3 Turn(Vector3 v) => new((v.X * cos) + (v.Z * sin), v.Y, (-v.X * sin) + (v.Z * cos));
        var (right, up, forward) = (Turn(Right), Turn(Up), Turn(Forward));
        return this with { Axes = new SceneMatrix(right.X, up.X, forward.X, right.Y, up.Y, forward.Y, right.Z, up.Z, forward.Z) };
    }

    /// <summary>
    /// The view tipped about its own right through the eye by <paramref name="tilt"/> 1,024ths of a turn, positive up: a pitching sweep's pictures
    /// (<c>--tilt</c>) and its tests.
    /// </summary>
    public ViewPoint Tilted(float tilt)
    {
        if (tilt == 0f)
        {
            return this;
        }
        var (sin, cos) = MathF.SinCos(tilt * MathF.Tau / 1024f);
        var (right, up, forward) = (Right, (Up * cos) - (Forward * sin), (Forward * cos) + (Up * sin));
        return this with { Axes = new SceneMatrix(right.X, up.X, forward.X, right.Y, up.Y, forward.Y, right.Z, up.Z, forward.Z) };
    }

    private static bool Inside(float a, float b, float side, float z, float radius) => ((a * side) + (b * z)) / MathF.Sqrt((a * a) + (b * b)) >= -radius;
}
