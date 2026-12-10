using WW.Core.Sound;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>
/// The walk's answers to the NPC machine's seams. What the NPC says goes to the dialog window as "name: text" and its answers wait for the
/// host's pick; items and gold go through the items' C# (<see cref="Inventory"/>: <c>GiveItemToPC_</c>, <c>TakeItemFromPC_</c>, <c>PCHaveItem_</c>,
/// <c>NetMsg_PCGOLD_</c>); a trait test, a skill's level, a kill, a suicide, an item's spell and the weapon's reach are the ported C#. Single play: the network's
/// sends do nothing. The rest are labelled stand-ins: the journal and sound, the sheets' screens, trade, the NPC's own fight and spells, the nav points, the animation sets, the radius list and the lexicon.
/// </summary>
// new: the composition of INpcScriptSeams over the walk
public sealed class WalkNpcSeams(Party party, Inventory inventory, CharacterSheet sheet, Fight.Fight fight, SpellRules spells,
    CreatureDecisions decisions, Action<string>? show, Func<int, string> name, IAnimationSets animations, Levels levels, Func<Items.ItemUse> itemUse) : INpcScriptSeams
{
    private const int KillDamage = 1000, NoAttacker = -1, NoSound = -1, NoKind = -2, PoisonUnit = 0x1E;

    /// <summary>The talk these seams answer for; set by it.</summary>
    public WalkNpcTalk? Talk { get; set; }

    private NpcTalk Running => Talk!.Npc;

    private void Show(string line)
    {
        Talk!.Lines.Add(line);
        show?.Invoke(line);
    }

    // ---- the talk (the ported C#) ----

    /// <inheritdoc/>
    // orig: ResponseMsg_ (npc.c); queue the original encoded line with its resume, answer count, string and first answer
    public void Say(int text, int resume, int replies, int firstAnswer)
    {
        var npc = Running.Npc;
        var strings = Running.Mind.Script.Strings;
        if ((uint)text < (uint)strings.Count)
        {
            var speaker = System.Text.Encoding.Latin1.GetBytes(name(npc));
            var member = System.Text.Encoding.Latin1.GetBytes(name(Talk!.Dialogue.Member));
            NpcReplyText.Response(speaker, member, strings[text], line => Talk.Local.Response(line, npc, resume, replies, text, firstAnswer));
        }
    }

    /// <inheritdoc/>
    // orig: ReleaseReplyLock_, PCReplyMsg_ (npc.c); NPCCodeLoop_'s reply act calls both, the first with the reply's NPC and
    // response: C# (NpcMessages.ReleaseReplyLock, NpcReplyText.Reply); the answer goes through DisplayResponse_'s C# (NpcLocalMessages.Response) as the running
    // NPC's message with no resume, no answers, no recorded line (-1) and response 0, so the dialog window times it by its length
    public void ReplyChosen(int member, int answer)
    {
        const int NoLine = -1;
        var reply = Talk!.Messages.Replies[member];
        Talk.Messages.ReleaseReplyLock(reply.Npc, member, reply.Response);
        var strings = Running.Mind.Script.Strings;
        var text = answer >= 0 && answer < strings.Count ? strings[answer] : [];
        Talk.Local.Response(NpcReplyText.Reply(System.Text.Encoding.Latin1.GetBytes(name(member)), text), Running.Npc, 0, 0, NoLine, 0);
    }

    /// <inheritdoc/>
    // orig: NPCCodeLoop_ (npc.c); its test of _PCReply (NpcMessages.Replies)
    public bool ReplyPending(int member) => Talk!.Messages.Replies[member].Waiting != 0;

    /// <inheritdoc/>
    // orig: NPCPriorTalk_ (npc.c); C# (NpcConversation.PriorTalk)
    public bool PriorTalk(int npc, int member, int act) => Talk!.Conversation.PriorTalk(npc, member, act);

    /// <inheritdoc/>
    // orig: ProcessNPCTalk_ (npc.c); C# (NpcConversation.ProcessTalk)
    void INpcScriptSeams.Talk(int act) => Talk!.Conversation.ProcessTalk(act);

    /// <inheritdoc/>
    // orig: FindKey_ (npc.c); C# (Lexicon.Find over NPCDATA.PAK slot 0)
    public int FindKey(byte[] text) => Talk!.Lexicon.Find(text);

    /// <inheritdoc/>
    // orig: NetMsg_NPCADIOS_ (network.c): ProcMsgNPCADIOS_'s C# (NpcLocalMessages.Adios)
    public void Adios(int npc, int member) => Talk!.Local.Adios(npc, member);

    /// <summary>A trade opens: the walk sets the member's shop mode (ProcMsgNPCTRADE_), set by the world.</summary>
    public Action<int, int>? TradeOpened { get; set; }

    /// <inheritdoc/>
    // orig: NetMsg_NPCTRADE_, ProcMsgNPCTRADE_ (network.c)
    // single play: WalkWorld sets the shop mode and the list
    public void OpenTrade(int member, int npc)
    {
        Talk!.Trading = (npc, member);
        TradeOpened?.Invoke(member, npc);
    }

    /// <inheritdoc/>
    // orig: NetMsg_NPCKILLMSGQ_ (network.c); single play: PurgeNpcMsgQueue_'s C# (NpcMessages.Purge)
    public void KillMessages(int npc, int member) => Talk!.Messages.Purge(npc, member);

    /// <inheritdoc/>
    // orig: SetNpcAlone_ (npc.c); its loop over _gMsgIDNPC: every id awaited for the NPC is freed
    public void ReleaseMessages(int npc)
    {
        var m = Talk!.Messages;
        for (var i = 0; i < NpcMessages.IdCount; i++)
        {
            if (m.IdNpcs[i] == npc)
            {
                m.Ids[i] = 0;
            }
        }
    }

    /// <inheritdoc/>
    // orig: NpcLeaveGroup_ (npc.c); its test and clear of _PCReply (NpcMessages.Replies)
    public bool DropReply(int member, int npc)
    {
        var reply = Talk!.Messages.Replies[member];
        if (reply.Waiting != 0 && reply.Npc == npc)
        {
            reply.Waiting = 0;
            return true;
        }
        return false;
    }

    /// <inheritdoc/>
    // orig: SetPCLinks_ (npc.c); C# (NpcConversation.Link)
    public void Link(int member) => Talk!.Conversation.Link(Running.Self, member);

    /// <inheritdoc/>
    // orig: KillLocalQEvents_ (npc.c); C# (NpcConversation.DropWaits)
    public void DropWaits(int member) => Talk!.Conversation.DropWaits(Running.Mind);

    /// <inheritdoc/>
    // orig: PurgeNpcLocQ_ (npc.c); C# (NpcConversation.PurgeWaits)
    public void PurgeWaits(int npc, int member) => Talk!.Conversation.PurgeWaits(npc, member);

    // ---- items and gold (the items' C#) ----

    /// <inheritdoc/>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c); single play applies GiveItemToPC_'s C# (Inventory.Give, as found)
    // orig: ProcMsgGIVEITEMTOPC_ (network.c); as the original behaves: with no instance it passes mode 0 (WalkNpcTradeSeams.GiveItem)
    public void GiveItem(int member, int item)
    {
        if (party[member] is { } m)
        {
            inventory.Give(m, member, item, ItemSource.Found, null, out _);
        }
    }

    /// <inheritdoc/>
    // orig: NetMsg_TAKEITEMFROMPC_ (network.c); single play applies TakeItemFromPC_'s C# (Inventory.Take)
    public void TakeDroppedItems(int item) => DroppedItemsTaken?.Invoke(item);

    /// <summary>Takes the items of a kind lying in the level (the walk's item objects); none when not set.</summary>
    public Action<int>? DroppedItemsTaken { get; set; }

    /// <inheritdoc/>
    public void TakeItem(int member, int item)
    {
        if (party[member] is { } m)
        {
            inventory.Take(m, member, item);
        }
    }

    /// <inheritdoc/>
    // orig: NetMsg_PCGOLD_ (network.c); C# (Inventory.ChangeGold)
    public void Gold(int member, int amount) => inventory.ChangeGold(member, amount);

    /// <inheritdoc/>
    // orig: PCHaveItem_ (townsmit.c); C# (Inventory.Find)
    public int ItemSlot(PartyMember member, int item) => Inventory.Find(member, item);

    // ---- the network: single play tells no one ----

    /// <inheritdoc/>
    public void TellStock(int npc, int entry)
    {
    }

    /// <inheritdoc/>
    public void TellRegisters(int npcNumber, int member)
    {
    }

    /// <inheritdoc/>
    public void TellQuestFlag(int member, int flag)
    {
    }

    /// <inheritdoc/>
    public void TellWalk(int npc)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PMAN_, NetMsg_PCDATA_, NetMsg_TALENT_): the sheets' screens are not the walk's.</remarks>
    public void TellMember(int member, int what)
    {
    }

    /// <inheritdoc/>
    // orig: ExecuteCode_ (npc.c); MODPC's sound (NpcChangeSounds.Of) and its CombatMessage_ line (GameLines.NpcChange)
    public void ChangeLine(int member, int kind, int value)
    {
        if (ChangeShown?.Invoke(kind, member, value) is { } line)
        {
            show?.Invoke(line);
        }
        if (NpcChangeSounds.Of(kind, value) is var sound and >= 0)
        {
            Sounds?.Play(sound);
        }
    }

    /// <summary>The line a change makes (<see cref="Text.GameLines.NpcChange"/>), set by the world; null: none shown.</summary>
    public Func<int, int, int, string?>? ChangeShown { get; set; }

    /// <summary>The world's sounds the changes make (set by the world); null: silent.</summary>
    public WorldSounds? Sounds { get; set; }

    // ---- the members' sheets ----

    /// <inheritdoc/>
    public ITraitQueries Traits => sheet;

    /// <inheritdoc/>
    // orig: GivePCTrait_ (pcskill.c); C# (PartyTraits.Give)
    public void GiveTrait(PartyMember member, int trait) => PartyTraits.Give(member, trait);

    /// <inheritdoc/>
    // orig: TakePCTrait_ (pcskill.c); C# (Levels.TakeTrait)
    public void TakeTrait(PartyMember member, int trait) => Levels.TakeTrait(member, trait);

    /// <inheritdoc/>
    // orig: HasSpell_ (pccreate.c); C# (Levels.Knows)
    public bool HasSpell(PartyMember member, int spell) => levels.Knows(member, spell);

    /// <inheritdoc/>
    // orig: LearnSpell_ (pccreate.c); C# (ItemUse.LearnSpell)
    public void LearnSpell(PartyMember member, int spell) => itemUse().LearnSpell(member, spell);

    /// <inheritdoc/>
    // orig: ForgetSpell_ (pccreate.c); C# (Levels.Forget)
    public void ForgetSpell(PartyMember member, int spell) => levels.Forget(member, spell);

    /// <inheritdoc/>
    // orig: XSkillLevel_ (pccreate.c); C# (PartyMember.SkillLevel)
    public int SkillLevel(PartyMember member, int skill) => member.SkillLevel((Skill)skill);

    // ---- the fight ----

    /// <inheritdoc/>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt): 1,000 damage, no attacker, no sound, no effect
    public void Kill(int who) => fight.Damage.Hurt(who, KillDamage, NoAttacker, NoSound, NoKind);

    /// <inheritdoc/>
    // orig: ExecuteCode_ (npc.c); PoisonMonster_ (combat.c); C# (SpecialAttacks.Poison, then PoisonShown)
    // MODPC kind 10: no attacker (-1), the script's strength and 30 s the unit (ecx kept across the sound call), then the line it wrote is shown
    // C: a creature that resists it all writes no line, where the original shows the buffer as it was; nothing is shown
    public void Poison(int who, int strength)
    {
        if (fight.Specials.Poison(who, NoAttacker, strength, PoisonUnit))
        {
            PoisonShown?.Invoke(who);
        }
    }

    /// <summary>Shows the poisoned creature's line (set by the world); null: none shown.</summary>
    public Action<int>? PoisonShown { get; set; }

    /// <inheritdoc/>
    // orig: MonsterSuicide_ (combat.c); C# (Damage.Suicide, its line shown)
    public void Suicide(int npc) => fight.Damage.Suicide(npc, show: true);

    /// <inheritdoc/>
    public IItemSpellIndex ItemSpells => spells;

    /// <inheritdoc/>
    // orig: OpSpell_ (combat.c); C# (SpellCasting.StartSpell, through Casting)
    public void Cast(int npc, int target) => Casting?.Invoke().StartSpell(npc, target);

    /// <summary>The walk's spell casting (set by the world); null: no cast starts.</summary>
    public Func<SpellCasting>? Casting { get; set; }

    /// <inheritdoc/>
    // orig: OpFight_ (combat.c); C# (FightRules.StartBlow)
    public void Fight(int npc, int target) => fight.Rules.StartBlow(npc, target);

    /// <inheritdoc/>
    // orig: InWeaponRange_ (trange.c); C# (CreatureDecisions.InWeaponRange, 1 or 0)
    public int InWeaponRange(int npc, int who) => decisions.InWeaponRange(npc, who) ? 1 : 0;

    // ---- the level and the animation sets ----

    /// <summary>The level's nav point of a number (the open terrain's, -1, or an interior's), null none (WalkWorld.NavPointOf); null: none found.</summary>
    public Func<int, int, Vec3?>? NavPoints { get; set; }

    /// <inheritdoc/>
    // orig: GetNavPntIdx_ (nav_sys.c), _terrnavid2idx (scenload.c); C# (WalkWorld.NavPointOf, through NavPoints)
    public bool NavPoint(int bsp, int nav, out Vec3 at)
    {
        var point = NavPoints?.Invoke(bsp, nav);
        at = point ?? default;
        return point is not null;
    }

    /// <inheritdoc/>
    public IAnimationSets Animations => animations;

    /// <inheritdoc/>
    // orig: MonstersInRadius_ (combat.c); C# (TargetSearch.InRadius, through Targets)
    public int CreaturesNear(Vec3 at, float reach) => Targets?.InRadius(at, reach) ?? CreatureTable.NoTarget;

    /// <summary>The walk's target search (set by the world); null: no creature is near.</summary>
    public Walking.TargetSearch? Targets { get; set; }
}
