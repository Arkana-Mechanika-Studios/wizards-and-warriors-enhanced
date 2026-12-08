using WW.Core.Fight;
using WW.Core.Interface;
using WW.Core.PartyMovement;
using WW.Core.Screens;
using WW.Core.Composition;

namespace WW.Runner.Screens;

/// <summary>
/// The walk's state as the pointer rules read it (<see cref="PointerRules"/>), read only. The pointer is drawing: nothing here changes the game, and the frame's
/// hash does not see it.
/// </summary>
/// <param name="world">The walk's world.</param>
/// <param name="spells">The spell table's rows (<c>gSpellData</c>).</param>
/// <param name="modes">The mode balls (the special operations).</param>
// new: the globals SetActionCursor_ and TargetPointerType_ (d6spoke.c) read, from the walk's C# state
public sealed class WalkPointerFacts(WalkWorld world, IReadOnlyList<SpellFacts> spells, ModeBalls modes) : IPointerFacts
{
    private const uint Fought = 0x80000000;
    private const int NoPartner = -1, CreatureSpells = 1000;

    /// <inheritdoc/>
    public int ReadyMode(int member) => world.Controls.Modes[member];

    /// <inheritdoc/>
    public int SpecialOperation(int member) => modes.SpecialOperation[member];

    /// <inheritdoc/>
    public int ReadyTarget(int member) => world.Controls.Targets[member];

    /// <inheritdoc/>
    public int SafeMode => world.Clicks?.World?.SafeMode() ?? 0;

    /// <inheritdoc/>
    public bool SafeModeOverride => world.Controls.SafeModeOverride;

    /// <inheritdoc/>
    public int ReadySpellRow(int member) => world.Creatures[member].CurrentSpell;

    /// <inheritdoc/>
    public int ReadyItemSlot(int member) => world.Creatures[member].CurrentItem;

    /// <inheritdoc/>
    public (int Kind, int Spell) Item(int member, int slot) =>
        world.Inventory.Members[member] is { } m && (uint)slot < (uint)m.Items.Length ? (m.Items[slot].Id, m.Items[slot].Spell) : (0, 0);

    /// <inheritdoc/>
    public int ItemSpellRow(int spellId)
    {
        if (spellId >= CreatureSpells)
        {
            return spellId;
        }
        for (var row = 0; row < spells.Count; row++)
        {
            if (spells[row].Id == spellId)
            {
                return row;
            }
        }
        return -1;
    }

    /// <inheritdoc/>
    public int Targeting(int row) => (uint)row < (uint)spells.Count ? spells[row].Targeting : 0;

    /// <inheritdoc/>
    public TargetCreature Creature(int slot)
    {
        if ((uint)slot >= (uint)world.Creatures.Count)
        {
            return default;
        }
        var c = world.Creatures[slot];
        var bits = world.Npcs.Npc.MindBits;
        // C: a creature with a species has its NPC record (+0x118); one the walk made has none and talks to nobody, as a fresh record (WalkClicks.MayStrike)
        var atPeace = c.Species > 0 && c.Species < bits.Length && (bits[c.Species] & Fought) == 0 && (c.Npc?.TalkingTo ?? NoPartner) == NoPartner;
        return new TargetCreature(c.Type?.KindFlags ?? 0, c.Type?.KindFlags2 ?? 0, c.DeathState, atPeace);
    }

    /// <inheritdoc/>
    public PropKind? Prop(int objectSlot) => world.Clicks is Core.Events.ITargetActionSeams seams ? seams.Prop(objectSlot) : null;

    /// <inheritdoc/>
    public bool EntityNamed(uint target) => world.EntityNamed(target);
}
