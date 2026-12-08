using WW.Core;
using WW.Core.Collision;
using WW.Core.SpellAnimation;
using WW.HostApi;

namespace WW.Runner.Walk;

// The beams: the lightning, the zap and the light beam, each a chain of strip segments from the effect's place along its direction, with a glow at each end.
// orig: Lightning_Draw_, Zap_Draw_, LightBeam_Draw_, Lightning_DrawSegment_ (spelleff.c)
// C: the original's beam is drawn from a copy seen from its caster's eyes (CalcFirstPersonView_) when the view is the caster's; this draws the effect itself, as seen from the side
// C: the original's test that the camera is on the beam's line (nothing is drawn) is not made: a strip seen end on has no width
// C: the shortening of the lightning's and the zap's beam is made on the effect by DrawnEffects (the third-person case); the travel read here is the shortened one
public static partial class EffectHalfSprites
{
    // orig: Lightning_Draw_ (spelleff.c); the sets by kind: the segments' and the glows' (items 0x24 0x25, kind 70 0x26 and 39, kind 22 0x12 and 19)
    private const int LightningKind = 2, RedLightningKind = 70, DarkLightningKind = 22;

    // orig: Zap_Draw_, LightBeam_Draw_ (spelleff.c); the zap's segments and glows (0x1F, 0x20), the light beam's segments (0x21)
    private const int ZapSegmentSet = 0x1F, ZapGlowSet = 0x20, BeamSegmentSet = 0x21;

    // orig: Lightning_Draw_, Zap_Draw_, LightBeam_Draw_ (spelleff.c)
    // C: the half-width of each beam (the length of the sideways vector: 376, 128, 16), the share of the segment count (1/768, 1/256 of the length;
    // C: the light beam's is (length - 1,536) / 128), the 128 each beam is cut short by at its end
    private const float LightningHalfWidth = 376f, ZapHalfWidth = 128f, BeamHalfWidth = 16f;
    private const float LightningSegmentShare = 0.0013020834f, ZapSegmentShare = 0.00390625f;
    private const int BeamSegmentSkip = 1536, BeamSegmentLength = 128;
    private const float SegmentEndCut = 128f;

    // orig: Lightning_Draw_, Zap_Draw_ (spelleff.c)
    // C: the end glows' half-size 384 (lightning) and 256 (zap), their alpha 240, the pull of the far glow (128), the jitter's range 64 less 32
    private const float LightningGlowHalf = 384f, ZapGlowHalf = 256f, GlowAlpha = 240f, FarGlowPull = 128f;
    private const int JitterRange = 64, JitterCentre = 32;

    // orig: LightBeam_Draw_ (spelleff.c); the light beam's glow size (full, 256) and the four glows it picks from with rand % 4
    private const float BeamGlowSize = 256f;
    private const int BeamGlows = 4;

    // orig: Lightning_Draw_ (spelleff.c); the segments at mode 0, then a glow at each end (mode 4, alpha 240)
    // C: the first segment's picture and each end's jitter are Random draws: hashes of the slot and the frame stand in
    private static void Lightning(View v, int slot, Effect e)
    {
        if (LightningSets(e.Kind) is not { } sets)
        {
            return;
        }
        var count = (int)(e.Travel * LightningSegmentShare);
        var end = Segments(v, slot, e, sets.Segments, count, e.Travel - SegmentEndCut, ModeOpaque, LightningHalfWidth);
        EndGlows(v, slot, e, sets.Glows, end, LightningGlowHalf);
    }

    // orig: Zap_Draw_ (spelleff.c); the segments at mode 4, then a glow at each end
    // C: as the lightning's: the first segment's picture and the jitters are hashes
    private static void Zap(View v, int slot, Effect e)
    {
        var count = (int)(e.Travel * ZapSegmentShare);
        var end = Segments(v, slot, e, ZapSegmentSet, count, e.Travel - SegmentEndCut, ModeAlpha, ZapHalfWidth);
        EndGlows(v, slot, e, ZapGlowSet, end, ZapGlowHalf);
    }

