using WW.Core;
using WW.Core.Collision;
using WW.Core.Composition;
using WW.Core.Particles;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// The camera-facing sprites of the particles: the emitters' (the spells' and the props'), each particle its picture's frame as a glow (or a steered particle's ring
/// of them), the bursts', each particle its type's picture as a glow and its type's glow picture, and the glow at a glow trail's head. Only the picture, the place,
/// the size and the blend come from the original; the renderer draws the square itself.
/// </summary>
// orig: jp_DrawEmitters_, jp_DrawEmitter_ (jhp_part.c), PropEFX_DrawEmitter_ (propefx.c), EmitterDraw_ (particle.c)
// orig: DrawParticleEffects_ (particle.c); its glow at a glow trail's head
// new: the sprites of the particles as data for a host
public static class ParticleSprites
{
    // orig: jp_DrawEmitter_ (jhp_part.c); a steered particle's ring: 1,024 a turn, its turn grows by 200
    // C: a second of age and swing; its radius is the emitter's scatter times the particle's age, at least 1; a copy's frame is its ordinal plus the particle's, modulo 3
    private const float FullTurn = 1024f, TurnGrowth = 200f, LeastRadius = 1f;
    private const int RingFrames = 3;

    // orig: EmitterDraw_ (particle.c), jp_DrawEmitter_ (jhp_part.c); drawSprite_ mode 4, the particle's own opacity (0 to 255)
    private const float Opaque = 255f;

    // orig: DrawParticleEffects_ (particle.c); a glow trail's head glow: _mmglow at 768 (0x44400000), at the newest set's first point
    private const float HeadGlowSize = 768f;
    private const int GlowTrailLook = 3;

    // orig: InitEmitters_ (particle.c); g_particleAlpha's sixteen glows, as a burst type's glow index names them
    // C: entry 12 is the address of lightbeamGlow's array, not one of its glows: it draws no picture here
    private static readonly IReadOnlyList<SceneGlow?> BurstGlows =
    [
        SceneGlow.MagicMissile, SceneGlow.Nuke, SceneGlow.Eye, SceneGlow.Spark, SceneGlow.Disc, SceneGlow.Skull, SceneGlow.Fist, SceneGlow.Zap, SceneGlow.Dragon,
        SceneGlow.Fire, SceneGlow.Lightning, SceneGlow.LightRay, null, SceneGlow.SecondFire, SceneGlow.Blue, SceneGlow.Green,
    ];

    /// <summary>Adds the sprites of the glow trails' heads, the bursts and the emitters (the spells', then the props') to <paramref name="sprites"/>, in that order.</summary>
    // orig: DrawParticleEffects_ (particle.c), jp_DrawEmitters_ (jhp_part.c)
    public static void AddTo(List<SceneSprite> sprites, WalkEffects effects)
    {
        AddTrailHeads(sprites, effects.Trails);
        AddBursts(sprites, effects.Bursts, effects.Seams);
        foreach (var e in effects.Emitters.Emitters)
        {
            AddEmitter(sprites, e, effects.Emitters.Pool);
        }
        foreach (var prop in effects.Emitters.Props.Effects)
        {
            if (prop is not null)
            {
                AddEmitter(sprites, prop.Emitter, prop.Pool);
            }
        }
    }

    // each glow trail that flies (has met nothing): the magic missile's glow at its newest set's first point
    // orig: DrawParticleEffects_ (particle.c); as the original behaves: after DrawParticleTrail_, while +0x0C is 0 and +0x302CC is 3
    private static void AddTrailHeads(List<SceneSprite> sprites, ParticleTrails trails)
    {
        foreach (var t in trails.All)
        {
            if (t.InUse && t.Hit == 0 && t.Look == GlowTrailLook && (uint)t.Newest < (uint)t.Sets.Length)
            {
                var at = t.Sets[t.Newest].Points[0];
                sprites.Add(new SceneSprite(Scene(at), SceneSprite.Glow(SceneGlow.MagicMissile), 0, HeadGlowSize, HeadGlowSize, SceneSpriteBlend.Blended, 1f));
            }
        }
    }

