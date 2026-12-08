using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.World;

namespace WW.Core.Items;

/// <summary>How an item reached a member, as the giving message names it: what the member says and which line is written.</summary>
// orig: ProcMsgGIVEITEMTOPC_ (network.c); the message's word +0xC
public enum Receipt
{
    /// <summary>Picked up.</summary>
    PickedUp = 0,
    /// <summary>The second way of picking up (meaning UNCERTAIN).</summary>
    Taken = 1,
    /// <summary>Stolen: what was stolen is shown for 5 seconds.</summary>
    Stolen = 2,
    /// <summary>Given by another member.</summary>
    Given = 3,
    /// <summary>Returned (a thrown weapon that came back): worn again at once.</summary>
    Returned = 4,
}

/// <summary>What the item deeds call that is not the item rules'.</summary>
// new: the seams of ItemDeeds, by the original callee each stands for
public interface IItemDeedSeams
{
    /// <summary>The time a deed takes for the creature (the fight's ramp time).</summary>
    // orig: MonsterRampTime_ (monster.c) seam: the fight's (FightRules.RampTime when wired)
    int RampTime(int mon);

    /// <summary>The player at this machine (<c>gLocalPlayer</c>).</summary>
    // orig: _gLocalPlayer seam: the network
    int LocalPlayer { get; }

    /// <summary>The giving message is sent to the member's own machine (another player's member).</summary>
    // orig: Network_Send_ (network.c) seam: the network (multiplayer)
    void SendGift(int member, int kind, Receipt how, InventoryItem? instance);

    /// <summary>The speed of game time (<c>UserPhaseMult</c>).</summary>
    // orig: _UserPhaseMult seam: the frame's
    float PhaseMultiplier { get; }

    /// <summary>A pick-up of the second way is noted (the byte is set; meaning UNCERTAIN).</summary>
    // orig: OpGetItem_ (combat.c) seam; it sets the byte, whose reader is not known
    void NoteTaken();

    /// <summary>The level's occupied places that hold an object are freed (<c>WOccupied</c>, 16 per spoke).</summary>
    // orig: _WOccupied seam: the level's saved state (events)
    void FreeOccupied(int slot);

    /// <summary>An object's extension that is an item is removed when it has one.</summary>
    // orig: FindObjExtItem_ (objext.c), NetMsg_DELOEXT_ (network.c) seam: the object extensions
    void RemoveItemExtension(int slot);

    /// <summary>A terrain object is removed from the world.</summary>
    // orig: NetMsg_DELTERROBJ_ (network.c) seam: the objects
    void RemoveObject(int slot);

    /// <summary>A creature takes back the item it threw (its object grows again); false when it cannot.</summary>
    // orig: RegrowAttachItem_ (combat.c) seam: the item objects
    bool Regrow(int mon, int kind);

    /// <summary>The animation sets: the giver's ready sequence and its playing.</summary>
    // new: the one service in place of the per-caller asets.c seams
    IAnimationSets Animations { get; }

    /// <summary>An NPC is offered an item; whether it takes it.</summary>
    // orig: NPCGiveItem_ (npc.c) seam: NPCs
    bool OfferToNpc(int npc, int giver, int slot);

    /// <summary>The giving deed's line (the giver, the item, what the receiver did).</summary>
    // orig: ItemName_, MyName_, sprintf_, NetMsg_COMBMSG_ (network.c) seam: messages
    void GiveLine(int giver, int receiver, int kind, GiveLine line);

    /// <summary>What a received item makes the member say and which line is written.</summary>
    // orig: PCTalk_, PCTalkX_, ItemName_, LPrefixString_, sprintf_, QueueCombatMsg_ (combat.c) seam: speech and messages
    void ReceiptLine(int member, Receipt receipt, int kind, int slot, int gold);

    /// <summary>What was stolen is shown (the steal's slot, its kind or gold, 5 seconds; the active member's screen is cleared).</summary>
    // orig: _gPCStealSlot, _gPCStealData, _gPCStealTime, _gLexiClear seam: the status screen
    void ShowStolen(int member, int slot, int what);

