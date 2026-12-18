using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.Core.Items;
using WW.Core.World;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Composition;

// new: WalkWorld's loads (what a save's load and a level's read leave, what they keep, the party's entry from the town) and its creatures' clearing
public sealed partial class WalkWorld
{
    /// <summary>The clearing of a creature's slot (<c>MonsterClear_</c>).</summary>
    public CreatureClearing Clearing { get; }

    private readonly WalkClearSeams _clearSeams;

    // the clearing over the walk's world; its seams' parts are set as the walk builds them (WireThePurges)
    private (WalkClearSeams Seams, CreatureClearing Clearing) MakeClearing()
    {
        var seams = new WalkClearSeams(World, _registry);
        var clearing = new CreatureClearing(_roster, seams);
        seams.Clearing = clearing;
        return (seams, clearing);
    }

    // the encounters' and the summons' purges at the frame's end, and what a clearing reaches: the fight's queue, the bodies' attachments, the pointer, the
    // events' hold triggers, the NPCs' talk, the bound items' fall, the vanishing
    private CreaturePurges WireThePurges(ConjureState conjured)
    {
        (_clearSeams.Attachments, _clearSeams.AttackQueue, _clearSeams.Simulation) = (ItemObjects.Attachments, mon => Fight.Queue.RemoveCreature(mon, true, FightSeams), Simulation);
        _clearSeams.VanishRule = mon => _creatureTurn.Vanish(mon, _roster[mon], World.CreatureObjects[mon], _creatureSeams.Frame);
        (_clearSeams.Holds, _clearSeams.Npcs, _clearSeams.DropRequiredRule) = (Events?.World.Holds, Npcs, mon => Items.World.DropRequired(mon));
        return new CreaturePurges(_roster, World.Party, EncounterState, conjured, _random, _clearSeams);
    }

    /// <summary>The summoned creatures' slots, times and turns (<c>gConjureSlot</c>, <c>gConjureTime</c>, <c>gConjureTurn</c>), shared by the fight and the purges.</summary>
    public ConjureState Conjured { get; }

    // the level's encounters', fauna's and summons' slots and the purges' places (gGenEncIdx, gFaunaIdx), and the dropped items' list and its purge's place
    // (WorldItemList, gWorldItemIdx), as the segment kept them
    // orig: SegRead_EventData_ (segwrite.c); read after InitGenEnc_ and InitWorldItemList_ emptied them
    private void TakeTheSegmentsSlots(StartingGame start)
    {
        if (start.MadeSlots is { } made)
        {
            made.Encounters.Take(EncounterState.Slots).ToArray().CopyTo(EncounterState.Creature, 0);
            EncounterState.PurgeIndex = made.EncounterIndex;
            made.Fauna.Take(FaunaState.Slots).ToArray().CopyTo(FaunaState.Creature, 0);
            FaunaState.Index = made.FaunaIndex;
            made.Conjured.Take(ConjureState.Slots).ToArray().CopyTo(Conjured.Creature, 0);
            made.ConjureTime.Take(ConjureState.Slots).ToArray().CopyTo(Conjured.Time, 0);
            made.ConjureTurn.Take(ConjureState.Slots).ToArray().CopyTo(Conjured.Turn, 0);
            made.WorldItems.Take(WorldItems.ListSize).ToArray().CopyTo(Items.World.List, 0);
            Items.World.PurgeIndex = made.WorldItemIndex;
        }
    }

    // the level's party and creatures; a save's load then ends by putting every creature in use by its object, which a level read for a party that enters it
    // does not
    // orig: RestoreCurrentGame_ (segwrite.c); its last loop (SetMonsterGraphObject_ for every creature in use)
    private (LevelLoad Load, IReadOnlyList<int> Foliage) LoadTheLevel(StartingGame start, GameState state, IAnimationSets animations, IReadOnlyList<ItemKind> items, FrameSteps frameSeams)
    {
        var load = new LevelLoad(start, state, _registry, _mover, _level, animations, ItemObjects, ItemObjects.Attachments, _entry, _decisions, OwnsTheWorld);
        var foliage = load.Run(TurnOrder, Steered, items);
        for (var slot = 0; start.RestoredFromSave && slot < _roster.Count; slot++)
        {
            if (_roster[slot].InUse != 0 && World.CreatureObjects.ContainsKey(slot))
            {
                frameSeams.SyncCreatureObject(slot);
            }
        }
        // orig: Deep6Spoke_ (d6spoke.c); its entry after a restore or a new game: PartyFollow_, GetPartyMarchOrder_
        // PartyFollow_ puts the members' walk goals at their bodies' collision bases, by the models just loaded (a robed body's differs from the save's);
        // GetPartyMarchOrder_ comes after AssignPartyFollow_ and InitPCAOPNextOrder_, so the first frame's FindATarget_ re-rolls by the party's order
        if (!start.FromOtherSegment && start.FreshEntries is null)
        {
            PartyFollow();
            frameSeams.MarchOrder();
            HideTheParty();
        }
        return (load, foliage);
    }

