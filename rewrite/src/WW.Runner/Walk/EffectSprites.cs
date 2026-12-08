using WW.Core;
using WW.Core.Camera;
using WW.Core.Composition;
using WW.Core.Particles;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// The camera-facing sprites of the live spell effects, each as the original's draw function gives it: a glow trail's glow sprites, a bubble set's bubbles and the
/// explosions' sprites (<see cref="ExplosionSprites"/>). Only the picture, the place, the size and the blend come from the original; the renderer draws the square itself.
/// </summary>
// orig: DrawParticleTrail_ (particle.c), Bubbles_Draw_ (spelleff.c); the explosions' draw halves are in ExplosionSprites
// new: the sprites of the spell effects as data for a host
public static class EffectSprites
{
    // orig: DrawParticleTrail_ (particle.c); a point is drawn 1,024 toward the camera, from 5 in front of it; the size's jitter is one of 8 steps
    private const float PullTowardCamera = 1024f;
    private const float NearLimit = 5f;
    private const int JitterSteps = 8;

    /// <summary>Whether an effect's draw half draws only sprites (a bubble set's bubbles, an explosion's picture): it needs no marker.</summary>
    // orig: Bubbles_Draw_ (spelleff.c); C# (ExplosionSprites.Draws, EffectHalfSprites.Draws) for the others
    public static bool Draws(Effect e) => e.Drawing == EffectDrawing.BubblesDraw || ExplosionSprites.Draws(e) || EffectHalfSprites.Draws(e);

    /// <summary>The sprites of every live trail, bubble set and explosion, then the storm records' and the particles' (<see cref="ParticleSprites"/>).</summary>
    // orig: DrawParticleEffects_ (particle.c); the trails, then the effects' draw halves (DrawSpellEFX_)
    public static List<SceneSprite> Of(WalkEffects effects, CameraState camera)
    {
        var sprites = new List<SceneSprite>();
        var context = EffectDrawContext.Of(effects);
        AddTrails(sprites, effects, camera);
        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            if (effects.Table[slot] is not { } e)
            {
                continue;
            }
            if (e.Animation == EffectAnimation.Bubbles && e.Extra >= 0 && e.Extra < BubbleSet.Count)
            {
                AddBubbles(sprites, effects.Table.Bubbles[e.Extra]);
            }
            if (ExplosionSprites.Of(e, effects.Seams) is { } explosion)
            {
                sprites.Add(explosion);
            }
            EffectHalfSprites.AddTo(sprites, slot, e, effects.Seams, camera, context);
        }
        StormSprites.AddTo(sprites, effects.Table, effects.Seams);
        ParticleSprites.AddTo(sprites, effects);
        return sprites;
    }

    // Each glow trail (look 3) in use: for each live set (age not 0), in order, its first PointCount * (SetCount - age) / SetCount points that lie at least 5 in front of
    // the camera each give a sprite of the trail's set, at the frame (ordinal of the live set + the trail's frame) modulo the set's frames, pulled 1,024 toward the camera.
    // orig: DrawParticleTrail_ (particle.c)
    // C: the size is the trail's SpriteSize times Random_(8) + 1 eighths: a hash of the trail, set and point stands in for it
    // C: the original's size is a half-width and is halved in the small view; the width here is twice it and the view's size is not asked
    private static void AddTrails(List<SceneSprite> sprites, WalkEffects effects, CameraState camera)
    {
        var forward = ModelAttachments.Turned(new Vec3(0f, 0f, 1f), camera.Orientation);
        for (var slot = 0; slot < ParticleTrails.Count; slot++)
        {
            var t = effects.Trails.All[slot];
            var frames = effects.Seams.FrameCount(t.Pictures);
            if (!t.InUse || t.Look != 3 || frames <= 0)
            {
                continue;
            }
            var ordinal = 0;
            for (var r = 0; r < t.SetCount; r++)
            {
                var set = t.Sets[r];
                if (set.Age == 0)
                {
                    continue;
                }
                var shown = (int)(t.PointCount * ((double)(t.SetCount - set.Age) / t.SetCount));
                var frame = (ordinal + t.PictureFrame) % frames;
                for (var j = 0; j < shown; j++)
                {
                    if (ParticleTrails.Depth(set.Points[j], camera) >= NearLimit)
                    {
                        var at = set.Points[j];
                        var size = t.SpriteSize * Jitter(slot, r, j) / JitterSteps * 2f;
                        sprites.Add(new SceneSprite(new SceneVec3(at.X - (forward.X * PullTowardCamera), at.Y - (forward.Y * PullTowardCamera), at.Z - (forward.Z * PullTowardCamera)),
                            t.Pictures, frame, size, size, SceneSpriteBlend.IndexWeighted, 1f));
                    }
                }
                ordinal++;
            }
        }
    }

    // one of 1 to 8 for a trail's point: a fixed hash of its slot, set and point (the renderer does not draw the game's random numbers)
    // new: our own jitter in place of Random_(8) + 1
    private static int Jitter(int slot, int set, int point) => 1 + (int)(SpriteHash.Of(slot, set, point) % JitterSteps);

    // Each live bubble of a set is the water bubble's picture at its place, as wide as twice its size, its colour index 0 see-through.
    // orig: Bubbles_Draw_ (spelleff.c); drawSprite_ (place, g_WaterBubbles, size, size, camera, bubbleTl, 255)
    // orig: bubbleTl (spelleff.c); 0 in the EXE's data: the opaque mode
    private static void AddBubbles(List<SceneSprite> sprites, BubbleSet set)
    {
        for (var b = 0; b < BubbleSet.Bubbles; b++)
        {
            if (set.Alive[b] != 0)
            {
                var at = set.Places[b];
                var size = set.Size[b] * 2f;
                sprites.Add(new SceneSprite(new SceneVec3(at.X, at.Y, at.Z), SceneSprite.WaterBubble, 0, size, size, SceneSpriteBlend.Opaque, 1f));
            }
        }
    }
}
