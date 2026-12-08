using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>What a member's click on a creature reads beyond the creature table, and what it sets off.</summary>
// new: the globals and the outside calls of ProcessAction_'s creature half (d6spoke.c)
public interface ICreatureClickSeams
{
    /// <summary>What the member holds ready (<c>gPCReadyMode</c>).</summary>
    // orig: _gPCReadyMode (d6glob.c)
    int ReadyMode(int member);

    /// <summary>What the member's ready thing may be aimed at (<c>gPCReadyTarg</c>): 1 not the member itself, 2 no creature.</summary>
    // orig: _gPCReadyTarg (d6glob.c)
    int ReadyTarget(int member);

    /// <summary>The ready thing's number (<c>gPCReadyData</c>): the spell, the item slot, the creature a trade is with.</summary>
    // orig: _gPCReadyData (d6glob.c)
    int ReadyData(int member);

    /// <summary>The member's special ability in use (<c>gPCSpecOpMode</c>), 0 to 4.</summary>
    // orig: _gPCSpecOpMode (d6glob.c)
    int SpecialMode(int member);

    /// <summary>The safe mode (<c>gSafeMode</c>): above 0 it guards the party's friends, above 1 even with the override held.</summary>
    // orig: _gSafeMode (d6glob.c)
    int SafeMode { get; }

    /// <summary>The safe mode's override is held (<c>gSafeModeOverride</c>).</summary>
    // orig: _gSafeModeOverride (d6glob.c)
    bool SafeModeOverride { get; }

    /// <summary>The party has turned on an NPC kind: bit 0x80 of its fourth mind byte (<c>gNpcMBits</c>).</summary>
    // orig: _gNpcMBits (npc.c); the byte +3 of the kind's four
    bool TurnedOn(int npcKind);

    /// <summary>Marks an NPC kind as turned on.</summary>
    // orig: _gNpcMBits (npc.c)
    void TurnOn(int npcKind);

    /// <summary>The item in a member's slot: its kind (pc +0x298 of the slot's 86 bytes) and the word its spell is found by (pc +0x2B8).</summary>
    // orig: _pc (d6glob.c); the member's items from +0x296, 86 bytes each
    (int Kind, int SpellWord) ItemInSlot(int member, int slot);

    /// <summary>Whether the member speaks its refusals (pc +0x2762, not 0).</summary>
    // orig: _pc (d6glob.c); the word +0x2762
    bool Speaks(int member);

    /// <summary>The member's reply owed to an NPC: whether one waits, and to whom (<c>PCReply</c>'s words +0 and +2).</summary>
    // orig: _PCReply (d6glob.c)
    (bool Waiting, int Npc) Reply(int member);

    /// <summary>Whether a spell is of kind 5 (the one that works on the dead): its record's byte +0x2C.</summary>
    // orig: _gSpellData (spells.c); 48 bytes a spell
    bool WorksOnTheDead(int spell);

    /// <summary>The item picked in the trade's list (<c>gShopItemList[gShopItemIDX]</c>), -1 none or when the list is empty.</summary>
    // orig: _gShopItemCount, _gShopItemIDX, _gShopItemList (d6spoke.c)
    int PickedShopItem { get; }

    /// <summary>The byte of the member's record a trade sends (pc +0x2761).</summary>
    // orig: _pc (d6glob.c); the byte +0x2761
    int TradeByte(int member);

    /// <summary>Whether a spell helps (1), harms (0) or is of another class.</summary>
    // orig: GoodBadMagic_ (combat.c) seam
    int SpellClass(int spell);

    /// <summary>The spell table's row of an item's spell (<c>ItemSpell_</c>).</summary>
    // new: the one service in place of the per-caller ItemSpell_ seam
    Items.IItemSpellIndex ItemSpells { get; }

    /// <summary>The pointer is on nothing and remembers nothing.</summary>
    // orig: ClearTarget_ (d6spoke.c); the same four stores, inlined
    void ClearTarget();

    /// <summary>The member is given the order to ride.</summary>
    // orig: PCOrdersMOUNT_ (pcorders.c) seam
    void OrderMount(int member, uint target);

    /// <summary>The member says its line 31 about the creature.</summary>
    // orig: PCTalkX_ (pctalk.c) seam; with 0x1F and MyName_ of the creature
    void SayCannot(int member, int creature);

    /// <summary>The refusal's sound.</summary>
    // orig: Audio__WavePlay_ (audioc.c) seam; sfxHandle[22]
    void Refuse();

    /// <summary>The member gives up the reply it owes.</summary>
    // orig: AbortReply_ (npc.c) seam
    void AbortReply(int member);

    /// <summary>The member takes a target.</summary>
    // orig: Monster_SetTarget_ (monster.c) seam; its third argument is 0
    void SetTarget(int member, int target);

    /// <summary>The member casts its ready spell at its target.</summary>
    // orig: NetMsg_SPELL_ (network.c) seam
    void Cast(int member, int target, int spell);

    /// <summary>The member uses its ready item on its target.</summary>
    // orig: NetMsg_USEITEM_ (network.c) seam
    void UseItem(int member, int target, int slot);

