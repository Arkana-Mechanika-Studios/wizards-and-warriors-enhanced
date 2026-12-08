using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.PartyMovement;

namespace WW.Core.Creatures;

/// <summary>
/// What a party member's turn checks and keeps up besides moving: the vampire's boon by the time of day, the fletcher's arrows, and whether the deed it has
/// queued still has a fitting target.
/// </summary>
// orig: SetVampireBoon_, FletchArrows_, InvalidAction_ (monster.c); as the original behaves; tests: WW.FunctionTests AiAdaptersC
public sealed class MemberUpkeep(CreatureTable creatures, Party party, PartyMotion motion, CharacterSheet sheet, IReadOnlyList<ItemKind> kinds,
    IReadOnlyList<SpellFacts> spells, ICreatureAiSeams seams)
{
    // the vampire's trait (HasTrait_ 0x2B)

    // the fletcher fills the ammunition in ready slot 4 (pc +0x1CD4: the original reads the high word of +0x1CD2) up to 50 arrows
    private const int PouchSlot = 4, MostArrows = 50;

    // the deeds whose target need not be alive and able (they always check out), the spell and item deeds, and the targeting of the spells that want a body
    private const int TimerOn = 1;

    private const int CastDeed = 0x10, UseDeed = 0x11, NoSpell = -1, CreatureSpells = 1000, RaisesTheDead = 5;

    /// <summary>The boon each member's vampirism gives now (<c>gPCVampireBoon</c>): added to four of its fighting scores.</summary>
    // orig: _gPCVampireBoon (monster.c)
    public int[] VampireBoon { get; } = new int[Party.Size];

    /// <summary>
    /// A vampire's boon follows the time of day: 0 from 600 to 700 and from 1,800 to 2,000, -2 to 900 and from 1,700, -4 by day, +3 at night. When it changes,
    /// the old boon comes off its might, agility, damage and quickness and the new one goes on, and the network is told. Only the machine with the rules does it.
    /// </summary>
    /// <param name="member">The member.</param>
    /// <param name="worldClock">The time of day (<c>gWorldClock</c>), compared unsigned.</param>
    /// <param name="authority">This machine runs the rules.</param>
    // orig: SetVampireBoon_ (monster.c); as the original behaves
    // C: the scores are words: the old boon's low word is taken off, the new one's added
    public void Vampire(int member, uint worldClock, bool authority)
    {
        if (!authority || !sheet.HasTrait(member, (int)Trait.Vampirism))
        {
            return;
        }
        var old = VampireBoon[member];
        VampireBoon[member] = worldClock switch
        {
            >= 600 and < 700 => 0,
            >= 700 and < 900 => -2,
            >= 900 and < 1700 => -4,
            >= 1700 and < 1800 => -2,
            >= 1800 and < 2000 => 0,
            _ => 3,
        };
        var boon = VampireBoon[member];
        if (old == boon)
        {
            return;
        }
        var c = creatures[member];
        c.Might = unchecked((short)(c.Might - old + boon));
        c.Agility = unchecked((short)(c.Agility - old + boon));
        c.DamageBonus = unchecked((short)(c.DamageBonus - old + boon));
        c.Quickness = unchecked((short)(c.Quickness - old + boon));
        seams.NetState(member);
    }

    /// <summary>A fletcher's readied ammunition (ready slot 4) grows by one, up to 50; the network is told. Only the machine with the rules does it.</summary>
    // orig: FletchArrows_ (monster.c); as the original behaves
    public void Fletch(int member, bool authority)
    {
        if (!authority)
        {
            return;
        }
        var pc = party[member]!;
        var slot = pc.Ready[PouchSlot];
        if (slot == -1)
        {
            return;
        }
        var item = pc.Items[slot];
        if (item.Id == 0 || kinds[item.Id].Category != ItemKind.Ammunition || item.Charges >= MostArrows)
        {
            return;
        }
        item.Charges++;
        seams.NetCharges(member);
    }

    /// <summary>
    /// The member's upkeep in its turn on the machine with the rules: a vampire's boon, a fletcher's arrows when the minute ticked, and the clock of a member
    /// whose timer is on and who wears nothing (its bare counter gains the game seconds the last update added).
    /// </summary>
    /// <param name="member">The member.</param>
    /// <param name="worldClock">The time of day (<c>gWorldClock</c>).</param>
    /// <param name="fletchTick">The minute tick for arrows (<c>gFletchArrowFlag</c>).</param>
    /// <param name="secondsElapsed">The game seconds the last update added (<c>gWorldClockSecondsElapsed</c>).</param>
    // orig: MonsterUpdatePC_ (monster.c); as the original behaves; the multiplayer tail (NetMsg_PCGAMEREG_) is left out
    public void Run(int member, uint worldClock, bool fletchTick, int secondsElapsed)
    {
        Vampire(member, worldClock, true);
        if (fletchTick && sheet.HasTrait(member, (int)Trait.Fletchery))
        {
            Fletch(member, true);
        }
        var pc = party[member]!;
        if ((pc.CountFlags & TimerOn) != 0 && Items.Inventory.WearsNothing(pc) != 0)
        {
            pc.BareCounter += secondsElapsed;
        }
    }

    /// <summary>
    /// Whether the member's queued deed has lost its target: 0 when it may go ahead, -1 when not. A target out of play, dying or gone (its flag 2) is lost, but for a
    /// spell (cast or from an item) that wants a body to raise, for which only such a target will do. Five deeds (0x15, 0x19, 0x1D, 0x22, 0x46) are judged by
    /// their target alone, without looking for a spell.
    /// </summary>
    // orig: InvalidAction_ (monster.c); as the original behaves
    public int Invalid(int member)
    {
        var q = motion.ActionQueue[member];
        var target = creatures[q.Target];
        var lost = target.InUse == 0 || target.DeathState >= DeathStates.Dead || (target.AiFlags & CreatureFlags.Gone) != 0;
        if (q.Action is 0x22 or 0x15 or 0x1D or 0x19 or 0x46)
        {
            return lost ? -1 : 0;
        }
        var spell = NoSpell;
        if (q.Action == CastDeed)
        {
            spell = q.Argument;
        }
        else if (q.Action == UseDeed)
        {
            var item = party[member]!.Items[q.Argument];
            if (item.Id != 0)
            {
                spell = seams.ItemSpells.ItemSpell(item.Spell);
            }
        }
        if (spell != NoSpell && spell < CreatureSpells && spells[spell].Targeting == RaisesTheDead)
        {
            return lost ? 0 : -1;
        }
        return lost ? -1 : 0;
    }
}
