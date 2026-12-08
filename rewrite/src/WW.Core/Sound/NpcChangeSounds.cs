namespace WW.Core.Sound;

/// <summary>The sound an NPC script's change of a member's sheet makes (the MODPC instruction).</summary>
// new: the home of MODPC's NetMsg_SFX_ numbers
public static class NpcChangeSounds
{
    /// <summary>No sound.</summary>
    public const int None = -1;

    private const int HitPointsUp = 10, HitPointsDown = 62, SheetChange = 61, Poisoned = 59;
    private const int HitPoints = 1, Poison = 10;

    /// <summary>The sound for a change of <paramref name="kind"/> by <paramref name="value"/>: hit points up (10) or down (62), none for no change; poison 59; any other change 61.</summary>
    // orig: ExecuteCode_ (npc.c); MODPC's NetMsg_SFX_ calls: 0xA, 0x3E, 0x3D, 0x3B
    // C: hit points: 0xA up, 0x3E down, none for 0; kinds 2 to 9: 0x3D; the poison: 0x3B
    public static int Of(int kind, int value) => kind switch
    {
        HitPoints => value > 0 ? HitPointsUp : value < 0 ? HitPointsDown : None,
        Poison => Poisoned,
        >= 2 and <= 9 => SheetChange,
        _ => None,
    };
}
