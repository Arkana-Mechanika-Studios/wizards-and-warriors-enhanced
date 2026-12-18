using System.Numerics;
using WW.Host.Common.Gpu;
using WW.Runner.Assets;

namespace WW.Host.Common;

// new: Project the goal into the world portion of the picture, behind the
// interface. The cue never changes a depth or pick buffer.
internal readonly record struct WalkDestination(Vector3 Point, bool Blocked, Vector3? Turn, Vector3? Target = null)
{
    public bool Enemy { get; init; }
    public bool HideStop { get; init; }
    public bool Waiting { get; init; }
    public bool Locked { get; init; }

    public static void Draw(ICanvas canvas, ViewPoint view)
    {
        if (view.Destination is not { } goal || canvas.Width <= 0 || canvas.Height <= 0) return;
        if (goal.Turn is { } turn) DrawAt(canvas, view, turn, WalkMarks.Bend, 0.65f);
        if (!goal.Blocked && goal.Target is { } target)
        {
            if (goal.Enemy)
            {
                DrawAt(canvas, view, target + Vector3.UnitY * 720, goal.Waiting ? WalkMarks.Recovering : WalkMarks.Foe, 1.25f);
                if (goal.HideStop) return;
            }
            else DrawAt(canvas, view, target, WalkMarks.Focus, 1.15f);
        }
        var marker = goal.Waiting && !goal.Enemy ? WalkMarks.Focus : WalkMarks.Goal;
        if (goal.Blocked) marker = goal.Locked ? WalkMarks.Lock : WalkMarks.Stop;
        DrawAt(canvas, view, goal.Point, marker, 1);
    }

    private static void DrawAt(ICanvas canvas, ViewPoint view, Vector3 point, TextureImage image, float size)
    {
        if (view.Subject?.Strategy?.Room?.Hides(point) == true) return;
        var delta = point - view.Eye;
        var depth = Vector3.Dot(delta, view.Forward);
        if (depth < ViewTransform.NearPlane) return;
        var (across, up) = view.HalfTangents((float)canvas.Width / canvas.Height);
        var x = (1 + Vector3.Dot(delta, view.Right) / (depth * across)) * canvas.Width / 2;
        var y = (1 - Vector3.Dot(delta, view.Up) / (depth * up)) * canvas.Height / 2;
        var scale = size * Math.Clamp(canvas.Height / 960f, 0.40f, 1.4f);
        canvas.Image(image, 0, 0, WalkMarks.Size, WalkMarks.Size, x - 32 * scale, y - 48 * scale,
            x + 32 * scale, y + 16 * scale, (255, 255, 255), Sampling.Smooth);
    }
}

// new: Build these small overlay textures once for both renderers.
internal static class WalkMarks
{
    public const int Size = 64;
    private static readonly (byte R, byte G, byte B) DarkRed = (40, 8, 8);
    private static readonly (byte R, byte G, byte B) DarkGreen = (4, 33, 26);
    public static readonly TextureImage Goal = Make((104, 255, 188), (x, y) => Math.Min(Ring(x, y) - 2,
        Math.Max(Math.Abs(y + x - 33) - 4, x - 17)));
    public static readonly TextureImage Stop = Make((255, 104, 70), (x, y) => Math.Min(Ring(x, y) - 2,
        Math.Max(Math.Abs(Math.Abs(y - 21) - x) - 4, x - 13)));
    public static readonly TextureImage Bend = Make((104, 255, 188), (x, y) => Ring(x, y) - 4);
    public static readonly TextureImage Focus = Make((255, 196, 74), (x, y) =>
        Math.Max(Math.Abs(new Vector2(x, y - 43).Length() - 18) - 2, 6 - Math.Min(x, Math.Abs(y - 43))));
    public static readonly TextureImage Foe = Make((255, 70, 52), (x, y) => Crosshair(x, y, false), true);
    public static readonly TextureImage Recovering = Make((255, 166, 120), (x, y) => Crosshair(x, y, true), true);

    public static readonly TextureImage Lock = Make((255, 170, 72), Padlock, true);

    private static float Padlock(float x, float y)
    {
        var shackle = Math.Abs(new Vector2(x, y - 18).Length() - 11) - 2;
        var body = Math.Max(x - 17, Math.Abs(y - 34) - 13);
        var keyhole = Math.Min(new Vector2(x, y - 31).Length() - 4, Math.Max(x - 2, Math.Abs(y - 37) - 4));
        return Math.Max(Math.Min(shackle, body), -keyhole);
    }

    private static float Ring(float x, float y) => Math.Abs(new Vector2(x, (y - 48) * 2.5f).Length() - 26);

    // Four points surround the enemy. Add a broken ring during recovery.
    private static float Crosshair(float x, float y, bool waiting)
    {
        var dy = Math.Abs(y - 31.5f);
        var along = Math.Max(x, dy);
        var across = Math.Min(x, dy);
        var edge = Math.Max(13 + across - along, along - 21);
        if (!waiting) return edge;
        var ring = Math.Abs(new Vector2(x, dy).Length() - 24) - 1;
        return Math.Min(edge, Math.Max(4 - across, ring));
    }

    private static TextureImage Make((byte R, byte G, byte B) ink, Func<float, float, float> shape, bool enemy = false)
    {
        var outline = enemy ? DarkRed : DarkGreen;
        var pixels = new byte[Size * Size * 4];
        for (var y = 0; y < Size; y++)
        {
            for (var x = 0; x < Size; x++)
            {
                var edge = shape(Math.Abs(x - 31.5f), y);
                if (edge > 2) continue;
                var colour = edge > 0 ? outline : ink;
                var i = (y * Size + x) * 4;
                pixels[i] = colour.R;
                pixels[i + 1] = colour.G;
                pixels[i + 2] = colour.B;
                pixels[i + 3] = 255;
            }
        }
        return new TextureImage(Size, Size, pixels);
    }
}
