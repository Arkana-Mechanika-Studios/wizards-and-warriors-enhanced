using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Screens;
using WW.Core.Sound;

namespace WW.Core.Composition;

/// <summary>Use the readied spell or item on an active trap and acknowledge its effect on the member's controls.</summary>
// orig: ProcessChestSpell_ (d6spoke.c)
public sealed class ChestActions(WalkWorld world, IReadOnlyList<SpellFacts> spells)
{
    /// <summary>The interface that owns the member's remembered spells when a host has opened it.</summary>
    public ModeBalls? Modes { get; set; }

    /// <summary>True when the chest handled the click, including a refusal.</summary>
    public bool Click(int member, int tag)
    {
        var record = world.Inventory.Members[member]!;
        return Process(world.Items.Rules.IsActive(tag), world.Controls.Modes[member], world.Controls.Data[member], record, spells, world.Inventory.Kinds,
            spell => Cast(member, tag, spell, record), slot => Use(member, tag, slot, record), () => world.SoundCues.Play(InterfaceSounds.Refuse));
    }

    /// <summary>Decide whether the trap accepts the ready action, refuses it, or leaves the click to normal inspection.</summary>
    // orig: ProcessChestSpell_ (d6spoke.c)
    public static bool Process(bool active, int mode, int data, PartyMember member, IReadOnlyList<SpellFacts> spells, IReadOnlyList<ItemKind> kinds,
        Action<int> cast, Action<int> use, Action refuse)
    {
        if (!active)
        {
            return false;
        }
        if (mode == WalkClicks.SpellReadyMode && (uint)data < spells.Count && spells[data].Targeting == 9)
        {
            var spell = spells[data];
            if (member.Mana[spell.School] >= spell.ManaCost)
            {
                cast(data);
            }
            else
            {
                refuse();
            }
            return true;
        }
        if (mode != WalkClicks.UseItemReadyMode || (uint)data >= member.Items.Length || member.Items[data].Id == 0)
        {
            return false;
        }
        if (kinds[member.Items[data].Id].UseKind == 3)
        {
            use(data);
        }
        else
        {
            refuse();
        }
        return true;
    }

    // orig: NetMsg_CHESTSPELL_, ProcMsgCHESTSPELL_, ProcMsgCHESTSPELLACK_ (network.c); single player
    private void Cast(int member, int tag, int spell, PartyMember record)
    {
        var c = world.Creatures[member];
        if (c.Action > 1)
        {
            return;
        }
        world.Motion.PanelDirty[member] = true;
        world.Motion.ActionQueue[member] = world.Motion.ActionQueue[member] with { Action = -1 };
        c.CurrentSpell = spell;
        world.Deeds.Casting.StartSpell(member, tag);
        var ready = world.Controls.Data[member];
        if (world.Controls.Modes[member] == WalkClicks.SpellReadyMode && record.Mana[spells[ready].School] <= 0)
        {
            Modes?.AdvanceSpellMemory(member, 1);
            if (world.Controls.Data[member] == ready)
            {
                world.Controls.SetReadyMode(member, WalkClicks.FightReadyMode, 0, 1);
            }
        }
    }

    // orig: NetMsg_CHESTUSE_, ProcMsgCHESTUSE_, ProcMsgCHESTUSEACK_ (network.c); single player
    private void Use(int member, int tag, int slot, PartyMember record)
    {
        var c = world.Creatures[member];
        if (c.Action > 1)
        {
            return;
        }
        world.Motion.PanelDirty[member] = true;
        world.Motion.ActionQueue[member] = world.Motion.ActionQueue[member] with { Action = -1 };
        c.CurrentItem = slot;
        world.Deeds.Use.Use(member, tag);
        if (world.Controls.Modes[member] == WalkClicks.UseItemReadyMode && record.Items[slot].Id == 0)
        {
            record.Carried = (short)world.Inventory.Inventory.Load(record);
            c.CurrentItem = -1;
            world.Controls.Data[member] = -1;
            world.Controls.SetReadyMode(member, WalkClicks.FightReadyMode, 0, 1);
        }
    }
}