    // orig: LightBeam_Draw_ (spelleff.c); the segments at mode 3, then one of four glows at each end, each pulled 32
    // C: the first segment's picture is Random and each glow's pick rand % 4: hashes stand in
    private static void LightBeam(View v, int slot, Effect e)
    {
        var count = ((int)e.Travel - BeamSegmentSkip) / BeamSegmentLength;
        var end = Segments(v, slot, e, BeamSegmentSet, count, e.Travel - SegmentEndCut, ModeLevel25, BeamHalfWidth);
        var first = SceneGlow.LightBeam1 + (int)(SpriteHash.Of(slot, e.Frame, 5) % BeamGlows);
        var last = SceneGlow.LightBeam1 + (int)(SpriteHash.Of(slot, e.Frame, 6) % BeamGlows);
        v.Glow(first, v.Pulled(e.Position, PullBeamGlow), BeamGlowSize);
        v.Glow(last, v.Pulled(end, PullBeamGlow), BeamGlowSize);
    }

    // The sets of a lightning kind: the segments' and the glows'; null for a kind the original reads no set for.
    // orig: Lightning_Draw_ (spelleff.c); the switch on the kind
    private static (int Segments, int Glows)? LightningSets(int kind) => kind switch
    {
        LightningKind => (0x24, 0x25),
        RedLightningKind => (0x26, 0x27),
        DarkLightningKind => (0x12, 0x13),
        _ => null,
    };

    // The segments of a beam: n of them (one when n is not above 0) from the effect's place along its direction, the picture of each the next of the set after the first;
    // the end of the last is where they stop (the effect's place plus the direction times the length).
    // orig: Lightning_Draw_, Lightning_DrawSegment_ (spelleff.c)
    // C: step = direction * length / n; each segment is the set's picture k from p to p + step, as wide as the beam, in the beam's mode
    private static Vec3 Segments(View v, int slot, Effect e, int set, int count, float length, int mode, float halfWidth)
    {
        var segments = Math.Max(count, 1);
        var step = VectorMath.Scale(e.Direction, length / segments);
        var pictures = v.Seams.FrameCount(set);
        var picture = pictures > 0 ? (int)(SpriteHash.Of(slot, e.Frame, 2) % (uint)pictures) : 0;
        var from = e.Position;
        for (var i = 0; i < segments; i++)
        {
            var to = VectorMath.Sum(from, step);
            if (v.TryFrame(set, picture + i, out var frame))
            {
                var (blend, opacity) = BlendOf(mode, FullAlphaArgument);
                v.Sprites.Add(new SceneSprite(new SceneVec3(from.X, from.Y, from.Z), set, frame, halfWidth * 2f, 0f, blend, opacity, SceneSpriteShape.Strip,
                    new SceneVec3(to.X, to.Y, to.Z)));
            }
            from = to;
        }
        return from;
    }

    // The two glows at a beam's ends: the set's picture of the effect's frame at the start and at the end (the end pulled 128), each at a jitter of up to 32 either way.
    // orig: Lightning_Draw_, Zap_Draw_ (spelleff.c); drawSprite_ (jittered place, glow picture, half-size, mode 4, alpha 240)
    // C: the jitters are Random(64) - 32 per axis: a hash of the slot, the frame and the axis stands in
    private static void EndGlows(View v, int slot, Effect e, int glowSet, Vec3 end, float half)
    {
        v.Set(glowSet, e.Frame, v.Pulled(Jittered(slot, e.Frame, e.Position, 0), 0f), half, half, ModeAlpha, GlowAlpha);
        v.Set(glowSet, e.Frame, v.Pulled(Jittered(slot, e.Frame, end, 3), FarGlowPull), half, half, ModeAlpha, GlowAlpha);
    }

    // A place moved by a hash-picked amount from -32 to 31 on each axis.
    // new: our own jitter in place of three Random(64) - 32
    private static Vec3 Jittered(int slot, int frame, Vec3 at, int salt) => new(
        at.X + SpriteHash.Of(slot, frame, salt + 10) % JitterRange - JitterCentre,
        at.Y + SpriteHash.Of(slot, frame, salt + 11) % JitterRange - JitterCentre,
        at.Z + SpriteHash.Of(slot, frame, salt + 12) % JitterRange - JitterCentre);
}