    /// <summary>A returned item is worn again.</summary>
    // orig: NetMsg_EQITEM_ (network.c) seam: the network (its handler is the equipment's)
    void WearAgain(int member, int kind, int slot);
}

/// <summary>Which line the giving deed writes.</summary>
// orig: OpGiveItem_ (combat.c); the text pointers
public enum GiveLine
{
    /// <summary>A member gives (0xB061F8).</summary>
    MemberGives,
    /// <summary>A creature gives (0xB061FC).</summary>
    CreatureGives,
    /// <summary>The NPC refuses (0xB06200).</summary>
    Refused,
    /// <summary>A creature that is no NPC takes nothing (0xB06204).</summary>
    NotWanted,
}

/// <summary>
/// The deeds that move items between the world and the party: picking one up, a thrown weapon coming back, handing one to another member or an NPC; and the
/// member's side of receiving one (the network's giving message applied here).
/// </summary>
// orig: OpGetItem_, OpReturnItem_, OpGiveItem_ (combat.c), NetMsg_GIVEITEMTOPC_
// orig: ProcMsgGIVEITEMTOPC_ (network.c)
// as the original behaves; tests: WW.FunctionTests DeedItemAdapters
public sealed class ItemDeeds(LevelObjects objects, CreatureTable table, Party party, Inventory inventory, IInventorySeams inventorySeams, IItemDeedSeams seams)
{
    private const ushort Giving = 15;
    private const int TakenWay = 1, GiveSequence = 47, NoItem = -1, NoReceiver = -1;
    private const float PhaseScale = 1e-4f;

    /// <summary>
    /// The member picks up the item object in a slot (when idle or walking and the object is an item): it is busy for its ramp time, the place it held is
    /// freed, the item (with the instance the object keeps) is given to it, and the object goes.
    /// </summary>
    // orig: OpGetItem_ (combat.c); as the original behaves; C: the wait is ramp * (UserPhaseMult * 1e-4f) chopped as a 64-bit integer, its low word kept
    public void GetItem(int member, int slot, int how)
    {
        var c = table[member];
        if (c.Action is not (CreatureAction.Ready or CreatureAction.Walking) || objects[slot] is not { } o)
        {
            return;
        }
        var kind = objects.Data[slot];
        if (kind == 0)
        {
            return;
        }
        c.Action = CreatureAction.Waiting;
        var ramp = seams.RampTime(member);
        c.ActionArg = (short)CreatureAction.Waiting;
        c.PhaseClock = (uint)X87.ChopLowWord((double)ramp * ((double)seams.PhaseMultiplier * PhaseScale));
        c.Gait = 0;
        if (how == TakenWay)
        {
            seams.NoteTaken();
        }
        seams.FreeOccupied(slot);
        Hand(member, kind, Receipt.PickedUp, o.KeptInstance);
        seams.RemoveItemExtension(slot);
        seams.RemoveObject(slot);
    }

    /// <summary>A thrown weapon's object comes back to its thrower: a creature grows it again (when it cannot, nothing more), a member receives it to wear again; the object goes.</summary>
    // orig: OpReturnItem_ (combat.c); as the original behaves
    public void ReturnItem(int mon, int tag)
    {
        if (!ObjectRef.Of(tag).IsItem)
        {
            return;
        }
        var slot = ObjectRef.Of(tag).Index;
        if (objects[slot] is not { } o)
        {
            return;
        }
        var kind = objects.Data[slot];
        if (kind == 0)
        {
            return;
        }
        if (mon >= Party.Size)
        {
            if (!seams.Regrow(mon, kind))
            {
                return;
            }
        }
        else
        {
            Hand(mon, kind, Receipt.Returned, o.KeptInstance);
        }
        seams.RemoveObject(slot);
    }

