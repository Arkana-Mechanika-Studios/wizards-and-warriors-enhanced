using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;

namespace WW.Content.Saves;

/// <summary>
/// The roster's members made ready for new adventures (the options book's reset adventures): each listed member loses its home town and the quest items
/// it carries, is dressed again with its natural weapons made anew, and forgets its quests, the NPCs' attitudes and script bits, its guild ranks and its
/// roles' marks and levels. The records are written back to the roster.
/// </summary>
// orig: ResetPCCharacters_ (pccreate.c); as the original behaves: OpenRoster_, per PCList slot LoadPC_ into tempPC, the changes, SavePC_
// tests: ResetAdventuresTests
public static class RosterReset
{
    // the record's fields the reset zeroes, after the items (memset_ in this order: offset, bytes)
    private static readonly IReadOnlyList<(int At, int Bytes)> Cleared =
    [
        (0x1EA8, 0x300),        // the NPCs' script registers (MemberNpcBytes)
        (0x1CE6, 0x100),        // the quest flags
        (0x1DE6, 0xC0),         // the NPCs' attitudes
        (0x27AB, 0xF),          // the roles' marks
        (0x2794, 8),            // the guild ranks
        (0x279C, 0xF),          // the roles' levels
        (0x27C8, 0x20),         // guild purchase masks followed by 12 unnamed bytes
    ];

    private const int RoleLevelsAt = 0x279C;

    // the pack's slots the quest items are taken from: the pack, then the worn places (the natural weapons' four, 56 to 59, are made again)
    private const int PackEnd = Equipment.PackSlots, WornStart = Equipment.FirstWorn, NaturalWeapons = 4;

    /// <summary>Resets every listed member of <paramref name="roster"/> (a record whose slot word is not its slot is skipped, as the original's debug line does).</summary>
    // BUG: with switch G49 on (Fixed) the roles' levels (+0x279C, a former class's level) are kept: the manual says the reset leaves the characters untouched,
    // but the original zeroes them, so a member who changed class lost its former class and its levels' cost
    public static void Run(RosterFile roster, IReadOnlyList<ItemKind> kinds, Equipment equipment, ItemMaker maker, Core.RuleSets.GameRules? rules = null)
    {
        var keepsRoles = (rules ?? Core.RuleSets.GameRules.Classic).IsOn(Core.RuleSets.RuleSwitches.ResetKeepsFormerClasses);
        foreach (var slot in RosterRules.Listed(roster))
        {
            var member = roster.Read(slot);
            if (member.RosterSlot != slot)
            {
                continue;
            }
            member.HomeTown = 0;
            DropQuestItems(member, kinds);
            equipment.Wear(member);
            for (var n = 0; n < NaturalWeapons; n++)
            {
                maker.Make(member.Items[Equipment.FirstNatural + n], 1 + n, MakeMode.Whole);     // ItemToInv_(slot 56 + n, kind 1 + n, 1)
            }
            roster.WriteRecord(slot, member);
            roster.EditRecord(slot, record => ClearAdventureFields(record, keepsRoles));
        }
    }

    // C: only the item's kind word is zeroed (the other 84 bytes stay), for kinds whose flags (+0x98) have bit 0
    private static void DropQuestItems(PartyMember member, IReadOnlyList<ItemKind> kinds)
    {
        for (var s = 0; s < PartyMember.ItemCount; s++)
        {
            var item = member.Items[s];
            var questItem = item.Id > 0 && item.Id < kinds.Count && (kinds[item.Id].Flags & ItemKind.Bound) != 0;
            if ((s < PackEnd || s >= WornStart) && questItem)
            {
                item.Id = 0;
            }
        }
    }

    private static void ClearAdventureFields(byte[] record, bool keepsRoles)
    {
        foreach (var (at, bytes) in Cleared.Where(c => !keepsRoles || c.At != RoleLevelsAt))
        {
            Array.Clear(record, at, bytes);
        }
    }
}