    // Each burst in use, each of its particles in its list's order: its place (the burst's plus its own when the burst keeps them relative), its type's picture at the
    // particle's frame, twice its size wide, added; then its type's glow, if any, at the glow's size.
    // orig: EmitterDraw_ (particle.c); drawSprite_ (place, frame, size, size, camera, 4, 255), Alpha_DrawSprite_ (glow, 8 * +0x44)
    // C: a type with no picture but a circle colour (only type 5, the cloud, whose maker type 4 nothing starts) draws CircleParticleTrans50_: not drawn here
    private static void AddBursts(List<SceneSprite> sprites, Bursts bursts, Core.SpellAnimation.IEffectSeams seams)
    {
        foreach (var b in bursts.All)
        {
            if (!b.Used || (uint)b.Type >= (uint)bursts.Types.Count)
            {
                continue;
            }
            var type = bursts.Types[b.Type];
            var frames = type.Picture >= 0 ? seams.FrameCount(type.Picture) : 0;
            var glow = (uint)type.Glow < (uint)BurstGlows.Count ? BurstGlows[type.Glow] : null;
            for (var p = b.First; p != -1; p = bursts.Particles[p].Next)
            {
                var particle = bursts.Particles[p];
                var at = (b.Flags & BurstFlags.Relative) != 0 ? VectorMath.Sum(b.Position, particle.Position) : particle.Position;
                if (frames > 0)
                {
                    sprites.Add(new SceneSprite(Scene(at), type.Picture, particle.Frame % frames, particle.Size * 2f, particle.Size * 2f, SceneSpriteBlend.IndexWeighted, 1f));
                }
                if (glow is { } g)
                {
                    sprites.Add(new SceneSprite(Scene(at), SceneSprite.Glow(g), 0, type.GlowSize, type.GlowSize, SceneSpriteBlend.Blended, 1f));
                }
            }
        }
    }

    // An emitter in use, each of its particles in its list's order: a steered emitter's particle is a ring of copies (as many as its spread) about the particle's
    // direction, turning with its age; any other is its picture's frame at its place. Each is added at twice the particle's size, at the particle's opacity.
    // orig: jp_DrawEmitter_ (jhp_part.c); as the original behaves: a copy's picture is the emitter's (ordinal modulo its count), a lone particle's its own (+0x3C)
    private static void AddEmitter(List<SceneSprite> sprites, Emitter e, ParticlePool pool)
    {
        if ((e.Flags & EmitterFlags.Used) == 0 || e.TextureCount <= 0)
        {
            return;
        }
        for (var p = e.First; p != -1 && (uint)p < (uint)pool.Items.Length; p = pool.Items[p].Next)
        {
            var particle = pool.Items[p];
            var alpha = Math.Clamp(particle.Opacity / Opaque, 0f, 1f);
            var size = particle.Size * 2f;
            if ((e.Flags & EmitterFlags.Steered) != 0)
            {
                AddRing(sprites, e, particle, size, alpha);
            }
            else if ((uint)particle.Texture < (uint)e.Textures.Length)
            {
                sprites.Add(new SceneSprite(Scene(particle.Position), e.Textures[particle.Texture], particle.Frame, size, size, SceneSpriteBlend.IndexWeighted, alpha));
            }
        }
    }

    // A steered particle's copies: copy i stands at the radius from the particle's place, turned (start + i * 1,024 / spread) about the axis of its direction
    // (jp_MatrixFromVector_'s matrix: rows (d.z, 0, -d.x), their cross product with d made unit, d).
    // orig: jp_DrawEmitter_, jp_MatrixFromVector_ (jhp_part.c); Mat3_RotateZ_'s second row (-sin, cos, 0) taken times the radius
    // C: UNCERTAIN: the sign of the second row's sine (the way the ring turns)
    private static void AddRing(List<SceneSprite> sprites, Emitter e, Particle particle, float size, float alpha)
    {
        var d = particle.Direction;
        var side = new Vec3(d.Z, 0f, -d.X);
        var up = VectorMath.Normalized(VectorMath.Cross(d, side));
        var radius = MathF.Max(e.Scatter * particle.Age, LeastRadius);
        var turn = particle.Swing * particle.Age * TurnGrowth;
        var step = FullTurn / e.Spread;
        for (var i = 0; i < e.Spread; i++, turn += step)
        {
            var angle = (int)turn * MathF.Tau / FullTurn;
            var (sin, cos) = MathF.SinCos(angle);
            var (x, y) = (-sin * radius, cos * radius);
            var at = new Vec3(particle.Position.X + (x * side.X) + (y * up.X), particle.Position.Y + (x * side.Y) + (y * up.Y), particle.Position.Z + (x * side.Z) + (y * up.Z));
            var frame = (particle.Frame + i) % RingFrames;
            sprites.Add(new SceneSprite(Scene(at), e.Textures[i % e.TextureCount], frame, size, size, SceneSpriteBlend.IndexWeighted, alpha));
        }
    }

    private static SceneVec3 Scene(Vec3 v) => new(v.X, v.Y, v.Z);
}