    /// <summary>
    /// A creature hands its current item to another (idle or walking, the receiver in use and not dying): it plays its giving sequence; a member receives
    /// the item and the giver's slot is emptied; an NPC may take it; another creature takes nothing. The line is written.
    /// </summary>
    // orig: OpGiveItem_ (combat.c); as the original behaves; C: the giving set is asked for twice; a creature's current item is a kind, a member's a slot
    public void GiveItem(int giver, int receiver, int target)
    {
        if (receiver == NoReceiver || table[receiver].InUse == 0)
        {
            return;
        }
        var g = table[giver];
        if (g.Action is not (CreatureAction.Ready or CreatureAction.Walking) || table[receiver].DeathState != 0 || target == -1 || g.CurrentItem == NoItem)
        {
            return;
        }
        var set = seams.Animations.ReadyAnimation(giver, GiveSequence);
        int kind, slot;
        if (giver < Party.Size)
        {
            slot = g.CurrentItem;
            kind = party[giver]!.Items[slot].Id;
        }
        else
        {
            kind = g.CurrentItem;
            slot = 0;
        }
        var line = giver < Party.Size ? Items.GiveLine.MemberGives : Items.GiveLine.CreatureGives;
        g.Action = Giving;
        g.ActionArg = (short)Giving;
        g.Gait = (short)g.CurrentItem;
        g.ActionAnimation = (short)set;
        seams.Animations.PlayAnimation(giver, set, seams.Animations.ReadyAnimation(giver, GiveSequence), -1, -1);
        if (receiver < Party.Size)
        {
            Hand(receiver, kind, Receipt.Given, party[giver]!.Items[slot].Copy());
            inventory.Remove(giver, slot);
        }
        else if (table[receiver].Npc is not null)
        {
            if (!seams.OfferToNpc(receiver, giver, slot))
            {
                line = Items.GiveLine.Refused;
            }
        }
        else
        {
            line = Items.GiveLine.NotWanted;
        }
        seams.GiveLine(giver, receiver, kind, line);
    }

    // orig: NetMsg_GIVEITEMTOPC_ (network.c); as the original behaves: this machine's member receives it at once (else it is sent; multiplayer)
    internal void Hand(int member, int kind, Receipt how, InventoryItem? instance)
    {
        if (party[member]!.Player == seams.LocalPlayer)
        {
            Receive(member, kind, how, instance);
        }
        else
        {
            seams.SendGift(member, kind, how, instance);
        }
    }

    /// <summary>
    /// A member receives an item (with this machine's player in the world): it is given (an instance handed on, else found); gold or a slot is told, and
    /// what it says, the line, a theft's display or wearing a returned item follow the way it came.
    /// </summary>
    // orig: ProcMsgGIVEITEMTOPC_ (network.c); as the original behaves; C: a record that is not the local player's is only a debug line
    public void Receive(int member, int kind, Receipt how, InventoryItem? instance)
    {
        if (!inventorySeams.LocalPlayerInWorld())
        {
            return;
        }
        var pc = party[member]!;
        var slot = inventory.Give(pc, member, kind, instance is null ? ItemSource.Found : ItemSource.Handed, instance, out var gold);
        if (gold > 0)
        {
            if (slot >= 0)
            {
                inventorySeams.TellItem(member, slot);
            }
            if (how == Receipt.Stolen)
            {
                seams.ShowStolen(member, 0, gold);
            }
            if (how <= Receipt.Returned)
            {
                seams.ReceiptLine(member, how, kind, slot, gold);
            }
            return;
        }
        if (slot >= 0)
        {
            inventorySeams.TellItem(member, slot);
        }
        if (how == Receipt.Stolen)
        {
            seams.ShowStolen(member, slot, kind);
        }
        if (how <= Receipt.Returned)
        {
            seams.ReceiptLine(member, how, kind, slot, 0);
        }
        if (how == Receipt.Returned && slot >= 0)
        {
            seams.WearAgain(member, kind, slot);
        }
    }
}
