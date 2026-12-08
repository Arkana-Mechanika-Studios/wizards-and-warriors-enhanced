using WW.Core;
using WW.Core.Atmosphere;
using WW.Core.Camera;
using WW.Core.Collision;
using WW.Core.Physics;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// The rain's and the snow's sprites for one frame. The original draws each drop as a translucent grey line on its screen; ours places that line in the world in
/// front of the view, at a depth its depth class gives (a far drop's line is shorter, so it stands further away), as a strip one screen pixel wide, so that the
/// line falls where the original draws it and the world's nearer things hide it. Each flake is a black square (the original's colour) at its place, as wide as the original's dot.
/// </summary>
// a drop's line is half its colour and half what is behind; a flake's dot is flakeSize / z pixels wide
// orig: RainDraw_ (rain.c), Canvas_LineTranslucent_ (canvas.c), FlakeDraw_ (rain.c)
// new: our renderer's placing of the original's screen lines
public static class WeatherSprites
{
    // the depth of a drop of depth class 0: RainTrig_ measures the slant 1,024 ahead; class k is drawn (32 - k) / 32 as long, so it stands 32 / (32 - k) as far
    private const float NearestDrop = 1024f;
    private const float DepthUnits = 32f;

    // our renderer's own width of a streak, in the original's screen pixels
    private const float StreakPixels = 1f;

    // orig: Canvas_LineTranslucent_ (canvas.c): the colour and the pixel behind averaged (the 0xF79E mask, then a shift)
    private const float Translucency = 0.5f;

    // orig: FillParticleNoTrans_ (part_sys.c): flakeSize / z pixels wide; the main view's scale is 220 pixels at depth 1
    private const float ViewScale = 220f;

    /// <summary>The sprites of the rain's drops or the snow's flakes drawn this frame (none when the weather drew nothing).</summary>
    public static List<SceneSprite> Of(Rain rain, CameraState camera)
    {
        var sprites = new List<SceneSprite>(rain.Streaks.Count + rain.Flakes.Count);
        foreach (var s in rain.Streaks)
        {
            var depth = NearestDrop * DepthUnits / (DepthUnits - s.Depth);
            var head = World(camera, Rain.Unproject(s.HeadX, s.HeadY, depth));
            var tail = World(camera, Rain.Unproject(s.TailX, s.TailY, depth));
            sprites.Add(new SceneSprite(head, SceneSprite.RainStreak, s.Shade, depth / ViewScale * StreakPixels, 0f, SceneSpriteBlend.Translucent, Translucency,
                SceneSpriteShape.Strip, tail));
        }
        var flake = Rain.FlakeSize / ViewScale;
        foreach (var f in rain.Flakes)
        {
            sprites.Add(new SceneSprite(new SceneVec3(f.X, f.Y, f.Z), SceneSprite.SnowFlake, 0, flake, flake, SceneSpriteBlend.Opaque, 1f));
        }
        return sprites;
    }

    // a place in the view's space in the world
    // the view's space turned by the camera's +0x0C (Vec3_MulMat3Copy_), and its place added
    // orig: Camera_UnTransformVert_ (camera.c)
    private static SceneVec3 World(CameraState camera, Vec3 v)
    {
        var at = VectorMath.Sum(ModelAttachments.Turned(v, camera.Orientation), camera.Position);
        return new SceneVec3(at.X, at.Y, at.Z);
    }
}
