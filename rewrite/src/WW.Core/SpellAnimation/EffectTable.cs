namespace WW.Core.SpellAnimation;

/// <summary>The live spell effects by slot (<c>gEffect[32]</c>) and the clock their animation runs on.</summary>
// orig: _gEffect (efx.c), _s_FireWallEmitters (spelleff.c), _gEffectAnimateClock (efx.c)
// orig: _g_EFX_Frame_Count (efx.c), _g_frameMS, _g_sysframetime
public sealed class EffectTable
{
    /// <summary>The number of slots.</summary>
    public const int Slots = 32;

    private readonly Effect?[] _slots = new Effect?[Slots];

    /// <summary>A slot's effect, or null when free.</summary>
    public Effect? this[int slot]
    {
        get => _slots[slot];
        set => _slots[slot] = value;
    }

    /// <summary>The milliseconds left over below a whole tick of 100 ms (<c>gEffectAnimateClock</c>).</summary>
    public int AnimateClock { get; set; }

    /// <summary>The whole ticks of 100 ms this frame (<c>g_EFX_Frame_Count</c>): the draw halves advance by it.</summary>
    public int FrameCount { get; set; }

    /// <summary>The frame's length in milliseconds (<c>g_frameMS</c>), set by the frame before the effects run.</summary>
    public int FrameMs { get; set; }

    /// <summary>The fire walls' pieces (<c>s_FireWallEmitters</c>, 32 groups): a wall's group is its effect's +0x64.</summary>
    public FireWallGroup[] FireWalls { get; } = [.. Enumerable.Range(0, FireWallGroup.Groups).Select(_ => new FireWallGroup())];

    /// <summary>The plasma bitmaps (<c>g_plasma_bitmaps</c>, 32): a plasma's bitmap is its effect's +0x60.</summary>
    // orig: _g_plasma_bitmaps (spelleff.c)
    public PlasmaBitmap[] Plasmas { get; } = [.. Enumerable.Range(0, PlasmaBitmap.Count).Select(_ => new PlasmaBitmap())];

    /// <summary>The bubble sets (<c>g_BubbleSets</c>, 32): a bubbles effect's set is its effect's +0x60.</summary>
    // orig: _g_BubbleSets (spelleff.c)
    public BubbleSet[] Bubbles { get; } = [.. Enumerable.Range(0, BubbleSet.Count).Select(_ => new BubbleSet())];

    /// <summary>The storm records (<c>g_StormSpells</c>, 32): storms, breaths, clouds, fire bombs, balls and rings.</summary>
    // orig: _g_StormSpells (spelleff.c)
    public StormRecord[] Storms { get; } = [.. Enumerable.Range(0, Slots).Select(_ => new StormRecord())];

    /// <summary>The storm records in use (<c>g_NumStormSpells</c>).</summary>
    // orig: _g_NumStormSpells (spelleff.c)
    public int StormCount { get; set; }

    /// <summary>The pull down a fire bomb falls by (<c>pl_gravity</c>, a console variable: 300 unless changed).</summary>
    // orig: _pl_gravity (wcoll.c)
    public float Gravity { get; set; } = 300f;

    /// <summary>This machine runs the rules (<c>!gMultiPlayer || gController</c>), set by the frame before the effects run.</summary>
    public bool Authority { get; set; } = true;

    /// <summary>The frame's length in seconds (<c>g_sysframetime</c>), set by the frame before the effects run.</summary>
    public float FrameSeconds { get; set; }
}

/// <summary>One fire wall's pieces: up to 16, each an emitter and a place on the ground (a group of <c>s_FireWallEmitters</c>, 0x104 bytes).</summary>
// orig: _s_FireWallEmitters (spelleff.c); its group, read from FireWall_Animate_
public sealed class FireWallGroup
{
    /// <summary>The number of groups.</summary>
    public const int Groups = 32;

    /// <summary>The most pieces a group holds.</summary>
    public const int MostPieces = 16;

    /// <summary>The pieces in use (+0); 0 a free group.</summary>
    public uint Count;

    /// <summary>Each piece's emitter (+4).</summary>
    public int[] Emitters { get; } = new int[MostPieces];

    /// <summary>Each piece's place (+0x44).</summary>
    public Vec3[] Places { get; } = new Vec3[MostPieces];
}
