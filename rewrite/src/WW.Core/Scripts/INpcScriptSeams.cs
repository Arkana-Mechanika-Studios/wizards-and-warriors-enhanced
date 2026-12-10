using WW.Core.Characters;
using WW.Core.Creatures;

namespace WW.Core.Scripts;

/// <summary>
/// What the NPCs' machine calls and does not own: the talk on the screen and its reply plumbing, the network's sends (which in a game alone also give and take
/// items and gold), the members' traits, spells and skills, the fight's deeds and damage, the walk's nav points, the animation sets, and the creatures' radius
/// list. Each call stands where the original makes it.
/// </summary>
// new: the boundary of ExecuteCode_, EvalExpr_, NPCCodeLoop_ and the NPC acts (npc.c)
public interface INpcScriptSeams
{
    /// <summary>The NPC says string <paramref name="text"/>; with <paramref name="replies"/> above 0 it offers that many answers (the first answer's string
    /// <paramref name="firstAnswer"/>), and a chosen answer comes back as a reply act resuming at <paramref name="resume"/>.</summary>
    // orig: ResponseMsg_ (npc.c) seam: the talk's text and the message queue (presentation)
    void Say(int text, int resume, int replies, int firstAnswer);

    /// <summary>An item is given to a member (applied here when the member is this machine's).</summary>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c) seam; the network, and GiveItemToPC_ for a local member
    void GiveItem(int member, int item);

    /// <summary>An item is taken from a member.</summary>
    // orig: NetMsg_TAKEITEMFROMPC_ (network.c) seam; the network, and TakeItemFromPC_ for a local member
    void TakeItem(int member, int item);

    /// <summary>Every item of a kind lying in the level where a member dropped it leaves the world (switch X4; none by default).</summary>
    // new: switch X4's take of the Golden Lamp
    void TakeDroppedItems(int item)
    {
    }

    /// <summary>A member's gold changes by <paramref name="amount"/> (signed).</summary>
    // orig: NetMsg_PCGOLD_ (network.c) seam; the network, and the gold for a local member
    void Gold(int member, int amount);

    /// <summary>The NPC's purse or a stock entry is sent to the other players.</summary>
    // orig: NetMsg_NPCINV_ (network.c) seam: the network
    void TellStock(int npc, int entry);

    /// <summary>A member's attitude and register for an NPC are sent to the other players.</summary>
    // orig: NetMsg_NPCREGS_ (network.c) seam: the network
    void TellRegisters(int npcNumber, int member);

    /// <summary>A member's quest flag is sent to the other players.</summary>
    // orig: NetMsg_PCQFLAG_ (network.c) seam: the network
    void TellQuestFlag(int member, int flag);

    /// <summary>The NPC's walk is sent to the other players.</summary>
    // orig: NetMsg_DSTACK_ (network.c) seam: the network
    void TellWalk(int npc);

    /// <summary>A member's changed sheet is shown and sent (hit points 0, data 1, a skill 2).</summary>
    // orig: NetMsg_PMAN_, NetMsg_PCDATA_, NetMsg_TALENT_ (network.c) seams: the network and the sheet
    void TellMember(int member, int what);

    /// <summary>A sheet change's sound and line (MODPC's messages).</summary>
    // orig: ExecuteCode_ (npc.c); MODPC's NetMsg_SFX_, MyName_, CombatMessage_ calls, seams: presentation
    void ChangeLine(int member, int kind, int value);

    /// <summary>The NPC's messages to a member (-1 all) are dropped.</summary>
    // orig: NetMsg_NPCKILLMSGQ_ (network.c) seam: the message queue
    void KillMessages(int npc, int member);

    /// <summary>The NPC says goodbye to a member.</summary>
    // orig: NetMsg_NPCADIOS_ (network.c) seam: the talk
    void Adios(int npc, int member);

    /// <summary>The trade window opens.</summary>
    // orig: NetMsg_NPCTRADE_ (network.c) seam: the trade screen
    void OpenTrade(int member, int npc);

    /// <summary>The slot of an item a member carries, below 0 none.</summary>
    // orig: PCHaveItem_ (townsmit.c) seam; C#: Items
    int ItemSlot(PartyMember member, int item);

    /// <summary>The character sheet's trait tests (<c>HasTrait_</c>, <c>OKHasTrait_</c>).</summary>
    // new: the one service in place of the per-caller HasTrait_ and OKHasTrait_ seams
    ITraitQueries Traits { get; }

    /// <summary>A member gains a trait.</summary>
    // orig: GivePCTrait_ (pcskill.c) seam: not ported
    void GiveTrait(PartyMember member, int trait);

    /// <summary>A member loses a trait.</summary>
    // orig: TakePCTrait_ (pcskill.c) seam; C#: Levels
    void TakeTrait(PartyMember member, int trait);

    /// <summary>Whether a member knows a spell.</summary>
    // orig: HasSpell_ (pccreate.c) seam; C#: Levels
    bool HasSpell(PartyMember member, int spell);