    /// <summary>The member attacks its target.</summary>
    // orig: NetMsg_FIGHT_ (network.c) seam
    void Fight(int member, int target);

    /// <summary>The member is given the order to drag a body.</summary>
    // orig: PCOrdersLATCHBODY_ (pcorders.c) seam
    void OrderLatchBody(int member, uint target);

    /// <summary>The member is given the order to give an item.</summary>
    // orig: PCOrdersGIVE_ (pcorders.c) seam
    void OrderGive(int member, uint target, int slot);

    /// <summary>The member talks to its target.</summary>
    // orig: SendTalk_ (d6spoke.c) seam
    void Talk(int member, int target);

    /// <summary>The member steals from its target.</summary>
    // orig: NetMsg_STEAL_ (network.c) seam
    void Steal(int member, int target);

    /// <summary>The member trades the picked item with the NPC.</summary>
    // orig: NetMsg_NPCBUYSELL_ (network.c) seam
    void Trade(int member, int npc, int tradeByte, int item);

    /// <summary>The member's special ability (0 to 2) at its target.</summary>
    // orig: NetMsg_SPECOP_ (network.c) seam
    void Special(int member, int target, int kind);

    /// <summary>The member's bite at its target.</summary>
    // orig: NetMsg_VBITE_ (network.c) seam
    void Bite(int member, int target);

    /// <summary>The member hides.</summary>
    // orig: NetMsg_HIDE_ (network.c) seam
    void Hide(int member);

    /// <summary>The member's ready thing is put away and it readies its weapon: no ready number, the fight mode, its ball and pointer, its panel, the lexicon cleared.</summary>
    // orig: SetPCReadyMode_, SetBallGlow_, SetActionCursor_ (d6spoke.c) seams; with gPartyU and gLexiClear set to 1
    void ReadyWeapon(int member);
}

/// <summary>
/// A member's click on a creature. A creature no longer in play only clears the pointer. Else the ready thing is classed (harms, helps, other) and tested: the
/// give pointer never acts; the drag tool only on the fallen; nothing on oneself that may not be; the safe mode guards members and the party's friends from
/// harm; an animal or ship is ridden instead; the dead take only the drag tool, a thief or the spell for the dead. A refused click sounds; an allowed one
/// gives up a reply owed to another, takes the target and does the ready thing.
/// </summary>
// orig: ProcessAction_ (d6spoke.c); as the original behaves and its jump tables
// tests: WW.FunctionTests Replay11bAdapters
public sealed class CreatureClick(CreatureTable creatures, ICreatureClickSeams seams)
{
    private const int Spell = 0x10, Item = 0x11, Weapon = 0x15, DragTool = 0x1E, Give = 0x1F, TalkMode = 0x21, StealMode = 0x22, TradeMode = 0x23, GivePointer = 0x24;
    private const int SpecialAbility = 0x46, PutAway = 0x47;
    private const int Harms = 0, Helps = 1, Trades = 6, Unclassed = -1, NeverAllowed = 9;
    private const int NotOneself = 1, NoCreature = 2;
    private const int LastHarmfulSpecial = 3, HideSpecial = 4, BiteSpecial = 3;
    private const byte Rideable = 0x40, Stationary = 0x80, Animal = 2;
    private const byte Vessel = 1;
    private const int Fallen = 2, Dead = 3;
    private const int Nobody = -1;

    /// <summary>
    /// Member <paramref name="member"/> clicks the creature in slot <paramref name="slot"/>, whose tag is <paramref name="tag"/>; <paramref name="how"/> is the
    /// caller's third argument, which stands as the ready thing's class where the click does not class it (the drag tool, a click on oneself): 9 refuses.
    /// </summary>
    public void Act(int member, int slot, uint tag, int how)
    {
        var target = creatures[slot];
        if (target.InUse == 0)
        {
            seams.ClearTarget();
            return;
        }
        var self = creatures[member];
        var mode = seams.ReadyMode(member);
        var allowed = Allowed(member, self, slot, target, tag, mode, how, out var done);
        if (done)
        {
            return;
        }
        if (!allowed)
        {
            seams.Refuse();
            return;
        }
        var (waiting, npc) = seams.Reply(member);
        if (waiting && slot != npc)
        {
            seams.AbortReply(member);
        }
        seams.SetTarget(member, slot);
        Do(member, self, tag, mode);
    }

