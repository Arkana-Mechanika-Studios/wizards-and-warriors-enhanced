using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>The guildmaster's script's calls on the party: items, gold, traits, spells, levels and the gear a new role may not use.</summary>
// orig: GMExecuteCode_ (guild.c); the calls of its handlers
public sealed partial class BuildingTalk
{
    /// <inheritdoc/>
    // orig: GMExecuteCode_ (guild.c); GIVEITEM: GiveItemToPC_(&lpc[PCNUM], -1, item, 1, 0, &slot): made whole (it was a handed instance)
    public void GiveItem(PartyMember member, int item) => _inventory.Give(member, Inventory.None, item, ItemSource.Whole, null, out _);

    /// <inheritdoc/>
    public void TakeItem(PartyMember member, int item) => _inventory.Take(member, Inventory.None, item);

    /// <inheritdoc/>
    // orig: TakeQTYFromPC_ (townsmit.c); C# ItemQuantities
    public void TakeQuantity(PartyMember member, int item, int count) => ItemQuantities.Take(member, _inventory.Maker.Kinds, item, count, _inventory.Load);

    /// <inheritdoc/>
    public void GiveGold(PartyMember member, int gold) => _inventory.GiveGold(member, Inventory.None, gold);

    /// <inheritdoc/>
    public void TakeGold(PartyMember member, int gold) => _inventory.TakeGold(member, Inventory.None, gold);

    /// <inheritdoc/>
    public int ItemSlot(PartyMember member, int item) => Inventory.Find(member, item);

    /// <inheritdoc/>
    // orig: PCHaveQTY_ (townsmit.c); C# ItemQuantities
    public int Quantity(PartyMember member, int item) => ItemQuantities.Count(member, _inventory.Maker.Kinds, item);

    /// <inheritdoc/>
    public bool HasTrait(PartyMember member, int trait) => member.HasTrait((Trait)trait);

    /// <inheritdoc/>
    // orig: GivePCTrait_ (pcskill.c); C# (PartyTraits.Give)
    public void GiveTrait(PartyMember member, int trait) => Composition.PartyTraits.Give(member, trait);

    /// <inheritdoc/>
    public void TakeTrait(PartyMember member, int trait) => Levels.TakeTrait(member, trait);

    /// <inheritdoc/>
    public bool HasSpell(PartyMember member, int spell) => _levels.Knows(member, spell);

    /// <inheritdoc/>
    public void LearnSpell(PartyMember member, int spell) => ItemUse.LearnSpell(member, _spells, spell);

    /// <inheritdoc/>
    public void ForgetSpell(PartyMember member, int spell) => _levels.Forget(member, spell);

    /// <inheritdoc/>
    public int SkillLevel(PartyMember member, int skill) => member.SkillLevel((Skill)skill);

    /// <inheritdoc/>
    public int RoleTrait(PartyMember member) => Levels.RoleTrait(member);

    /// <inheritdoc/>
    // orig: GMExecuteCode_ (guild.c); its CurrentPCLevel_ call with 1 (capped at the member's own level); C# (Levels.ReachedLevel)
    public void Relevel(PartyMember member) => _levels.ReachedLevel(member, true);

    /// <inheritdoc/>
    // orig: RemoveAllRestrictedItems_ (townsmit.c); C# RestrictedItems; each item's line queued as the combat messages are (QueueCombatMsg_)
    public void DropRestricted(PartyMember member, int slot)
    {
        foreach (var line in _restricted.RemoveAll(member))
        {
            _combat.Said(line);
            Display($"{TextColour}{line}", slot, 0, 0, 0);
        }
    }
}
