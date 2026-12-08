namespace WW.Core.Particles;

/// <summary>What an emitter and its particles do, as the flags word of its type and record (+0x04) says.</summary>
// orig: jp_HandleEmitter_, jp_CreateDirVec_, jp_SetRotParticlePos_, jp_UpdateEmitterData_ (jhp_part.c)
// the bits each tests, as the original behaves
[Flags]
public enum EmitterFlags
{
    /// <summary>The slot holds a live emitter.</summary>
    Used = 0x1,

    /// <summary>A move of the emitter moves its particles too.</summary>
    CarriesParticles = 0x2,

    /// <summary>The particles leave in a cone around the emitter's direction (else in any direction).</summary>
    Aimed = 0x4,

    /// <summary>The particles bounce off the level.</summary>
    Bounces = 0x8,

    /// <summary>A particle that meets the level ends there and starts the child emitter; one that fades out does not.</summary>
    StopsAtLevel = 0x10,

    /// <summary>The emitter does not follow the moves its effect hands it.</summary>
    Fixed = 0x20,

    /// <summary>The particles turn about the emitter on a narrowing cone.</summary>
    Cone = 0x40,

    /// <summary>The particles turn about the emitter on a wobbling ring.</summary>
    Ring = 0x80,

    /// <summary>A ring's particles all turn one way.</summary>
    OneWay = 0x100,

    /// <summary>The caller's direction is taken; the particles' speeds alternate about the type's, and their start is not scattered.</summary>
    Steered = 0x200,

    /// <summary>The particles' pictures do not animate.</summary>
    StillPictures = 0x400,

    /// <summary>The emitter never runs out: its life is not spent and its slot is not freed; its particles start no child.</summary>
    Lasting = 0x800,

    /// <summary>Its life is not spent.</summary>
    Endless = 0x1000,

    /// <summary>Spawning is held: the time passes, no particle starts.</summary>
    Held = 0x2000,

    /// <summary>Its particles' line through the level stops at water too.</summary>
    StopsAtWater = 0x4000,
}