    // whether the ready thing may be used on the creature; done: the click ended in another deed (a ride, a spoken refusal) or in nothing
    private bool Allowed(int member, Creature self, int slot, Creature target, uint tag, int mode, int how, out bool done)
    {
        done = false;
        if (mode == GivePointer)
        {
            return false;
        }
        if (mode == DragTool)
        {
            return target.DeathState != 0 && target.DeathState != Fallen && how != NeverAllowed;
        }
        if (slot == member)
        {
            return seams.ReadyTarget(member) != NotOneself && how != NeverAllowed;
        }
        var (kind, spell) = Class(member, self, mode);
        var allowed = true;
        if (slot < CreatureTable.PartySlots)
        {
            // a member: harm is kept off by the safe mode, unless it is at 1 and the override is held
            if (seams.SafeMode > 0 && kind == Harms && (seams.SafeMode > 1 || !seams.SafeModeOverride))
            {
                allowed = false;
            }
        }
        else
        {
            var type = target.Type!;
            if ((type.KindFlags & (Rideable | Stationary)) != 0)
            {
                done = true;
                return false;
            }
            if ((type.KindFlags & Animal) != 0 || (type.KindFlags2 & Vessel) != 0)
            {
                done = true;
                Ride(member, self, slot, target, tag);
                return false;
            }
            allowed = seams.SafeMode <= 0 || Friendly(target, kind);
        }
        if (seams.ReadyTarget(member) == NoCreature)
        {
            allowed = false;
        }
        // a dead creature takes only a thief or the spell that works on the dead (and the drag tool, above)
        if (target.DeathState >= Dead && mode != StealMode && (spell == Nobody || !seams.WorksOnTheDead(spell)))
        {
            allowed = false;
        }
        return allowed && kind != NeverAllowed;
    }

    // the ready thing's class and its spell: a spell's and an item's by their magic, a weapon, theft and the putting away harm, giving and talking help, a
    // trade is its own, a special ability harms unless it is hiding
    private (int Kind, int Spell) Class(int member, Creature self, int mode)
    {
        switch (mode)
        {
            case Spell:
                return (seams.SpellClass(self.CurrentSpell), self.CurrentSpell);
            case Item:
                var (kind, word) = seams.ItemInSlot(member, self.CurrentItem);
                if (kind == 0 || word <= 0)
                {
                    return (Unclassed, Nobody);
                }
                var spell = seams.ItemSpells.ItemSpell(word);
                return (seams.SpellClass(spell), spell);
            case Weapon or StealMode or PutAway:
                return (Harms, Nobody);
            case Give or TalkMode:
                return (Helps, Nobody);
            case TradeMode:
                return (Trades, Nobody);
            case SpecialAbility:
                var special = seams.SpecialMode(member);
                return (special is >= 0 and <= LastHarmfulSpecial ? Harms : special == HideSpecial ? Helps : Unclassed, Nobody);
            default:
                return (Unclassed, Nobody);
        }
    }

    // the safe mode with a creature that is not a member: an NPC the party has not turned on, and that talks to nobody, is kept from harm unless the override
    // is held (which turns the party on its kind); harm to any other NPC turns the party on its kind; what neither harms, helps nor trades needs the override
    private bool Friendly(Creature target, int kind)
    {
        var allowed = true;
        if (target.Npc is not null || target.Mind is not null)
        {
            int npcKind = target.Species;
            if (!seams.TurnedOn(npcKind) && (target.Npc?.TalkingTo ?? Nobody) == Nobody)
            {
                if (kind == Harms)
                {
                    if (seams.SafeModeOverride)
                    {
                        seams.TurnOn(npcKind);
                    }
                    else
                    {
                        allowed = false;
                    }
                }
            }
            else if (kind == Harms)
            {
                seams.TurnOn(npcKind);
            }
        }
        if (kind != Harms && kind != Helps && kind != Trades && !seams.SafeModeOverride)
        {
            allowed = false;
        }
        return allowed;
    }

    // an animal or a vessel is ridden: only from standing or walking; one that is not fallen, by a member that speaks, gets the member's refusal instead
    private void Ride(int member, Creature self, int slot, Creature target, uint tag)
    {
        if (self.Action is not (0 or 1))
        {
            return;
        }
        if (target.DeathState != Fallen && seams.Speaks(member))
        {
            seams.SayCannot(member, slot);
            return;
        }
        seams.OrderMount(member, tag);
    }

    // the ready thing done to the target the member took
    private void Do(int member, Creature self, uint tag, int mode)
    {
        switch (mode)
        {
            case Spell:
                seams.Cast(member, self.Target, seams.ReadyData(member));
                break;
            case Item:
                seams.UseItem(member, self.Target, seams.ReadyData(member));
                break;
            case Weapon:
                seams.Fight(member, self.Target);
                break;
            case DragTool:
                seams.OrderLatchBody(member, tag);
                break;
            case Give:
                seams.OrderGive(member, tag, seams.ReadyData(member));
                break;
            case TalkMode:
                seams.Talk(member, self.Target);
                break;
            case StealMode:
                seams.Steal(member, self.Target);
                break;
            case TradeMode:
                if (self.Target != seams.ReadyData(member) || seams.PickedShopItem == Nobody)
                {
                    seams.Refuse();
                    break;
                }
                seams.Trade(member, seams.ReadyData(member), seams.TradeByte(member), seams.PickedShopItem);
                break;
            case SpecialAbility:
                var special = seams.SpecialMode(member);
                if (special is >= 0 and < BiteSpecial)
                {
                    seams.Special(member, self.Target, special);
                }
                else if (special == BiteSpecial)
                {
                    seams.Bite(member, self.Target);
                }
                else if (special == HideSpecial)
                {
                    seams.Hide(member);
                }
                break;
            case PutAway:
                self.CurrentItem = Nobody;
                seams.ReadyWeapon(member);
                seams.Fight(member, self.Target);
                break;
        }
    }
}