    // Deep6Spoke_'s entry ends by drawing no member: every member in use has its object's +0x7D at 0 when the world's loop begins (the first frame's
    // MonsterUpdatePC_ shows the followers again, PCToCam_ keeps the view's man hidden)
    // orig: Deep6Spoke_ (d6spoke.c); as the original behaves, after DonePCSnapShot_ and before the loop
    private void HideTheParty()
    {
        foreach (var m in World.Party)
        {
            if (_roster[m].InUse != 0 && World.CreatureObjects.TryGetValue(m, out var body))
            {
                body.Visible = 0;
            }
        }
    }

    // a level never visited: its object lists' creatures enter (their draws follow the trees'), called once the events (their hold triggers) and the NPCs
    // (their set-up) exist; then Deep6Spoke_'s entry as LoadTheLevel's. A fade (MonsterEntry_'s flag 4) is the creature turn's
    // orig: LoadSpokeSegment_ (d6spoke.c); its LoadBspObjects_ or LoadTerrainObjects_ calls after SegRead_Segment_ answers -1
    private void EnterTheLevelsCreatures(StartingGame start, FrameSteps frameSeams)
    {
        Load.Fade = (mon, direction, level, target, period) => _creatureTurn.BeginFade(mon, _roster[mon], World.CreatureObjects[mon], direction, level, target, period, default);
        if (start.FreshEntries is null)
        {
            return;
        }
        Load.EnterTheListsCreatures(Events?.World.Holds, Npcs);
        if (!start.FromOtherSegment)
        {
            PartyFollow();
            frameSeams.MarchOrder();
            HideTheParty();
        }
    }

    // the member the load's view was put on (Deep6Spoke_'s PCToCam_ before the first frame): KeepAcrossTheLoad makes that view again
    private int _loadViewMember;

    // orig: Deep6Spoke_ (d6spoke.c); as the original behaves: PCToCam_(gCamMan, gCamera) before the first frame; C# (ViewCamera.Update)
    private void LoadView(int member)
    {
        if (World.Party.Count == 0)
        {
            return;                                 // a world set aside with nobody in it (a session's new adventure, v18d) has no view
        }
        _loadViewMember = member;
        View(new FrameView(Camera, member, IsMain: true));
    }

    /// <summary>
    /// The globals a level's load does not set, which a world built again would start afresh, taken from the world before: the random encounters' timer, the
    /// mana fractions, body.c's step timers, inertia, bob and the view's catch-up, the effects' tick clock, the weather and the C run time's generator. The
    /// load's own view read body.c's globals as the world before left them, so it is made again from them.
    /// </summary>
    // orig: InitGenEnc_ (genenc.c), InitSpoke_ (d6spoke.c), HandleSpellEFX_ (efx.c); _gEffectAnimateClock (efx.c)
    // InitGenEnc_ sets the encounters' interval, distance and calm, not gGenEncTime; InitSpoke_ does not set manaAccum; body.c's g_it_* and its timers no load
    // writes (the dumps of frames 265 to 267); only HandleSpellEFX_ writes the effects' clock (a blood spurt ticked
    // a frame late after the loads)
    // BUG: with switch 1.5.5 on (Fixed) a load (not a segment change) starts body.c's globals and the view's catch-up afresh, as a new world has them: the
    // original's load stood the view at the bob and inertia the walk before left (24 units low in the playthrough)
    public void KeepAcrossTheLoad(WalkWorld before) => KeepAcross(before, segment: false);