    /// <summary>A member learns a spell.</summary>
    // orig: LearnSpell_ (pccreate.c) seam; C#: ItemUse
    void LearnSpell(PartyMember member, int spell);

    /// <summary>A member forgets a spell.</summary>
    // orig: ForgetSpell_ (pccreate.c) seam; C#: Levels
    void ForgetSpell(PartyMember member, int spell);

    /// <summary>A member's level in a skill.</summary>
    // orig: XSkillLevel_ (pccreate.c) seam; C#: PartyMember.SkillLevel
    int SkillLevel(PartyMember member, int skill);

    /// <summary>A creature takes 1,000 damage (a script's hit points fell to nothing).</summary>
    // orig: DamageMonster_ (combat.c) seam; C#: Damage
    void Kill(int who);

    /// <summary>A creature is poisoned.</summary>
    // orig: PoisonMonster_ (combat.c) seam; C#: SpecialAttacks
    void Poison(int who, int strength);

    /// <summary>The NPC kills itself.</summary>
    // orig: MonsterSuicide_ (combat.c) seam; C#: Damage
    void Suicide(int npc);

    /// <summary>The spell table's row of an item's spell (<c>ItemSpell_</c>).</summary>
    // new: the one service in place of the per-caller ItemSpell_ seam
    Items.IItemSpellIndex ItemSpells { get; }

    /// <summary>The NPC casts its spell at a creature.</summary>
    // orig: OpSpell_ (combat.c) seam: the fight
    void Cast(int npc, int target);

    /// <summary>The NPC attacks a creature.</summary>
    // orig: OpFight_ (combat.c) seam; C#: FightRules
    void Fight(int npc, int target);

    /// <summary>Whether a creature is in reach of the NPC's weapon: the callee's whole answer (INRANGE passes it on as it is).</summary>
    // orig: InWeaponRange_ (trange.c) seam; C#: CreatureDecisions
    int InWeaponRange(int npc, int who);

    /// <summary>The animation sets: an NPC's ready set, its loaded sets and its queue.</summary>
    // new: the one service in place of the per-caller asets.c seams
    IAnimationSets Animations { get; }

    /// <summary>The place of a nav point of a BSP (-1 the terrain): whether its index is above 0.</summary>
    // orig: ExecuteCode_ (npc.c); GOTO's GetNavPntIdx_ (nav_sys.c) and _terrnavid2idx lookups, seam: the level's nav points
    bool NavPoint(int bsp, int nav, out Vec3 at);

    /// <summary>The creatures within a reach of a place, as a list through their <c>NextInRadius</c> with their distances: the first, -1 none.</summary>
    // orig: MonstersInRadius_ (combat.c) seam; C#: TargetSearch
    int CreaturesNear(Vec3 at, float reach);

    /// <summary>A member's waiting runs and acts are dropped from the NPC.</summary>
    // orig: KillLocalQEvents_ (npc.c) seam: not ported
    void DropWaits(int member);

    /// <summary>The NPC links to a member it talks to.</summary>
    // orig: SetPCLinks_ (npc.c) seam: not ported
    void Link(int member);

    /// <summary>A member's waiting runs are purged (the member left).</summary>
    // orig: PurgeNpcLocQ_ (npc.c) seam: not ported
    void PurgeWaits(int npc, int member);

    /// <summary>A reply's lock is released and the chosen answer echoed.</summary>
    // orig: ReleaseReplyLock_, PCReplyMsg_ (npc.c) seams: the talk (presentation)
    void ReplyChosen(int member, int answer);

    /// <summary>Whether a member's reply is pending (its talk act is dropped).</summary>
    // orig: NPCCodeLoop_ (npc.c); its test of _PCReply, seam: the talk
    bool ReplyPending(int member);

    /// <summary>Whether a busy NPC takes up a member's deferred talk now.</summary>
    // orig: NPCPriorTalk_ (npc.c) seam: the talk
    bool PriorTalk(int npc, int member, int act);

    /// <summary>A talk act is answered (its keyword found, the talk handler run).</summary>
    // orig: ProcessNPCTalk_ (npc.c) seam: the talk (it runs the script itself)
    void Talk(int act);

    /// <summary>The lexicon's keyword of a text, -1 none.</summary>
    // orig: FindKey_ (npc.c) seam: the lexicon (the talk)
    int FindKey(byte[] text);

    /// <summary>The message ids of the NPC are released (when it is left alone).</summary>
    // orig: SetNpcAlone_ (npc.c); its loop over _gMsgIDNPC and _gMsgID, seam: the message queue
    void ReleaseMessages(int npc);

    /// <summary>A member's pending reply to the NPC is dropped: whether it was.</summary>
    // orig: NpcLeaveGroup_ (npc.c); its test and clear of _PCReply, seam: the talk
    bool DropReply(int member, int npc);
}
