using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>
/// What the AI's last rules (the NPCs' reach, the members' upkeep, a creature leaving play, the friendly spells' targets) call and do not own: the players' table,
/// the dialogue, the network, the attack queue, the lists of the level and the item spells. Each call stands where the original makes it.
/// </summary>
// new: the boundary of the AI's last seams
public interface ICreatureAiSeams
{
    /// <summary>The player a party member's record names (its first word), or -1.</summary>
    // orig: PlayerIndex_ (deep6.c) seam: the players' table
    int PlayerIndex(int member);

    /// <summary>An NPC greets a party member.</summary>
    // orig: NPCGreet_ (npc.c) seam: the dialogue
    void Greet(int npc, int member);

    /// <summary>A member's open reply to an NPC is dropped.</summary>
    // orig: AbortReply_ (npc.c) seam: the dialogue
    void AbortReply(int member);

    /// <summary>An NPC says goodbye to a member who walked off.</summary>
    // orig: NetMsg_NPCBYE_ (network.c) seam: its local handler is the dialogue's
    void SayGoodbye(int npc, int member);

    /// <summary>A creature's state is told to the network.</summary>
    // orig: NetMsg_PMAN_ (network.c) seam
    void NetState(int mon);

    /// <summary>A member's item charges are told to the network.</summary>
    // orig: NetMsg_INVCHARGES_ (network.c) seam
    void NetCharges(int member);

    /// <summary>The spell table's row of an item's spell (<c>ItemSpell_</c>).</summary>
    // new: the one service in place of the per-caller ItemSpell_ seam
    Items.IItemSpellIndex ItemSpells { get; }

    /// <summary>The attack queue forgets a creature.</summary>
    // orig: ClearATQMonster_ (atqlist.c) seam
    void ForgetAttacks(int mon);

    /// <summary>A creature's attached objects are freed.</summary>
    // orig: FreeMonsterAttachments_ (monster.c) seam: the model's attachments
    void FreeAttachments(int mon);

    /// <summary>An object leaves the interior's leaf it is filed in.</summary>
    // orig: bsp_remove_object_ (bspobj.c) seam; C#: TerrainRegistry
    void LeaveInterior(WorldObject obj);

    /// <summary>An object leaves the terrain tile it is filed on.</summary>
    // orig: Tile_RemoveObject_ (terrain.c) seam; C#: TerrainRegistry
    void LeaveTile(WorldObject obj);

    /// <summary>The player's picked target is dropped.</summary>
    // orig: ClearTarget_ (d6spoke.c) seam: the interface
    void ClearPickedTarget();

    /// <summary>A creature's leaving is told to the network.</summary>
    // orig: NetMsg_MONVANISHREMOVE_ (network.c) seam
    void NetVanish(int mon);
}
