using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Creatures;

namespace WW.Core.Fight;

/// <summary>
/// What the fight's deeds call, answered by the C# where the C# ports it (the queue entries of a cast, an enchantment's end), by the item rules where
/// they are given (an item gone from a pack), and by the seams it wraps for the rest.
/// </summary>
// new: the composition of IFightDeedSeams over the functions ported (fight.md); each call stands where the original makes it
public sealed class PortedDeedSeams(IFightDeedWorldSeams inner, CastSpellQueue cast, Enchantments enchantments, Inventory? inventory = null) : IFightDeedSeams
{
    /// <inheritdoc/>
    public IAnimationSets Animations => inner.Animations;

    /// <inheritdoc/>
    public void WeaponSwapped(int mon, int item) => inner.WeaponSwapped(mon, item);

    /// <inheritdoc/>
    public void QuiverTold(int member) => inner.QuiverTold(member);

    /// <inheritdoc/>
    public void QuestFlagTold(int member, int flag) => inner.QuestFlagTold(member, flag);

    /// <inheritdoc/>
    public void SpiritDiesForGood(int mon) => inner.SpiritDiesForGood(mon);

    /// <inheritdoc/>
    public void NpcMessagesDropped(int npc) => inner.NpcMessagesDropped(npc);

    /// <inheritdoc/>
    public void NpcSaysGoodbye(int npc, int member) => inner.NpcSaysGoodbye(npc, member);

    /// <inheritdoc/>
    public void NpcAlone(int npc) => inner.NpcAlone(npc);

    /// <inheritdoc/>
    public void RidingInconsistent(RidingFault fault) => inner.RidingInconsistent(fault);

    /// <inheritdoc/>
    public bool SplitLanding(int mount, int rider, int kind, float room, float rise) => inner.SplitLanding(mount, rider, kind, room, rise);

    /// <inheritdoc/>
    public void DismountRefusedSound() => inner.DismountRefusedSound();

    /// <inheritdoc/>
    public void RemoveFromMount(int rider, int mount) => inner.RemoveFromMount(rider, mount);

    /// <inheritdoc/>
    public float ModelHeight(int mon) => inner.ModelHeight(mon);

    /// <inheritdoc/>
    public void MountStackTold(int mount) => inner.MountStackTold(mount);

    /// <inheritdoc/>
    public void DismountTold(int rider, int mount, int index) => inner.DismountTold(rider, mount, index);

    /// <inheritdoc/>
    public ICombatLog Log => inner.Log;

    /// <inheritdoc/>
    // orig: NetMsg_ZEROINVITEM_ (network.c); C# (Inventory.Remove: ProcMsgZEROINVITEM_ applied here) when the item rules are given
    public void ItemGone(int member, int slot)
    {
        if (inventory is not null)
        {
            inventory.Remove(member, slot);
        }
        else
        {
            inner.ItemGone(member, slot);
        }
    }

    /// <inheritdoc/>
    public void GiveItem(int member, int kind, int how, InventoryItem? item) => inner.GiveItem(member, kind, how, item);

    /// <inheritdoc/>
    public int NpcPrice(int npc, int kind) => inner.NpcPrice(npc, kind);

    /// <inheritdoc/>
    public void Fade(int mon, int direction, int level, int target, int period) => inner.Fade(mon, direction, level, target, period);

    /// <inheritdoc/>
    public void RemoveEnchant(int mon, int index) => enchantments.Remove(mon, index);

    /// <inheritdoc/>
    public void SpellNotFound(int id) => inner.SpellNotFound(id);

    /// <inheritdoc/>
    public void ArrowsDropped(int mon) => inner.ArrowsDropped(mon);

    /// <inheritdoc/>
    public int SpellAnimation(int mon, int sequence) => inner.SpellAnimation(mon, sequence);

    /// <inheritdoc/>
    public void CastSpell(int spell, int caster, int target) => cast.Cast(spell, caster, target);

    /// <inheritdoc/>
    public void PickLock(int mon, int target, int power) => inner.PickLock(mon, target, power);

    /// <inheritdoc/>
    public SmashProp PropAt(int slot) => inner.PropAt(slot);

    /// <inheritdoc/>
    public void SmashSound(int sound, int target, Vec3 at) => inner.SmashSound(sound, target, at);

    /// <inheritdoc/>
    public void CrateEffect(int effect, Vec3 from, Vec3 at) => inner.CrateEffect(effect, from, at);

    /// <inheritdoc/>
    public void PropRemoved(int slot) => inner.PropRemoved(slot);

    /// <inheritdoc/>
    public int LoadProp(int slot, int replacement) => inner.LoadProp(slot, replacement);

    /// <inheritdoc/>
    public void PropTold(int slot) => inner.PropTold(slot);

    /// <inheritdoc/>
    public void CrateTreasure(int attacker, int target, int spell) => inner.CrateTreasure(attacker, target, spell);

    /// <inheritdoc/>
    public int CastAnimation(int mon, int spell) => inner.CastAnimation(mon, spell);

    /// <inheritdoc/>
    public void FindAllyTarget(int mon, int range, int spellId) => inner.FindAllyTarget(mon, range, spellId);

    /// <inheritdoc/>
    public int LineHit(int mon, Vec3 from, Vec3 to) => inner.LineHit(mon, from, to);
}
