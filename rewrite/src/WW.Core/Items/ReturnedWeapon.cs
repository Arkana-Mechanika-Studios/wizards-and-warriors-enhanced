using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>A weapon that came back to a member (a thrown weapon returned to its pack slot) is held again in the hand it left: the member's ready slot, the slot's equipped bit, and the object on the model's hand.</summary>
// orig: ProcMsgEQITEM_ (network.c); as the original behaves. Single play is its own controller, so the message is always acted on
public static class ReturnedWeapon
{
    private const short HeldInSecondHand = 0x20, HangsOnModel = 0x200;     // the item's flag bytes +0x98 bit 0x20 and +0x99 bit 2
    private const int NaturalHand = Equipment.FirstNatural, NaturalSecond = Equipment.FirstNatural + 1;

    /// <summary>The weapon <paramref name="kind"/> in pack slot <paramref name="slot"/> is worn again by member <paramref name="mon"/>.</summary>
    /// <param name="member">The member's record.</param>
    /// <param name="mon">The member's creature number.</param>
    /// <param name="kind">The item's kind number.</param>
    /// <param name="slot">The pack slot it came back to, -1 for none (nothing is done).</param>
    /// <param name="kinds">The item kinds.</param>
    /// <param name="attachments">The objects on the creatures' models.</param>
    // orig: ProcMsgEQITEM_ (network.c); C: a member always has a body, so the original's no-body report is not kept
    public static void Wear(PartyMember member, int mon, int kind, int slot, IReadOnlyList<ItemKind> kinds, CreatureAttachments attachments)
    {
        if (slot == Equipment.NoSlot)
        {
            return;
        }
        var item = kinds[kind];
        if (item.Category == ItemKind.Weapon)
        {
            // a weapon of the second hand goes to the held place and the second ready slot, any other to the weapon place and the first; the hand must be free (empty, or only
            // the fist) and nothing hang on that place of the model, else nothing is changed and the end's tidy-up is skipped
            var second = (item.Flags & HeldInSecondHand) != 0;
            var (hand, natural, place) = second ? (Equipment.ReadySecond, NaturalSecond, CreatureAttachments.HeldPlace) : (Equipment.ReadyHand, NaturalHand, CreatureAttachments.WeaponPlace);
            if (!attachments.Empty(mon, place) || (member.Ready[hand] != Equipment.NoSlot && member.Ready[hand] != natural))
            {
                return;
            }
            member.Ready[hand] = (short)slot;
            member.Items[slot].Flags |= InventoryItem.Equipped;
            if ((item.Flags & HangsOnModel) != 0)
            {
                attachments.Hang(mon, place, kind);
            }
        }
        // with something other than the fist in the first hand, the second natural weapon is let go
        if (member.Ready[Equipment.ReadyHand] != NaturalHand && member.Ready[Equipment.ReadySecond] == NaturalSecond)
        {
            member.Ready[Equipment.ReadySecond] = Equipment.NoSlot;
        }
    }
}
