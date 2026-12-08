using WW.Core.Creatures;
using WW.Core.PartyMovement;

namespace WW.Core.Composition;

/// <summary>
/// A member is ordered to cast a spell at a target: the panel is marked, the spell deed is queued with the spell and the member's spell-deed flags, and the target
/// becomes the member's. In single play the message is applied at once (<c>ProcMsgSPELL_</c>); a network game's sending is not here.
/// </summary>
// orig: NetMsg_SPELL_, ProcMsgSPELL_ (network.c); as the original behaves, the single-play path; tests: WW.FunctionTests Window9Adapters
public sealed class SpellOrder(PartyMotion motion, CreatureTable creatures)
{
    /// <summary>The spell deed (<c>PCActionQ</c>'s action 0x10).</summary>
    public const short DeedSpell = 0x10;

    /// <summary>The member casts the spell at the target; <paramref name="flags"/> is the member's spell-deed byte (pc +0x275D).</summary>
    // orig: NetMsg_SPELL_, ProcMsgSPELL_ (network.c); as the original behaves
    // C: NetMsg_SPELL_ marks gPartyU and builds the message (+4 member, +8 target, +0xC spell, +0x10 the byte), which ProcMsgSPELL_ applies: PCActionQ gets the
    // C: action, target and spell as words and the byte as a word, and the creature's target (+0xF0) the whole int
    public void Give(int member, int target, int spell, byte flags)
    {
        motion.PanelDirty[member] = true;
        motion.ActionQueue[member] = new QueuedDeed(DeedSpell, (short)target, (short)spell, flags);
        creatures[member].Target = target;
    }
}
