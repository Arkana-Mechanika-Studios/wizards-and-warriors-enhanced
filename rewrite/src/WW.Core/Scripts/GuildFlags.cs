namespace WW.Core.Scripts;

/// <summary>The two persistent guild words shared by every keeper and the town's shipyard.</summary>
// orig: _gPartyWarshipFlag, _gGMUniqueBits (deep6.c)
public sealed class GuildFlags
{
    /// <summary>The original signed ship-ownership word. Any nonzero value means owned.</summary>
    public int Warship { get; set; }

    /// <summary>The 32 bits set by guild scripts.</summary>
    public uint Unique { get; set; }
}
