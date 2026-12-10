using WW.Core.Characters;
using WW.Core.Fight;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>The parchment's ready-mode word and the steal mode's theft (the rest of <see cref="WorldValues"/>).</summary>
// orig: DrawReadyData_ (d6spoke.c)
public sealed partial class WorldValues
{
    // the parchment's ready mode word; the special mode's is the special operation's name
    // orig: DrawReadyData_ (d6spoke.c); spokestr 5000 + n, the special operation's name at 5097 + gPCSpecOpMode
    private string ReadyWord(int member, int mode, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures, Func<int, string> Word)
    {
        var word = mode switch
        {
            FightMode => Word(FightWord),
            SpellMode => Word(MagicWord),
            UseMode => Word(UseWord),
            UseAllMode => Word(GiveWord),
            GuardMode => Word(CarryWord),
            StealMode => Word(StealWord),
            InspectMode => InspectWord(member, texts, pictures, Word),
            MapMode => Word(MapWord),
            ShopMode => Word(TradeWord),
            _ => "",
        };
        if (mode == SpecialMode)
        {
            word = Word(SpecialWords + Math.Clamp(special(member), 0, 4));      // the special operation's name (spokestr 97 + gPCSpecOpMode)
        }
        return word;
    }

    // the theft the steal mode shows for 5 seconds: the item's icon and name and its count (a stack's, or the gold's amount)
    // orig: DrawReadyData_ (d6spoke.c)
    // C: gPCStealSlot 0 is the gold (the kind read from slot 0), above 0 the slot (gone if its kind is no longer gPCStealData), below 0 the kind alone
    // orig: DrawReadyData_'s steal mode (d6spoke.c)
    // as the original behaves: the name is ItemName_(member, kind, slot) for a pack slot: that slot's entry, read when drawn, decides (its flags 4/8
    // and own name), so a found item not yet identified shows the kind's unknown name, and once the item has left the slot whatever entry sits there
    // decides, as in the original; gold and a slot below 0 keep the kind's name. The count is in font 2 under the icon
    private void Stolen(int member, PartyMember pc, Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<PanelPicture>> pictures)
    {
        var controls = world.Controls;
        var (slot, data) = (controls.StealSlot[member], controls.StealData[member]);
        var kept = slot > 0 && slot < pc.Items.Length && pc.Items[slot].Id == data;         // else the item has left the slot: its kind alone shows
        var kindId = slot == 0 ? pc.Items[0].Id : data;
        if (kindId <= 0 || Kind(kindId) is not { } kind)
        {
            return;
        }
        pictures["ready.icon"] = [new("item", kind.Icon)];
        // Fixed (P-steal): once the stolen item has left its slot, its kind's unknown name, never the entry now in the slot
        texts["ready.name"] = slot > 0 && slot < pc.Items.Length
            ? System.Text.Encoding.Latin1.GetString(!kept && world.GameRules.IsOn(WW.Core.RuleSets.RuleSwitches.StolenNameOwnEntry)
                ? WW.Core.Items.ItemNames.Text(WW.Core.Items.ShownName.Unknown, kind, null)
                : WW.Core.Items.ItemNames.Text(WW.Core.Items.ItemNames.OfSlot(pc, slot), kind, pc.Items[slot]))
            : NameOf(kindId);
        if (slot == 0)
        {
            texts["ready.count"] = data.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        else if (kept && (kind.Flags & ItemKind.Stacks) != 0)
        {
            texts["ready.count"] = pc.Items[slot].Charges.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
