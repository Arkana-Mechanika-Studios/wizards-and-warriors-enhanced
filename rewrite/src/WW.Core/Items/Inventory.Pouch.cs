using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Items;

/// <summary>
/// The slot a given resource takes (the Pouch, kind 95, the only kind of its category), by the rules the game plays with; and, with switch 2.2.4 on
/// (Fixed), what the member's pouches hold: its weight and its contents.
/// </summary>
// orig: GiveItemToPC_ (townsmit.c); the resource slot
public sealed partial class Inventory
{
    /// <summary>The rules the game plays with (Classic when none is given): <see cref="Give"/> asks the pouch's switch (1.1.21g, on in both presets).</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    /// <summary>What the game's pouches hold (the game's <see cref="RuleSets.GameExtras.Pouches"/>), or null where nothing is kept (a pouch then holds nothing).</summary>
    public PouchContents? Pouches { get; set; }

    /// <summary>Whether a pouch holds items: switch 2.2.4 on (Fixed) and the game's contents kept.</summary>
    public bool PouchesHold => GameRules.IsOn(RuleSets.RuleSwitches.PouchesHoldItems) && Pouches is not null;

    /// <summary>What a pouch holds, when the pouches hold items; else nothing (any other item holds nothing).</summary>
    // new: not in the original
    public IReadOnlyList<PouchItem> Contents(InventoryItem pouch) =>
        PouchesHold && pouch.Id != 0 && PouchRules.IsPouch(Kind(pouch.Id)) ? Pouches!.Of(pouch) : [];

    /// <summary>
    /// A pouch's contents leave it (a pouch dropped in a town, where the armory's list keeps kinds only): its entry goes and its key is cleared; what it held,
    /// in its order.
    /// </summary>
    // new: not in the original
    public IReadOnlyList<PouchItem> Empty(InventoryItem pouch)
    {
        var held = Contents(pouch);
        if (held.Count > 0)
        {
            Pouches!.ByKey.Remove(pouch.PouchKey);
            pouch.PouchKey = PouchContents.None;
        }
        return held;
    }

    /// <summary>
    /// A pouch's record leaves the game for good (its object gone from the world, its member struck off): what it holds goes too, unless a member's
    /// pouch or one of <paramref name="others"/> (the world's other items) still has its key.
    /// </summary>
    // new: not in the original; the save keeps no contents nothing can reach
    public void Release(InventoryItem gone, IEnumerable<InventoryItem?> others)
    {
        var key = gone.PouchKey;
        if (!PouchesHold || key == PouchContents.None || gone.Id == 0 || !PouchRules.IsPouch(Kind(gone.Id)))
        {
            return;
        }
        bool Keeps(InventoryItem? i) => i is not null && !ReferenceEquals(i, gone) && i.Id != 0 && i.PouchKey == key && PouchRules.IsPouch(Kind(i.Id));
        if (!party.Any(m => m is not null && m.Items.Any(Keeps)) && !others.Any(Keeps))
        {
            Pouches!.ByKey.Remove(key);
        }
    }

    // what the member's pouches hold weighs as if in the pack (the user's rule, 2026-12-10)
    private int PouchLoad(PartyMember member)
    {
        var sum = 0;
        for (var s = 0; s < PackSlots; s++)
        {
            if (member.Items[s].Id != 0)
            {
                sum += PouchRules.Weight(Contents(member.Items[s]), Kind);
            }
        }
        return sum;
    }

    // the original's loop for a resource is empty and leaves the slot at 56, the fist's: the pouch never shows and is lost at the next ReEquip_; switch
    // 1.1.21g (data-protecting, both presets) gives it a free pack slot as any other kind
    // orig: GiveItemToPC_ (townsmit.c)
    private int ResourceSlot(PartyMember member, int kind) =>
        GameRules.IsOn(RuleSets.RuleSwitches.PouchFromNpcToPack) ? FreeSlot(member, kind) : Equipment.FirstNatural;
}
