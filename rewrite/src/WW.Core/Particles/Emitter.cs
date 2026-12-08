namespace WW.Core.Particles;

/// <summary>A live emitter (120 bytes in <c>g_jEmitterList</c>, or a prop effect's own): its type's values, its handle, its particles and its place.</summary>
// orig: jp_CreateEmitter_, jp_HandleEmitter_ (jhp_part.c); _g_jEmitterList, the fields as the original reads them
public sealed class Emitter
{
    /// <summary>Its type's number (+0x00).</summary>
    public int Type { get; set; }

    /// <summary>+0x04; none is a free slot.</summary>
    public EmitterFlags Flags { get; set; }

    /// <summary>+0x08.</summary>
    public int MaxParticles { get; set; }

    /// <summary>+0x0C, of length one.</summary>
    public Vec3 Direction { get; set; }

    /// <summary>+0x18.</summary>
    public int Spread { get; set; }

    /// <summary>+0x1C.</summary>
    public int Scatter { get; set; }

    /// <summary>The seconds it still spawns (+0x20); a prop's is 1 while it is on, 0 when off.</summary>
    public float Life { get; set; }

    /// <summary>+0x24.</summary>
    public float Gravity { get; set; }

    /// <summary>+0x28.</summary>
    public float Interval { get; set; }

    /// <summary>The fade-in, hold and fade-out seconds (+0x2C).</summary>
    public float[] StageTimes { get; } = new float[3];

    /// <summary>+0x38.</summary>
    public int Speed { get; set; }

    /// <summary>+0x3C; a steered emitter's changes sign at each spawn.</summary>
    public int SpeedSpread { get; set; }

    /// <summary>+0x40.</summary>
    public int Size { get; set; }

    /// <summary>+0x44.</summary>
    public int SizeSpread { get; set; }

    /// <summary>The type a dying particle starts, or -1 (+0x48).</summary>
    public int Child { get; set; }

    /// <summary>+0x4C.</summary>
    public int TextureCount { get; set; }

    /// <summary>The effect cache's sets of its pictures (+0x50).</summary>
    public int[] Textures { get; } = new int[3];

    /// <summary>Its handle (+0x5C), which the effects keep; a prop's is 0.</summary>
    public int Id { get; set; }

    /// <summary>Its live particles (+0x60).</summary>
    public int Count { get; set; }

    /// <summary>Its first particle (+0x64), or -1.</summary>
    public int First { get; set; } = -1;

    /// <summary>The seconds not yet spent on spawns (+0x68).</summary>
    public float Accumulator { get; set; }

    /// <summary>+0x6C.</summary>
    public Vec3 Position { get; set; }
}
