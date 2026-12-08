using System.Numerics;
using WW.HostApi;

namespace WW.Runner.Assets;

/// <summary>
/// Where and how large the glows a drawn model carries (<see cref="ModelGlow"/>) are drawn: the glow's place turned and moved
/// with the object, then <see cref="Pull"/> world units towards the eye; a square facing the screen, as large on the screen at every depth as its size would be at a
/// depth of <see cref="FixedDepth"/>, tested against the depth of what is drawn and added to it (<see cref="SceneSpriteBlend.Blended"/>: the picture's colour plus
/// what is behind times its alpha). A far sconce's flame so lights a wide square of the corridor around it; a near one's glow lands behind the eye and is not drawn.
/// </summary>
// orig: Model_Draw_ (model.c); its loop over the model's glows (+0x6F4) after the parts: the place by the object's matrix (+0x2C)
// and position (+0x08), CameraHit_ from the eye to it, then VectorNormalize_ (place - eye), Vec3_MulScalar_ 1024.0, the place less that,
// Camera_TransformVert_, Alpha_DrawSpriteFixedSize_
// orig: Alpha_DisplaySpriteFixedSize_ (alpha.c); the half size projected at a depth of 1600.0 (the size times 0.5, flt_5C844F)
// orig: drawAlpha_ (alpha.c); each pixel tested against the depth buffer at the moved place's depth
// the line test is the renderer's own (BuildingSight): a glow behind a wall is left out even when its moved place lies before the wall
public static class GlowSprite
{
    /// <summary>How far a glow moves towards the eye, in world units.</summary>
    public const float Pull = 1024f;

    /// <summary>The depth at which a glow's size is its size on the screen.</summary>
    public const float FixedDepth = 1600f;

    /// <summary>The nearest depth a moved glow is drawn at (the near plane).</summary>
    // UNCERTAIN: the original projects a place behind the eye too (its square mirrored, its depth test on a negative depth); the captures show no glow of a sconce
    // nearer than the pull (play test crypt-h1), so a glow behind the near plane is left out
    public const float NearestDepth = 32f;

    /// <summary>The glow's place in the world: its model-space place turned by the object's rows and moved to the object's position.</summary>
    public static Vector3 Place(Vector3 position, SceneMatrix rows, SceneVec3 origin) => new(
        (position.X * rows.M11) + (position.Y * rows.M21) + (position.Z * rows.M31) + origin.X,
        (position.X * rows.M12) + (position.Y * rows.M22) + (position.Z * rows.M32) + origin.Y,
        (position.X * rows.M13) + (position.Y * rows.M23) + (position.Z * rows.M33) + origin.Z);

    /// <summary>The place moved <see cref="Pull"/> towards the eye; the place itself when it is at the eye.</summary>
    public static Vector3 Pulled(Vector3 place, Vector3 eye)
    {
        var away = place - eye;
        var length = away.Length();
        return length > 0f ? place - (away / length * Pull) : place;
    }

    /// <summary>
    /// Whether the model is in view, as far as its glows go: the glow's own place (before it is moved) lies before the eye. A model behind the eye is not drawn,
    /// and so neither are its glows, though moving a glow behind the eye towards it would bring it before the eye.
    /// </summary>
    // orig: Model_CheckBoundSphere_ (model.c); Model_Draw_ draws the parts and the glows only when the model's sphere is not wholly outside one of the
    // view's six planes
    // UNCERTAIN: the scene gives no model's sphere; the glow's place stands for it against the plane through the eye (a sconce just behind the eye at the edge of
    // the view would keep its glow in the original); the side planes are left out: a glow beside the view stays beside it when moved along the line to the eye
    public static bool InView(Vector3 place, Vector3 eye, Vector3 forward) => Vector3.Dot(place - eye, forward) > 0f;

    /// <summary>How wide (and high) the glow is in world units at <paramref name="depth"/>, so that it is as large on the screen as <paramref name="size"/> at 1,600.</summary>
    public static float Width(float depth, float size) => depth * size / FixedDepth;

    /// <summary>
    /// The glows of the scene's drawn objects as sprites (<see cref="SceneSpriteBlend.Blended"/>, a glow picture, facing the screen), added to <paramref name="into"/>:
    /// every visible free object (not hung on another) whose model carries glows.
    /// </summary>
    /// <param name="scene">The frame.</param>
    /// <param name="eye">The eye the picture is drawn from.</param>
    /// <param name="forward">The view's forward (depth is along it).</param>
    /// <param name="glowsOf">A model id's glows.</param>
    /// <param name="hidden">Whether the line from the eye to a glow's place (before it is moved) is stopped: CameraHit_'s bit 4.</param>
    /// <param name="into">Where the sprites go.</param>
    public static void Add(in SceneFrame scene, Vector3 eye, Vector3 forward, Func<int, IReadOnlyList<ModelGlow>> glowsOf, Func<Vector3, bool> hidden,
        List<SceneSprite> into)
    {
        foreach (ref readonly var o in scene.ObjectSpan)
        {
            if (!o.Visible || !o.Parent.IsNone || o.ModelId < 0)
            {
                continue;
            }
            foreach (var glow in glowsOf(o.ModelId))
            {
                var place = Place(glow.Position, o.Orientation, o.Position);
                if (!InView(place, eye, forward) || hidden(place))
                {
                    continue;
                }
                var at = Pulled(place, eye);
                var depth = Vector3.Dot(at - eye, forward);
                if (depth < NearestDepth)
                {
                    continue;
                }
                var width = Width(depth, glow.Size);
                into.Add(new SceneSprite(new SceneVec3(at.X, at.Y, at.Z), SceneSprite.Glow(glow.Picture), 0, width, width, SceneSpriteBlend.Blended, 1f));
            }
        }
    }
}
