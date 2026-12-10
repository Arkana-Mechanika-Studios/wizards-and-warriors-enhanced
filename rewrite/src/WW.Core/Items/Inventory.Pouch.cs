using WW.Core.Characters;

namespace WW.Core.Items;

/// <summary>The slot a given resource takes (the Pouch, kind 95, the only kind of its category), by the rules the game plays with.</summary>
// orig: GiveItemToPC_ (townsmit.c); the resource slot
public sealed partial class Inventory
{
    /// <summary>The rules the game plays with (Classic when none is given): <see cref="Give"/> asks the pouch's switch (1.1.21g, on in both presets).</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    // the original's loop for a resource is empty and leaves the slot at 56, the fist's: the pouch never shows and is lost at the next ReEquip_; switch
    // 1.1.21g (data-protecting, both presets) gives it a free pack slot as any other kind
    // orig: GiveItemToPC_ (townsmit.c)
    private int ResourceSlot(PartyMember member, int kind) =>
        GameRules.IsOn(RuleSets.RuleSwitches.PouchFromNpcToPack) ? FreeSlot(member, kind) : Equipment.FirstNatural;
}
