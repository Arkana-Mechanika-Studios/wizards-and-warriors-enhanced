using WW.Core.Characters;
using WW.Core.Events;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Tests;

/// <summary>
/// The script machines' seams in the recording test. A seam whose original callee is not C# is answered by that callee's record, in its order
/// (<see cref="Replay.Answer"/>, as the fight's); a seam whose callee is C# in the same composition is that C# (the conversation, the messages, the
/// trade, the fight's bookkeeping, the creatures' decisions), as the game's composition would wire it. A seam this composition does not answer yet throws
/// "harness: not composed", so a recording that reaches it says so instead of passing over it.
/// </summary>
// new: the recording test's answers for INpcScriptSeams, INpcTalkSeams, INpcTradeSeams, IEventSeams, IEventDeedSeams and IBspTranslationSeams
public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay : INpcScriptSeams, INpcTalkSeams, INpcTradeSeams, IEventSeams, IEventDeedSeams, IBspTranslationSeams
    {
        private static Mismatch NotComposed(string seam) => new($"harness: not composed: the scripts' seam {seam}");

        private void Call(string callee, string seam, int? a = null, int? b = null) => _ = Ask(callee, seam, a, b);

        private int Ask(string callee, string seam, int? a = null, int? b = null)
        {
            Reached(callee);
            try
            {
                return Answer(callee, seam, a, b);
            }
            catch (Mismatch) when (Environment.GetEnvironmentVariable("WW_SCRIPT_DEBUG") is not null && _scriptDebugLines++ < 3)
            {
                // WW_SCRIPT_DEBUG: where in the C# a script's call out went another way than the original's
                var self = Scripts.Npc.Self;
                var rec = _npcRecordAt.GetValueOrDefault(self);
                Console.WriteLine($"scripts: npc {Scripts.Npc.Npc} record {rec:X} C# leaving [{string.Join(",", self.Mind?.Leaving ?? [])}] runstate {self.Mind?.RunState}; original count {_fmem.Read(rec + 0xF4, 4)} first {_fmem.Read(rec + 0xF8, 1)} runstate {_fmem.Read(rec + 0x64, 1)}");
                Console.WriteLine($"scripts: frame {CurrentFrame}, {seam} ({callee}) from: " + string.Join(" < ", new System.Diagnostics.StackTrace().GetFrames().Skip(1).Take(9).Select(f => f.GetMethod()?.Name)));
                throw;
            }
        }

        private int _scriptDebugLines;

        // ---- INpcScriptSeams (the NPC script machine) ----

        void INpcScriptSeams.Say(int text, int resume, int replies, int firstAnswer) => Call("ResponseMsg_", "Say");
        void INpcScriptSeams.GiveItem(int member, int item) => Call("NetMsg_GIVEITEMTOPC_", "GiveItem");
        void INpcScriptSeams.TakeItem(int member, int item) => Call("NetMsg_TAKEITEMFROMPC_", "TakeItem");
        void INpcScriptSeams.Gold(int member, int amount) => Call("NetMsg_PCGOLD_", "Gold");
        void INpcScriptSeams.TellStock(int npc, int entry) => Call("NetMsg_NPCINV_", "TellStock");
        void INpcScriptSeams.TellRegisters(int npcNumber, int member) => Call("NetMsg_NPCREGS_", "TellRegisters");
        void INpcScriptSeams.TellQuestFlag(int member, int flag) => Call("NetMsg_PCQFLAG_", "TellQuestFlag");
        void INpcScriptSeams.TellWalk(int npc) => Call("NetMsg_DSTACK_", "TellWalk");
        void INpcScriptSeams.TellMember(int member, int what) => Call(PeekCallee("NetMsg_TALENT_") ? "NetMsg_TALENT_" : PeekCallee("NetMsg_PCDATA_") ? "NetMsg_PCDATA_" : "NetMsg_PMAN_", "TellMember");
        void INpcScriptSeams.ChangeLine(int member, int kind, int value) => Call("NetMsg_SFX_", "ChangeLine");
        void INpcScriptSeams.KillMessages(int npc, int member) => Call("NetMsg_NPCKILLMSGQ_", "KillMessages");
        void INpcScriptSeams.Adios(int npc, int member) => Call("NetMsg_NPCADIOS_", "Adios");
        void INpcScriptSeams.OpenTrade(int member, int npc) => Call("NetMsg_NPCTRADE_", "OpenTrade");
        int INpcScriptSeams.ItemSlot(PartyMember member, int item) => Ask("PCHaveItem_", "ItemSlot");
        ITraitQueries INpcScriptSeams.Traits => new TraitAnswers((_, _) => throw NotComposed("HasTrait (HasTrait_, C#)"));
        void INpcScriptSeams.GiveTrait(PartyMember member, int trait) => Call("GivePCTrait_", "GiveTrait");
        void INpcScriptSeams.TakeTrait(PartyMember member, int trait) => Call("TakePCTrait_", "TakeTrait");
        bool INpcScriptSeams.HasSpell(PartyMember member, int spell) => Ask("HasSpell_", "HasSpell") != 0;
        void INpcScriptSeams.LearnSpell(PartyMember member, int spell) => Call("LearnSpell_", "LearnSpell");
        void INpcScriptSeams.ForgetSpell(PartyMember member, int spell) => Call("ForgetSpell_", "ForgetSpell");
        int INpcScriptSeams.SkillLevel(PartyMember member, int skill) => throw NotComposed("SkillLevel (XSkillLevel_, C#)");
        void INpcScriptSeams.Kill(int who) => throw NotComposed("Kill (DamageMonster_, C#)");
        void INpcScriptSeams.Poison(int who, int strength) => throw NotComposed("Poison (PoisonMonster_, C#)");
        void INpcScriptSeams.Suicide(int npc) => throw NotComposed("Suicide (MonsterSuicide_, C#)");
        IItemSpellIndex INpcScriptSeams.ItemSpells => new ItemSpellAnswers(_ => throw NotComposed("ItemSpell (ItemSpell_, C#)"));
        void INpcScriptSeams.Cast(int npc, int target) => throw NotComposed("Cast (OpSpell_, C#)");
        void INpcScriptSeams.Fight(int npc, int target) => throw NotComposed("Fight (OpFight_, C#)");
        int INpcScriptSeams.InWeaponRange(int npc, int who) => Ask("InWeaponRange_", "InWeaponRange", npc, who);
        // GOTO: a BSP's point by GetNavPntIdx_ (its answer the index) in the BSP's table at +0x7C94, the terrain's by _terrnavid2idx in _TnavPnt; 44 bytes a point
        bool INpcScriptSeams.NavPoint(int bsp, int nav, out Vec3 at)
        {
            at = default;
            uint point;
            if (bsp != -1)
            {
                var index = Ask("GetNavPntIdx_", "NavPoint");
                if (index <= 0)
                {
                    return false;
                }
                point = _fmem.Read(0x605170 + 4 * (uint)bsp, 4) + 0x7C94 + 0x2C * (uint)index;
            }
            else
            {
                var index = _fmem.Read(0x91DAF8 + 2 * (uint)nav, 2);
                if (index == 0)
                {
                    return false;
                }
                point = _fmem.Read(0x923E58, 4) + 0x2C * index;
            }
            Reached("GOTO's nav point");
            float F(uint p) => BitConverter.UInt32BitsToSingle(_fmem.Read(p, 4));
            at = new Vec3(F(point), F(point + 4), F(point + 8));
            return true;
        }
        int INpcScriptSeams.CreaturesNear(Vec3 at, float reach) => throw NotComposed("CreaturesNear (MonstersInRadius_, C#)");
        // the scripts' C#: the conversation, the messages
        void INpcScriptSeams.DropWaits(int member) => Scripts.Conversation.DropWaits(Scripts.Npc.Mind);
        void INpcScriptSeams.Link(int member) => Scripts.Conversation.Link(Scripts.Npc.Self, member);
        void INpcScriptSeams.PurgeWaits(int npc, int member) => Scripts.Conversation.PurgeWaits(npc, member);
        // NPCCodeLoop_'s reply act: ReleaseReplyLock_ (the scripts' C#) with the lock's NPC and response, then PCReplyMsg_ (presentation, a callee)
        void INpcScriptSeams.ReplyChosen(int member, int answer)
        {
            var r = Scripts.Messages.Replies[member];
            Reached("ReleaseReplyLock_");
            Scripts.Messages.ReleaseReplyLock(r.Npc, member, r.Response);
            Call("PCReplyMsg_", "ReplyChosen", member, answer);
        }
        bool INpcScriptSeams.ReplyPending(int member) => Scripts.Messages.Replies[member].Waiting != 0;
        bool INpcScriptSeams.PriorTalk(int npc, int member, int act) => Scripts.Conversation.PriorTalk(npc, member, act);
        void INpcScriptSeams.Talk(int act)
        {
            Reached("ProcessNPCTalk_");
            Scripts.Conversation.ProcessTalk(act);
        }

        int INpcScriptSeams.FindKey(byte[] text) => Scripts.Lexicon.Find(text);
        // SetNpcAlone_: each awaited id whose NPC is this one is cleared (the composition's own loop over NpcMessages' ids)
        void INpcScriptSeams.ReleaseMessages(int npc)
        {
            var m = Scripts.Messages;
            for (var i = 0; i < NpcMessages.IdCount; i++)
            {
                if (m.IdNpcs[i] == npc)
                {
                    m.Ids[i] = 0;
                }
            }
        }

        // NpcLeaveGroup_: the member's reply, when it waits on this NPC, is dropped (PCReply's first word cleared)
        bool INpcScriptSeams.DropReply(int member, int npc)
        {
            var r = Scripts.Messages.Replies[member];
            if (r.Waiting == 0 || r.Npc != npc)
            {
                return false;
            }
            r.Waiting = 0;
            return true;
        }

        // ---- INpcTalkSeams (the talk and messages) ----

        // the dialog window's timer is CheckDialogQueue_'s (not C# here): a field mapped to its memory (gDialogQueueTimer), taken when the window writes it
        private int _dialogTimer;

        int INpcTalkSeams.DialogTimer { get => _dialogTimer; set => _dialogTimer = value; }

        void INpcTalkSeams.Speak(byte[]? text) => Call("QueueDialogMsgNPC_", "Speak");
        void INpcTalkSeams.MemberSays(int npc, int member, byte[] text) => Call("DisplayResponse_", "MemberSays");
        void INpcTalkSeams.LexiconChanged() => Reached("gLexiClear (a store)");
        void INpcTalkSeams.PlayLine(int npc, int line) => Call("PlayPCTalk_", "PlayLine");
        void INpcTalkSeams.TimeMemberLine(int member) => Reached("gTalkBit (a store)");
        void INpcTalkSeams.AddKeys(byte[]? text, int npc, int member) => Call("NpcMsgAddKeys_", "AddKeys");
        void INpcTalkSeams.TalkAnimation(int npc, bool start) => Call(start ? "NpcTalkAnim_" : "NpcTalkAnimEnd_", "TalkAnimation", npc);
        void INpcTalkSeams.JournalEntry(int npc, int member, int line, byte[]? text) => Call("MakeNPCJournalEntry_", "JournalEntry");
        bool INpcTalkSeams.ViewBlocked(int from, int to) => (Ask("CameraHit_", "ViewBlocked") & 0xC) != 0;
        void INpcTalkSeams.SetTarget(int creature, int target) => Decisions.SetTarget(creature, target, 0);
        void INpcTalkSeams.LeaveAll(int npc) => Deeds.Bookkeeping.NpcLeavesAll(npc);
        void INpcTalkSeams.Vanish(int creature) => Call("MonsterVanish_", "Vanish", creature);
        void INpcTalkSeams.LockReply(int npc, int member, int resume, int answers, int response) => Call("NetMsg_RLOCK_", "LockReply", npc, member);
        void INpcTalkSeams.Reply(int npc, int member, int extra, int answer, int response) => Call("NetMsg_REPLY_", "Reply", npc, member);
        void INpcTalkSeams.MessageDone(int npc, int member, int resume, int id) => Call("NetMsg_NPCMDR_", "MessageDone", npc, member);
        void INpcTalkSeams.TellKey(int npc, int member, int key) => Call("NetMsg_ADDKEY_", "TellKey", npc, member);
        void INpcTalkSeams.TellQuestFlag(int member, int flag) => Call("NetMsg_PCQFLAG_", "TellQuestFlag");
        void INpcTalkSeams.Adios(int npc, int member) => Call("NetMsg_NPCADIOS_", "Adios", npc, member);

        // ---- INpcTradeSeams (the trade) ----

        int INpcTradeSeams.SalePrice(int member, int kind, int slot) => Ask("GetSaleItemPrice_", "SalePrice");
        ITraitQueries INpcTradeSeams.Traits => new TraitAnswers(traitUsable: (_, _) => throw NotComposed("TraitUsable (OKHasTrait_, C#)"));
        void INpcTradeSeams.NpcReacts(int npc, int by, int act, int argument) => Deeds.Bookkeeping.NpcReacts(npc, by, act, argument);
        void INpcTradeSeams.Gold(int member, int amount) => Call("NetMsg_PCGOLD_", "Gold");
        void INpcTradeSeams.GiveItem(int member, int kind) => Call("NetMsg_GIVEITEMTOPC_", "GiveItem");
        void INpcTradeSeams.RemoveItem(int member, int slot) => Call("NetMsg_ZEROINVITEM_", "RemoveItem");
        void INpcTradeSeams.TellStock(int npc, int entry, int kind, int price) => Call("NetMsg_NPCINV_", "TellStock");
        void INpcTradeSeams.TellRegisters(int npcNumber, int member) => Call("NetMsg_NPCREGS_", "TellRegisters");
        void INpcTradeSeams.CannotPay(int member) => Call("NetMsg_PCTALK_", "CannotPay");
        void INpcTradeSeams.Line(TradeLine line, int member, int kind, int price) => Reached("the trade's line (sprintf_, MyName_, ItemName_, CombatMessage_: free callees)");

        // ---- IEventSeams (the event machine, the queue, the checks) ----

        // a door's step: MoveEntity_'s answer, and the stop flag it leaves (_g_EntityStopFlag); its out parameter, the entity's place, is only told to the
        // network (TellEntityMove), whose float arguments the recording does not keep, so it is 0 here
        EntityMove IEventSeams.MoveEntity(int bsp, int entity, float step, int hull, int mode)
        {
            var flags = Ask("MoveEntity_", "MoveEntity");
            return new EntityMove(flags, 0f, _fmem.Read(0x5E8ED4, 4) != 0);
        }

        bool IEventSeams.BspLoaded(int bsp) => bsp is >= 0 and < 16 && _fmem.Read(0x605170 + 4 * (uint)bsp, 4) != 0;
        int IEventSeams.NavPointIndex(int bsp, int id) => Ask("GetNavPntIdx_", "NavPointIndex");
        void IEventSeams.MarkNavPoint(int bsp, int index, bool blocked) => Reached("the nav table's store");
        int IEventSeams.FindATarget(int fallback) => Ask("FindATarget_", "FindATarget");
        void IEventSeams.SetTarget(int creature, int target, int flag) => Decisions.SetTarget(creature, target, flag);
        int IEventSeams.PlayerOf(int member) => Ask("PlayerIndex_", "PlayerOf");
        int IEventSeams.MemberHasItem(int member, int item) => Ask("PCHaveItem_", "MemberHasItem");
        void IEventSeams.PropSounds(int listener) => Call("DoPropSFX_", "PropSounds");
        void IEventSeams.PropAnimation() => Call("DoPropAnimation_", "PropAnimation");
        void IEventSeams.Obelisks() => Call("HandleObelisks_", "Obelisks");
        void IEventSeams.EntitySound(int bsp, int entity, int sound, int mode, int slot) => Call("DoEventEntitySFX_", "EntitySound");
        void IEventSeams.TellEntityMove(int bsp, int entity, float position, int navPoint, int blocked) => Call("NetMsg_MOVENT_", "TellEntityMove");
        void IEventSeams.CrushProps() => Call("BACheckCrushItem_", "CrushProps");
        void IEventSeams.AnimateSwitchProp(int objectSlot, int backward) => throw NotComposed("AnimateSwitchProp (ATQAnimSet_, C#)");
        bool IEventSeams.SwitchPropAnimationLoaded(int objectSlot) => Ask("ASetLoaded_", "SwitchPropAnimationLoaded") != 0;
        void IEventSeams.ShowSwitchPropEnd(int objectSlot, int sequence) => throw NotComposed("ShowSwitchPropEnd (SetLinkSwitch_, C#)");
        void IEventSeams.HidePolygons(int objectSlot, int group, int hide) => Call("GraphObj_HidePolys_", "HidePolygons");
        bool IEventSeams.Instruction(EventInstruction instruction) => throw NotComposed("Instruction (the table answers every instruction)");

        // ---- IEventDeedSeams (the instructions and helpers) ----

        Vec3 IEventDeedSeams.BspOrigin(int bsp) => throw NotComposed("BspOrigin (_bspListBSP)");
        ILevelAreas IEventDeedSeams.Areas => new LevelAreasAnswers(_ => Ask("InBSPArea_", "AreaAt"));
        Vec3 IEventDeedSeams.NavPointPlace(int bsp, int index) => throw NotComposed("NavPointPlace (_TnavPnt)");
        IGround IEventDeedSeams.Ground => new GroundAnswers((_, _) => throw NotComposed("AdjustBase (D6_AdjustBase_)"));
        bool IEventDeedSeams.ObjectSpaceOk(Vec3 at, float radius, int bsp) => Ask("ObjectSpaceOK_", "ObjectSpaceOk") != 0;
        int IEventDeedSeams.PutItem(int kind, Vec3 at, float lift, int radius, int mode) => Ask("PutItemInTheWorld_", "PutItem");
        int IEventDeedSeams.MemberWears(int member, int kind) => throw NotComposed("MemberWears (PCHaveEquipped_, C#)");
        void IEventDeedSeams.RemoveItem(int member, int slot) => Call("NetMsg_ZEROINVITEM_", "RemoveItem");
        void IEventDeedSeams.ChangeItem(int member, int slot, int kind) => Call("NetMsg_I2ITEM_", "ChangeItem");
        ITraitQueries IEventDeedSeams.Traits => new TraitAnswers((_, _) => throw NotComposed("HasTrait (HasTrait_, C#)"));
        void IEventDeedSeams.GiveTrait(int member, int trait) => Call("GivePCTrait_", "GiveTrait");
        EventHurt IEventDeedSeams.Hurt(int victim, int amount, int sound, int kind) => throw NotComposed("Hurt (DamageMonster_, C#)");
        bool IEventDeedSeams.Poison(int victim, int power, int unit) => throw NotComposed("Poison (PoisonMonster_, C#)");
        void IEventDeedSeams.Cure(int creature, int cure) => throw NotComposed("Cure (CureMonster_, C#)");
        void IEventDeedSeams.RestoreMana(int creature) => throw NotComposed("RestoreMana (ManaFood_, C#)");
        int IEventDeedSeams.DiceRoll(int a, int b, int c) => throw NotComposed("DiceRoll (DiceRoll_, C#)");
        IItemSpellIndex IEventDeedSeams.ItemSpells => new ItemSpellAnswers(_ => throw NotComposed("ItemSpell (ItemSpell_, C#)"));
        int IEventDeedSeams.GenerateEncounter(int target, Vec3 at, int group, int a, int b) => Ask("GenerateEncounter_", "GenerateEncounter");
        void IEventDeedSeams.TrackTheMonsters(int encounter) => Call("TrackTheMonsters_", "TrackTheMonsters");
        void IEventDeedSeams.SpawnMonster(int target, Vec3 at, Vec3 angles, int type, float a, int b) => Call("SpawnMonster_", "SpawnMonster");
        void IEventDeedSeams.Rotate(int creature, int heading) => Call("MonsterRotate_", "Rotate", creature);
        void IEventDeedSeams.WorldMove(int creature, Vec3 from, float reach, byte mode) => throw NotComposed("WorldMove (world_move_, C#)");
        void IEventDeedSeams.AfterPush(bool tell) => throw NotComposed("AfterPush (NetMsg_PUSHPACK_, CheckPushyExtObjects_)");
        void IEventDeedSeams.MarkMount(int mount) => Reached("the mount's mark (a store)");
        void IEventDeedSeams.CartSound(int creature, int sound) => Reached("gCartMON, gNewCartSFX (stores)");
        int IEventDeedSeams.PolygonGroups(int objectSlot) => throw NotComposed("PolygonGroups (the model's groups)");
        void IEventDeedSeams.TellPolygons(int objectSlot, int group, int hide) => Call("NetMsg_XPOLYS_", "TellPolygons");
        void IEventDeedSeams.ObjectLeavesGrid(int objectSlot) => Call("RemOList_", "ObjectLeavesGrid");
        void IEventDeedSeams.ObjectEntersGrid(int objectSlot) => Reached("AddOList_ (free)");
        void IEventDeedSeams.PlaceCollisionBase(int objectSlot) => Reached("GraphObj_CalcCollBase_ (free)");
        void IEventDeedSeams.RegisterOnTerrain(int objectSlot) => Reached("Terrain_MoveObject_ (free)");
        void IEventDeedSeams.UpdateMatrix(int objectSlot) => Call("GraphObj_UpdateMatrix_", "UpdateMatrix");
        void IEventDeedSeams.TellMoved(IReadOnlyList<int> objectSlots) => Call("NetMsg_PUSHPACK_", "TellMoved");
        void IEventDeedSeams.RemoveObject(int objectSlot) => Call("NetMsg_DELTERROBJ_", "RemoveObject");
        void IEventDeedSeams.TwiddleProp(int objectSlot, int a, int b) => Call("NetMsg_OBJTWID_", "TwiddleProp");
        int IEventDeedSeams.PropSound(int prop) => throw NotComposed("PropSound (_Prop)");
        void IEventDeedSeams.Sound(int sound) => Call("NetMsg_SFX_", "Sound");
        void IEventDeedSeams.SoundAt(int sound, int kind, int who, Vec3? at) => Call("NetMsg_SFX_Ex_", "SoundAt");
        void IEventDeedSeams.StartEffect(int effect, Vec3 from, Mat3 facing, Vec3 to, int who, int spellRow, int flag) => Call("NetMsg_EFX_", "StartEffect");
        void IEventDeedSeams.Line(EventLine line, int member, int value) => Reached("an event's line (sprintf_, MyName_, CombatMessage_: free callees)");
        void IEventDeedSeams.ShowText(int message) => Call("CopyTextMsg_", "ShowText");
        void IEventDeedSeams.TextMessage(int player, int message, int colour) => Call("NetMsg_TEXTMSG_", "TextMessage");
        void IEventDeedSeams.TellMember(int member, int what) => Call(PeekCallee("NetMsg_PCDATA_") ? "NetMsg_PCDATA_" : "NetMsg_PMAN_", "TellMember");
        void IEventDeedSeams.TellQuestFlag(int member, int flag) => Call("NetMsg_PCQFLAG_", "TellQuestFlag");

        // ---- IBspTranslationSeams (the instructions' creature moves) ----

        ILevelAreas IBspTranslationSeams.Areas => new LevelAreasAnswers(_ => Ask("InBSPArea_", "AreaAt"));
        Vec3 IBspTranslationSeams.Origin(int bsp) => throw NotComposed("Origin (bspListBSP)");
        bool IBspTranslationSeams.FindValidSpace(int bsp, Vec3 point, int radius, out Vec3 offset) => throw NotComposed("FindValidSpace (FindValidBspSpace_)");
        void IBspTranslationSeams.LeaveGrid(int creature) => Call("RemOList_", "LeaveGrid");
        void IBspTranslationSeams.EnterGrid(int creature) => Reached("AddOList_ (free)");
        void IBspTranslationSeams.PlaceCollisionBase(int creature) => Reached("GraphObj_CalcCollBase_ (free)");
        void IBspTranslationSeams.SyncCreatureObject(int creature) => Call("SetMonsterGraphObject_", "SyncCreatureObject", creature);
        void IBspTranslationSeams.Mount(int creature) => Call("SetMonsterMount_", "Mount", creature);
        void IBspTranslationSeams.ResetSky() => Reached("gResetSkyFlag (a store)");
        void IBspTranslationSeams.TellTranslate(int creature) => Call("NetMsg_MONXLATE_", "TellTranslate");
    }
}