/// <summary>One of the 31 emitter types (92 bytes each in <c>g_jEDescList</c>), as a new emitter copies it.</summary>
/// <param name="Number">Its own number (+0x00).</param>
/// <param name="Flags">+0x04.</param>
/// <param name="MaxParticles">How many particles it holds at most (+0x08).</param>
/// <param name="Direction">Its direction unless the caller's is taken (+0x0C).</param>
/// <param name="Spread">The cone's width, or a turning particle's radius spread (+0x18).</param>
/// <param name="Scatter">How far a new particle's start is scattered (+0x1C), scaled.</param>
/// <param name="Life">Seconds it spawns (+0x20).</param>
/// <param name="Gravity">The fall (+0x24), scaled.</param>
/// <param name="Interval">Seconds between spawns (+0x28).</param>
/// <param name="StageTimes">A particle's fade-in, hold and fade-out seconds (+0x2C).</param>
/// <param name="Speed">+0x38, scaled.</param>
/// <param name="SpeedSpread">+0x3C, scaled.</param>
/// <param name="Size">+0x40, scaled.</param>
/// <param name="SizeSpread">+0x44, scaled.</param>
/// <param name="Child">The type a dying particle starts, or -1 (+0x48).</param>
/// <param name="TextureCount">+0x4C.</param>
/// <param name="Textures">The effect cache's sets of its pictures, -1 none (+0x50).</param>
// orig: jp_InitEmitterDescriptions_ (jhp_part.c); _g_jEDescList
public sealed record EmitterType(int Number, EmitterFlags Flags, int MaxParticles, Vec3 Direction, int Spread, int Scatter, float Life, float Gravity, float Interval,
    float[] StageTimes, int Speed, int SpeedSpread, int Size, int SizeSpread, int Child, int TextureCount, int[] Textures)
{
    /// <summary>The number of types.</summary>
    public const int Count = 31;

    /// <summary>The types by number, as the original writes them at start.</summary>
    // orig: jp_InitEmitterDescriptions_ (jhp_part.c); every value its 1,241 moves write, as the original behaves
    public static IReadOnlyList<EmitterType> All { get; } =
    [
        new(0, (EmitterFlags)0x14, 64, new(0.0f, 1.0f, 0.0f), 35, 0, 60.0f, 300.0f, 0.03125f, [0.0f, 0.75f, 0.5f], 5000, 1024, 100, 25, 1, 1, [45, -1, -1]),
        new(1, (EmitterFlags)0x4, 5, new(0.0f, 1.0f, 0.0f), 50, 0, 0.5f, 100.0f, 0.05f, [0.0f, 0.4f, 0.6f], 500, 100, 30, 8, -1, 1, [74, -1, -1]),
        new(2, (EmitterFlags)0x4, 150, new(0.0f, 1.0f, 0.0f), 50, 0, 4.0f, 15.0f, 0.015f, [0.25f, 1.1f, 0.5f], 500, 100, 30, 5, -1, 1, [43, -1, -1]),
        new(3, (EmitterFlags)0x0, 64, new(0.0f, 1.0f, 0.0f), 50, 0, 60.0f, -20.0f, 0.02f, [0.2f, 0.5f, 0.85f], 1000, 500, 75, 25, -1, 3, [64, 65, 66]),
        new(4, (EmitterFlags)0xC, 128, new(0.0f, 1.0f, 0.0f), 75, 0, 60.0f, 200.0f, 0.02f, [0.25f, 1.0f, 0.75f], 2000, 400, 40, 10, -1, 1, [73, -1, -1]),
        new(5, (EmitterFlags)0x42, 128, new(250.0f, 200.0f, 0.0f), 50, 0, 60.0f, 5.0f, 0.015f, [0.3f, 1.0f, 0.25f], 500, 150, 30, 7, -1, 1, [78, -1, -1]),
        new(6, (EmitterFlags)0x82, 128, new(350.0f, 200.0f, 0.0f), 100, 0, 30.0f, 5.0f, 0.015f, [0.3f, 1.0f, 0.25f], 500, 150, 50, 15, -1, 1, [78, -1, -1]),
        new(7, (EmitterFlags)0x182, 128, new(250.0f, 0.0f, 0.0f), 50, 0, 60.0f, 11.0f, 0.015f, [0.3f, 0.75f, 0.75f], 1024, 150, 60, 7, -1, 1, [78, -1, -1]),
        new(8, (EmitterFlags)0x10, 128, new(0.0f, 1.0f, 0.0f), 25, 0, 1.0f, 50.0f, 0.01f, [0.0f, 0.8f, 1.2f], 3000, 1000, 40, 20, 1, 2, [74, 78, -1]),
        new(9, (EmitterFlags)0x10, 128, new(0.0f, 1.0f, 0.0f), 50, 0, 1.0f, 100.0f, 0.01f, [0.0f, 0.4f, 0.6f], 3000, 1000, 40, 20, 11, 2, [62, 63, -1]),
        new(10, (EmitterFlags)0x10, 32, new(0.0f, 1.0f, 0.0f), 25, 0, 1.0f, 20.0f, 0.1f, [0.0f, 0.5f, 0.75f], 1000, 200, 40, 20, 1, 1, [74, -1, -1]),
        new(11, (EmitterFlags)0x4, 5, new(0.0f, 1.0f, 0.0f), 50, 0, 0.5f, 100.0f, 0.05f, [0.0f, 0.4f, 0.6f], 500, 100, 30, 8, -1, 1, [62, -1, -1]),
        new(12, (EmitterFlags)0x4, 150, new(0.0f, 1.0f, 0.0f), 50, 800, 30.0f, 5.0f, 0.01f, [0.5f, 0.25f, 0.75f], 400, 70, 50, 10, -1, 2, [74, 78, -1]),
        new(13, (EmitterFlags)0x4, 128, new(0.0f, 1.0f, 0.0f), 2, 150, 30.0f, -5.0f, 0.01f, [0.0f, 0.0f, 0.6f], 100, 20, 150, 30, -1, 1, [81, -1, -1]),
        new(14, (EmitterFlags)0x204, 128, new(0.0f, 1.0f, 0.0f), 16, 256, 15.0f, 0.0f, 0.2f, [0.25f, 0.0f, 1.25f], 512, 1, 40, 0, -1, 1, [77, -1, -1]),
        new(15, (EmitterFlags)0x4, 128, new(0.0f, 1.0f, 0.0f), 2, 0, 4.0f, -20.0f, 0.1f, [0.25f, 0.35f, 0.75f], 100, 20, 600, 50, -1, 1, [81, -1, -1]),
        new(16, (EmitterFlags)0x404, 2, new(0.0f, 1.0f, 0.0f), 0, 0, 0.5f, -1.0f, 0.01f, [0.0f, 0.0f, 1.25f], 350, 50, 600, 100, -1, 1, [88, -1, -1]),
        new(17, (EmitterFlags)0x4, 150, new(0.0f, 1.0f, 0.0f), 50, 0, 30.0f, 5.0f, 0.01f, [0.5f, 0.25f, 0.75f], 400, 70, 75, 25, -1, 2, [74, 78, -1]),
        new(18, (EmitterFlags)0x10, 150, new(0.0f, 1.0f, 0.0f), 25, 0, 0.5f, 50.0f, 0.01f, [0.0f, 0.8f, 1.2f], 2000, 500, 75, 25, 1, 1, [74, -1, -1]),
        new(19, (EmitterFlags)0x404, 1, new(0.0f, 1.0f, 0.0f), 0, 0, 0.1f, -1.0f, 0.05f, [0.0f, 0.0f, 0.35f], 350, 50, 400, 25, -1, 1, [88, -1, -1]),
        new(20, (EmitterFlags)0x4, 32, new(0.0f, 1.0f, 0.0f), 2, 0, 4.0f, -20.0f, 0.25f, [0.25f, 0.35f, 0.75f], 350, 75, 600, 50, -1, 1, [81, -1, -1]),
        new(21, (EmitterFlags)0x4, 128, new(0.0f, 1.0f, 0.0f), 10, 512, 4.0f, -20.0f, 0.04f, [0.4f, 0.35f, 0.2f], 150, 20, 20, 5, -1, 1, [74, -1, -1]),
        new(22, (EmitterFlags)0x404, 32, new(0.0f, 1.0f, 0.0f), 0, 400, 1.0f, -5.0f, 0.1f, [0.75f, 0.0f, 0.75f], 200, 50, 500, 50, -1, 1, [82, -1, -1]),
        new(23, (EmitterFlags)0x404, 32, new(0.0f, 1.0f, 0.0f), 0, 400, 1.0f, -5.0f, 0.1f, [0.5f, 0.0f, 1.0f], 200, 50, 500, 50, -1, 1, [82, -1, -1]),
        new(24, (EmitterFlags)0x4, 16, new(0.0f, 1.0f, 0.0f), 2, 0, 4.0f, -20.0f, 0.4f, [0.25f, 0.35f, 0.75f], 350, 75, 600, 50, -1, 1, [81, -1, -1]),
        new(25, (EmitterFlags)0x404, 32, new(0.0f, 1.0f, 0.0f), 0, 400, 1.0f, -5.0f, 0.1f, [0.25f, 0.25f, 1.0f], 200, 50, 500, 50, -1, 1, [82, -1, -1]),
        new(26, (EmitterFlags)0x4014, 3, new(0.0f, 1.0f, 0.0f), 50, 0, 0.5f, 100.0f, 0.05f, [0.0f, 0.4f, 0.4f], 500, 100, 45, 5, -1, 1, [92, -1, -1]),
        new(27, (EmitterFlags)0x4014, 128, new(0.0f, 1.0f, 0.0f), 35, 256, 0.5f, 100.0f, 0.01f, [0.0f, 2.0f, 0.0f], 1500, 300, 100, 10, 26, 1, [92, -1, -1]),
        new(28, (EmitterFlags)0x4, 150, new(0.0f, 1.0f, 0.0f), 150, 128, 30.0f, 35.0f, 0.05f, [0.5f, 0.25f, 0.75f], 1024, 256, 75, 25, -1, 2, [73, 77, -1]),
        new(29, (EmitterFlags)0x10, 150, new(0.0f, 1.0f, 0.0f), 25, 0, 0.5f, 50.0f, 0.025f, [0.0f, 0.8f, 1.2f], 2000, 500, 75, 25, -1, 1, [73, -1, -1]),
        new(30, (EmitterFlags)0x2C, 64, new(0.0f, 1.0f, 0.0f), 35, 0, 5.0f, 300.0f, 0.03125f, [0.0f, 0.75f, 0.5f], 5000, 1024, 100, 25, -1, 1, [45, -1, -1]),
    ];
}
