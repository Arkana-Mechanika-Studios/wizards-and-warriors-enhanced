namespace WW.Core.Particles;

/// <summary>One snapshot of a trail's head (6,160 bytes in the original): its age (0 free), where the head was and the points scattered round it.</summary>
// orig: NewParticleTrailSet_ (particle.c); the record at +0xA0 + 0x1810 * n of a trail: the age byte +0, the head +4, the points +0x10
public sealed class TrailSet
{
    /// <summary>The most points a set holds.</summary>
    public const int MostPoints = 512;

    /// <summary>Its age in steps, 0 when the set is free.</summary>
    public byte Age;

    /// <summary>The trail's head when the set was made.</summary>
    public Vec3 Head;

    /// <summary>Its points.</summary>
    public Vec3[] Points { get; } = new Vec3[MostPoints];
}

/// <summary>
/// A particle trail (197,344 bytes in the original, <c>g_particleTrail</c>): a head that flies along its caster's facing, homes on its victim, and leaves a set
/// of scattered points at every step; the sets age and rise, and the trail is free once none is left. The fields the rules read, by their offsets.
/// </summary>
// orig: InitParticleTrail_ (particle.c); its writes, as the original behaves
// C: written and read by nothing in the executable: +0x30, +0x34, +0x38, +0x44 to +0x50 (a palette and colour range) and +0x64 (the facing with its
// C: rows negated, read only by the fire ball branches of DrawParticleEffects_, which no trail takes)
public sealed class ParticleTrail
{
    /// <summary>The most sets a trail holds (its records from +0xA0 to +0x302A0).</summary>
    public const int MostSets = 32;

    /// <summary>+0x00: in use.</summary>
    public bool InUse;

    /// <summary>+0x04: the set made last.</summary>
    public int Newest;

    /// <summary>+0x08: 3 for the glow sprites' trails (kinds 3, 5, 39), 2 for kind 1.</summary>
    public int Look;

    /// <summary>+0x0C: 0 while it flies; 1 once it met a model, its plane or its reach; the level's flags (4) once it met the level.</summary>
    public byte Hit;

    /// <summary>+0x10: the facing's third row, made unit.</summary>
    public Vec3 Direction;

    /// <summary>+0x1C: the sets in use (16).</summary>
    public int SetCount;

    /// <summary>+0x20: the points of a set.</summary>
    public int PointCount;

    /// <summary>+0x24: the speed times 0.001.</summary>
    public float StepRate;

    /// <summary>+0x28: the frame's clock, its whole part dropped each frame.</summary>
    public float Clock;

    /// <summary>+0x2C: the part of a step carried to the next frame.</summary>
    public float StepCarry;

    /// <summary>+0x3C: how far the points scatter round the head.</summary>
    public int Spread;

    /// <summary>+0x40: the length of a step (256).</summary>
    public float StepLength;

    /// <summary>+0x54: the least the points rise a step (and the range of the rest).</summary>
    public int Rise;

    /// <summary>+0x58: the head's step.</summary>
    public Vec3 Velocity;

    /// <summary>+0x88: the head.</summary>
    public Vec3 Head;

    /// <summary>+0x94: the head before the frame's steps.</summary>
    public Vec3 Back;

    /// <summary>+0xA0: the sets.</summary>
    public TrailSet[] Sets { get; } = NewSets();

    /// <summary>+0x302AC: the plane at the target point, its normal (the facing's third row negated).</summary>
    public Vec3 PlaneNormal;

    /// <summary>+0x302B8: the plane's distance.</summary>
    public float PlaneDistance;

    /// <summary>+0x302C0: the caster.</summary>
    public int Owner;

    /// <summary>+0x302C4: the victim it homes on, or -1.</summary>
    public int Victim;

    /// <summary>+0x302C8: the spell it lands, or -1.</summary>
    public int Spell;

    /// <summary>+0x302CC: what its landing starts: 4 a burst (kind 1), 0 nothing.</summary>
    public int Landing;

    /// <summary>+0x302D0: the effect cache's set of its glow sprites (43, 44, 45).</summary>
    public int Pictures;

    /// <summary>+0x302D4: the sprites' frame.</summary>
    public int PictureFrame;

    /// <summary>+0x302D8: the sprites' size (128).</summary>
    public float SpriteSize;

    /// <summary>+0x302DC: the effect's flags.</summary>
    public ushort Flags;

    /// <summary>+0x302DE: the effect kind that made it.</summary>
    public short Kind;

    private static TrailSet[] NewSets()
    {
        var sets = new TrailSet[MostSets];
        for (var i = 0; i < sets.Length; i++)
        {
            sets[i] = new TrailSet();
        }
        return sets;
    }
}
