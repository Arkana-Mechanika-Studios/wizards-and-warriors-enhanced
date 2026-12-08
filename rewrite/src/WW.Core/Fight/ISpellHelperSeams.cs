namespace WW.Core.Fight;

/// <summary>The part of <see cref="ISpellHelperSeams"/> the composition answers outside the ported C# (a sound at a place); <c>PortedSpellHelperSeams</c> passes this call on.</summary>
// new: the spells' helper seams the C# does not answer (spells.md)
public interface ISpellHelperWorldSeams
{
    /// <summary>A sound starts at a place (the spell's), heard by the given kind of listener.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam: sound (eax the sound, edx 4, ebx -1, ecx the place)
    void SoundAt(int sound, Vec3 place);
}

/// <summary>What the spells' helpers call beyond the fight's and the spell's seams: a sound at a place and the air a spell gives.</summary>
// new: the boundary of the spells' helpers (combat.c)
public interface ISpellHelperSeams : ISpellHelperWorldSeams
{
    /// <summary>A creature's air is full again; a member's gear for breathing under water is charged.</summary>
    // orig: RefreshAirSupply_ (combat.c) seam: it charges items in the member's pack (the items worker's inventory)
    void RefreshAir(int mon);
}