    private void KeepAcross(WalkWorld before, bool segment)
    {
        EncounterState.Time = before.EncounterState.Time;
        before.Rest.ManaFraction.CopyTo(Rest.ManaFraction, 0);
        if (segment || !GameRules.IsOn(RuleSets.RuleSwitches.LoadResetsWalkBob))
        {
            Body.CopyFrom(before.Body);
            // orig: PCToCam_ (d6spoke.c); g_fLastCamBase and g_fCamCatchSpeed (body.c): only PCToCam_ writes them, and
            // g_it_bob only Body_Bob_ (the original's every reference): a load from the main menu after a quit stands the view at the bob the walk before left
            _viewCamera.CarryFrom(before._viewCamera);
            LoadView(_loadViewMember);
        }
        Effects.Table.AnimateClock = before.Effects.Table.AnimateClock;
        // orig: Terrain_Update_ (terrain.c); gWavePhase only ever grows by the frame's time: no load sets it
        Simulation.WavePhase = before.Simulation.WavePhase;
        // orig: InitAtmos_ (atmos.c): only the program's start and a movie's end set the weather; a load goes on with it
        Weather.CopyFrom(before.Weather);
        // orig: rand_ (rand); one generator for the process, never seeded again: the new world draws on from the old one's state
        EffectPool.Crt.Reseed(before.EffectPool.Crt.Seed);
        // orig: _gMarchOrder (d6glob.c); only GetPartyMarchOrder_ writes it, late in a world frame: the first frame after a load reads the
        // order of the last frame before it (FindATarget_'s re-roll)
        if (before.Events?.MarchPlaces is int[] from && Events?.MarchPlaces is int[] to)
        {
            from.CopyTo(to, 0);
        }
        ShareMessages(before.Npcs.Messages.Tables);
    }

    /// <summary>
    /// The world uses the program's message globals (<paramref name="program"/>: the ones the world before or the town used), with this level's load done on
    /// them: the ids start at 1 and the queue is empty, and a level read from its segment takes its ids and queue; the awaited ids and the queue's tables
    /// past the count go on from before, which a segment's read does not set.
    /// </summary>
    // orig: NpcInitSpoke_ (npc.c) sets gMsgMDRID and npcMsgIDX only; SegRead_NPCMSGQueue_ (segwrite.c) the rest it reads. InitGM_
    // (guild.c) is the town's write of them
    public void ShareMessages(MessageTables program)
    {
        StartingMessageIds.EnterLevel(program, _start.MessageIds);
        Npcs.Messages.Tables = program;
    }

    /// <summary>
    /// What a segment change keeps that a world built again would start afresh: the globals of <see cref="KeepAcrossTheLoad"/>, the members' whole creature
    /// records (their path, orientation and timers, which a save does not hold), the party's movement tables,
    /// the turn order and the whole clock (no load sets them; <c>NewSpokeSegment_</c> keeps the members' state in memory).
    /// </summary>
    // orig: NewSpokeSegment_ (d6spoke.c); the unload and load leave gPartyU, gPCOrders, PCFollow, gPCNextOrder and wclock.c's globals
    public void KeepAcrossTheSegment(WalkWorld before)
    {
        KeepAcross(before, segment: true);
        foreach (var m in World.Party)
        {
            CreatureCopy.Into(_roster[m], before.Creatures[m]);
            if (World.CreatureObjects.TryGetValue(m, out var body) && before.World.CreatureObjects.TryGetValue(m, out var old))
            {
                CreatureCopy.BodyInto(body, old);
            }
        }
        Motion.CopyFrom(before.Motion);
        // the spell ball's choice: a global no load sets (InitSpoke_ alone clears it)
        before.Controls.KeptSpell.CopyTo(Controls.KeptSpell, 0);
        before.TurnOrder.Next.CopyTo(TurnOrder.Next, 0);
        Simulation.Clock.CopyFrom(before.Simulation.Clock);
        // the view: gCamera is not moved by the change (ResetRemoteCamera_ only clears the mouse's filter); the load's own first view is not the original's:
        // NewSpokeSegment_ runs no PCToCam_, so its catch-up stands as the world before left it
        Camera.Take(before.Camera);
        _viewCamera.CarryFrom(before._viewCamera);
        // the rest's clock: only InitSpoke_ sets gRestTime and gRestMinute to 0
        (Rest.Time, Rest.Minute) = (before.Rest.Time, before.Rest.Minute);
        // the fight's clock: InitSpoke_ alone sets it turn-based, and a segment change does not run it
        (Time.PhaseMultiplier, Time.PhaseClock, Time.OptionsClock) = (before.Time.PhaseMultiplier, before.Time.PhaseClock, before.Time.OptionsClock);
        Fight.Rules.PhaseMultiplier = Time.PhaseMultiplier;
    }

