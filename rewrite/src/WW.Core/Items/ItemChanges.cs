using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>What changing an item in place calls that is not the item rules': the ready mode and the cursor.</summary>
// new: the seams of ItemChanges, by the original callee or global each stands for
public interface IItemChangeSeams
{
    /// <summary>The player at this machine (<c>gLocalPlayer</c>).</summary>
    int LocalPlayer { get; }

    /// <summary>A member's ready mode (<c>gPCReadyMode</c>): 17 an item readied.</summary>
    // orig: _gPCReadyMode seam: the party's controls
    int ReadyMode(int member);

    /// <summary>What the ready mode holds (<c>gPCReadyData</c>): the readied item's slot.</summary>
    // orig: _gPCReadyData seam: the party's controls
    int ReadyData(int member);

    /// <summary>The ready mode is set again (the mode, the slot, whether its spell needs a target).</summary>
    // orig: SetPCReadyMode_ seam: the party's controls
    void SetReadyMode(int member, int mode, int slot, int needsTarget);

    /// <summary>The member the player commands (<c>gPCaop</c>).</summary>
    int ActiveMember { get; }

    /// <summary>The active member's action cursor is chosen again.</summary>
    // orig: SetActionCursor_ seam: the cursor
    void ActionCursor(int member);
}

/// <summary>An item in a member's pack becomes another kind where it lies (made whole, with the charges the message carries), and a readied item is readied again.</summary>
// orig: ProcMsgI2ITEM_ (network.c); as the original behaves; tests: WW.FunctionTests DragAdapters
public sealed class ItemChanges(IReadOnlyList<ItemKind> kinds, IReadOnlyList<SpellPlace> spells, CreatureTable table, Party party, ItemMaker maker, SpellRules spellRules,
    KillBook book, IItemChangeSeams seams)
{
    private const int ItemReady = 17;

    /// <summary>
    /// The item in a slot, when it is of the kind named, becomes the new kind (made whole) with the charges given; when this machine's member has it readied,
    /// it is readied again (a spell's wand with its spell's target need; an item that is used, plainly) and its panel redrawn; the active member's cursor follows.
    /// </summary>
    // orig: ProcMsgI2ITEM_ (network.c); as the original behaves; C: a slot of -1 is nothing; the instance's spell is its word +0x20, the kind's use its byte +0x3C
    public void Change(int member, int slot, int kind, int newKind, int charges)
    {
        if (slot == -1)
        {
            return;
        }
        var pc = party[member]!;
        var it = pc.Items[slot];
        if (it.Id != kind)
        {
            return;
        }
        maker.Make(it, newKind, MakeMode.Whole);
        it.Charges = charges;
        if (pc.Player != seams.LocalPlayer || seams.ReadyMode(member) != ItemReady || slot != seams.ReadyData(member))
        {
            return;
        }
        if (it.Spell <= 0)
        {
            if (kinds[it.Id].UseKind != 0)
            {
                table[member].CurrentItem = slot;
                seams.SetReadyMode(member, ItemReady, slot, 0);
                book.PanelStale[member] = true;
            }
        }
        else
        {
            var row = spellRules.ItemSpell(it.Spell);
            if (row != -1)
            {
                table[member].CurrentItem = slot;
                seams.SetReadyMode(member, ItemReady, slot, spells[row].NeedsTarget);
                book.PanelStale[member] = true;
            }
        }
        if (member == seams.ActiveMember)
        {
            seams.ActionCursor(member);
        }
    }
}
