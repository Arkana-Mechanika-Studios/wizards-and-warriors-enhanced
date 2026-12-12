using WW.Core.Characters;
using WW.Core.Creatures;

namespace WW.Core.Fight;

/// <summary>
/// The globals a spell reads and writes beyond the creatures and the members' light: the level kind, the portals, the level change Call of Home asks for, and the
/// three party record fields the C#'s <see cref="PartyMember"/> does not hold yet.
/// </summary>
// orig: _gSpokeNumber (d6glob.c), _gPortalBase (d6glob.c), _gPortalFlag (d6glob.c), _gPortalHome (d6glob.c)
// orig: _gPortalHRet (d6glob.c), _gTownNumber (d6glob.c), _gGameState (globals.c), _gSafeMode (d6glob.c)
// pc +0xF8, +0x2758, +0x2764 to move onto PartyMember
public sealed class SpellWorld
{
    /// <summary>The levels a portal can be set on (<c>gPortalBase</c>, 12 bytes each, up to <c>gPartyI</c>).</summary>
    public const int PortalLevels = 16;
    /// <summary><c>gSpokeNumber</c>: the level kind.</summary>
    public int Spoke;
    /// <summary><c>gPortalBase</c>: where each level's portal stands.</summary>
    public Vec3[] PortalBase { get; } = new Vec3[PortalLevels];
    /// <summary><c>gPortalFlag</c>: 1 when the level's portal is set.</summary>
    public int[] PortalFlag { get; } = new int[PortalLevels];
    /// <summary><c>gPortalHome</c>: where each member stood when it was called home.</summary>
    public Vec3[] PortalHome { get; } = new Vec3[CreatureTable.PartySlots];
    /// <summary><c>gPortalHRet</c>: 1 when the member may return to <see cref="PortalHome"/>.</summary>
    public int[] PortalHomeReturn { get; } = new int[CreatureTable.PartySlots];
    /// <summary><c>gTownNumber</c>: the town the next level change goes to.</summary>
    public int TownNumber;
    /// <summary><c>gGameState</c>: the game's state; 14 asks for the level change home.</summary>
    public int GameState;
    /// <summary><c>gSafeMode</c>: above 2 a member's area spells spare the party.</summary>
    public int SafeMode;
    /// <summary>pc +0xF8: each member's most hit points as the sheet shows them (UNCERTAIN beyond this spell's use).</summary>
    public short[] MemberMaxHitPoints { get; } = new short[CreatureTable.PartySlots];
    /// <summary>pc +0x2764: the member's home town, where Call of Home sends the party.</summary>
    public int[] MemberHomeTown { get; } = new int[CreatureTable.PartySlots];
    /// <summary>The member the last Call of Home was cast on (its place is <see cref="PortalHome"/>), -1 none: ours, for the walk's trip home (not in the original).</summary>
    public int CalledHome = -1;
}
