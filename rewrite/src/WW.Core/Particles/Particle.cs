namespace WW.Core.Particles;

/// <summary>
/// One particle of the emitters (68 bytes in <c>g_jParticleList</c> or a prop's own array): its links, its stage of fading, and its motion. A particle that
/// turns about its emitter keeps, in place of a direction, its offset (+0x24), radius (+0x28) and angle (+0x2C).
/// </summary>
// orig: jp_NewParticle_, jp_HandleEmitter_ (jhp_part.c); _g_jParticleList, the fields as the original reads them
public sealed class Particle
{
    /// <summary>The particle before it in its list (+0x00), or -1.</summary>
    public int Previous { get; set; } = -1;

    /// <summary>The particle after it (+0x04), or -1.</summary>
    public int Next { get; set; } = -1;

    /// <summary>Fading in (0), holding (1), fading out (2); past 2 it ends (+0x08).</summary>
    public int Stage { get; set; }

    /// <summary>The seconds left of its stage (+0x0C).</summary>
    public float StageTime { get; set; }

    /// <summary>+0x10.</summary>
    public float Speed { get; set; }

    /// <summary>The size it is drawn at (+0x14).</summary>
    public float Size { get; set; }

    /// <summary>+0x18.</summary>
    public Vec3 Position { get; set; }

    /// <summary>Its direction (+0x24), or a turning particle's offset, radius and angle.</summary>
    public Vec3 Direction { get; set; }

    /// <summary>Seconds since it started or last bounced (+0x30).</summary>
    public float Age { get; set; }

    /// <summary>How opaque it is drawn, 0 to 255 (+0x34).</summary>
    public int Opacity { get; set; }

    /// <summary>Its picture's frame (+0x38).</summary>
    public int Frame { get; set; }

    /// <summary>Which of its emitter's pictures (+0x3C).</summary>
    public int Texture { get; set; }

    /// <summary>A steered emitter's speed spread when it started (+0x40); only drawing reads it.</summary>
    public float Swing { get; set; }

    /// <summary>A turning particle's offset along the turn's axis (+0x24).</summary>
    public float Offset { get => Direction.X; set => Direction = Direction with { X = value }; }

    /// <summary>A turning particle's radius (+0x28).</summary>
    public float Radius { get => Direction.Y; set => Direction = Direction with { Y = value }; }

    /// <summary>A turning particle's angle in 1,024ths of a turn (+0x2C).</summary>
    public float Angle { get => Direction.Z; set => Direction = Direction with { Z = value }; }
}

/// <summary>
/// An array of particles and the list of its free ones (<c>g_jParticlePool</c>): the emitters' 2,048, or a prop effect's own. Lists are linked by index; a
/// new pool links each particle to the one before it, so the last is taken first.
/// </summary>
// orig: jp_ResetEmitterSys_, jp_NewParticle_, jp_RemoveParticle_ (jhp_part.c); PropEFX_CreateEmitter_ (propefx.c)
public sealed class ParticlePool
{
    /// <summary>A pool of <paramref name="size"/> particles, all free.</summary>
    // orig: jp_ResetEmitterSys_ (jhp_part.c), PropEFX_CreateEmitter_ (propefx.c); as the original behaves: each links back to the one before
    public ParticlePool(int size)
    {
        Items = new Particle[size];
        for (var i = 0; i < size; i++)
        {
            Items[i] = new Particle { Next = i - 1, Previous = i + 1 < size ? i + 1 : -1 };
        }
        Free = size - 1;
    }

    /// <summary>The particles.</summary>
    public Particle[] Items { get; }

    /// <summary>The first free particle, or -1 (<c>g_jParticlePool</c>).</summary>
    public int Free { get; set; }

    /// <summary>A free particle, cleared, out of the free list; -1 when none is left.</summary>
    // orig: jp_NewParticle_ (jhp_part.c); as the original behaves
    public int Take()
    {
        var at = Free;
        if (at == -1)
        {
            return -1;
        }
        var p = Items[at];
        if (p.Previous != -1)
        {
            Items[p.Previous].Next = p.Next;
        }
        if (p.Next != -1)
        {
            Items[p.Next].Previous = p.Previous;
        }
        Free = p.Next;
        Items[at] = new Particle();
        return at;
    }

    /// <summary>A particle leaves its list (whose first is <paramref name="first"/>) for the free list: the one that followed it, or -1.</summary>
    // orig: jp_RemoveParticle_ (jhp_part.c); as the original behaves
    public int Give(int at, ref int first)
    {
        var p = Items[at];
        var next = p.Next;
        if (p.Previous != -1)
        {
            Items[p.Previous].Next = next;
        }
        if (next != -1)
        {
            Items[next].Previous = p.Previous;
        }
        if (at == first)
        {
            first = Items[first].Next;
        }
        p.Previous = -1;
        p.Next = Free;
        if (Free != -1)
        {
            Items[Free].Previous = at;
        }
        Free = at;
        return next;
    }
}