    /// <summary>
    /// The party enters the level from the town at <paramref name="entry"/>: each member of the first member's player is made afresh and
    /// joins a row, the members are set around the entry, each row's first member leads it and the first member leads its own, and the view goes to it. The world must
    /// have been built from the level's written segment with the members as <see cref="PartyEntry"/>'s fresh ones. False when a member found no room (the original stops).
    /// </summary>
    // orig: Deep6Spoke_ (d6spoke.c), PCMonsterEntry_ (monster.c), AssignPartyCamera_, AssignBannerFollowLeader_
    // orig: AssignPartyFollow_, PCToCam_ (d6spoke.c)
    // the entry branch: PCMonsterEntry_ for each member, AssignPartyCamera_, AssignBannerFollowLeader_ for each row; then, after the load's common tail,
    // AssignPartyFollow_ of gPCidx and PCToCam_
    public bool EnterFromTown(Screens.EntryPlace entry)
    {
        var party = World.Party;
        // gLocalPlayer: the first member's player (one player)
        var player = _roster[party[0]].Player;
        // ReturnToTown_'s PCMonsterRemove_ took every member out of play; PCMonsterEntry_ puts them back one by one, each joining a row before it is in play
        foreach (var m in party)
        {
            _roster[m].InUse = 0;
        }
        foreach (var m in party.Where(m => _roster[m].Player == player))
        {
            MemberEntry(m, party);
        }
        var seams = new WalkPartyEntrySeams(_level, World, _roster, _mover);
        if (!PartyEntry.PlaceAroundEntry(player, entry, party, _roster, Motion.CameraRotation, TrigTables.Game, seams))
        {
            return false;
        }
        for (var row = 0; row < PartyMotion.Members; row++)
        {
            PartyEntry.LeadRow(row, party, _roster, Motion.Follow, Motion.BannerLeader);
        }
        PartyEntry.Lead(party[0], party, _roster, Motion.Follow, Motion.BannerLeader);
        // the quests the members begun set the level's states that keep their creature or item (a level's entry runs PCEntry_QuestInit_ after the members are in play)
        // orig: PCEntry_QuestInit_ (monster.c); C# (PartyQuestStates)
        if (Events is { } events)
        {
            new PartyQuestStates(_roster, Inventory.Members, events.World.States, new WalkQuestSeams(Items.World, _roster)).Set(party, _net.MultiPlayer, _net.Controller);
        }
        LoadView(party[0]);
        return true;
    }

    // a member comes into play at a level's entry: its timers, no locked target, its animation and air afresh, a row joined, then in use
    // orig: PCMonsterEntry_ (monster.c); as the original behaves, as EnterFromTown's loop and a session player's entry (ProcMsgPENTRY_) call it
    private void MemberEntry(int m, IReadOnlyList<int> party)
    {
        const int EntryReadyWaitMs = 3000, EntryLookRange = 8, EntryLookBase = 5, MsPerSecondInt = 1000;
        // PCMonsterEntry_'s timers: the ready wait 3 s, the ready look 5 to 12 s (its draw); the review and the combat id 0
        // orig: PCMonsterEntry_ (monster.c); as the original behaves: gPCReadyWait 3,000, gPCReadyLook (Random_(8) + 5) * 1,000
        // C: gPlayerReview, gPCCombatID, gPCDisarmLock, gPCInspectBits, gPCInspectTrap and gPCVampireBoon are set to 0; the walk keeps none of them yet
        Motion.ReadyWait[m] = EntryReadyWaitMs;
        Motion.ReadyLook[m] = (_random.Next(EntryLookRange) + EntryLookBase) * MsPerSecondInt;
        // PCMonsterEntry_ clears the creature's record: no locked target (the walk's creature starts at -1); InitPCToMonster_ sets the most air from the
        // record's word +0x28 (ability 5) and fills it
        // orig: GetMaxAirSupply_, RefreshAirSupply_ (pccreate.c); C# (AirSupply)
        _roster[m].LockedTarget = 0;
        // LoadMonsterGFX_ (before InitPCToMonster_) plays sequence 0 with nothing queued after it
        // orig: LoadMonsterGFX_ (monster.c)
        var c = _roster[m];
        c.AnimSeq = 0;
        c.AnimSeqBack = c.LaterSequences[0] = c.LaterSequences[1] = c.LaterSequences[2] = -1;
        if (Deeds.Air is { } air && Inventory.Members[m] is { } record)
        {
            _roster[m].AirMax = air.Max(m, record.Abilities[AirAbility]);
            air.Refresh(m);
        }
        PartyEntry.Group(m, party, _roster, Motion.Follow);
        _roster[m].InUse = 1;
    }

    // orig: PCSplitLanding_ (combat.c); collide_seg2world_ with no slide and a 768-unit step
    private RiderLanding RiderLanding() => new(_roster, new WalkPartyEntrySeams(_level, World, _roster, _mover, WalkObjectSpaceSeams.InPlay),
        (from, to) => _clip.Clip(from, to, false, 768f, _mover.ClipOptionsNow), TrigTables.Game);
}
