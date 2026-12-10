using WW.Core.Camera;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.Core.Items;
using WW.Core.Missiles;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.Speech;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// A world started from a save: the party on an outdoor level, stepped by the ported frame. The frame's order and the moving are the C# the oracle checked; the rest is stand-ins, listed in
/// the project's design notes. It is not claimed to match the original frame by frame.
/// </summary>
// orig: RestoreCurrentGame_ (segwrite.c); the turn order is MovementLoop_ (d6spoke.c), then ProcessKeyboardIO_ (mouse.c)
// new: the party's half of it, as a composition of the ported chains
public sealed partial class WalkWorld : ISimulationChains
{
    private const int AirAbility = 5;                   // InitPCToMonster_: the record's word +0x28, the sixth ability
    private const float ThrottleBase = 45f;             // CheckW95Msg_: time_throttle = milliseconds / 45
    private const double MsPerSecond = 1000.0;
    // readable/wcoll.c: the console variables' values; pl_gravity, pl_swimsink, pl_jumpvel
    private const float Gravity = 300f, SwimSink = 500f, JumpVelocity = 3500f;
    private const int RunningStatusFlag = 1;            // gPCStatusFlag: the world runs (the status screen is not here)
    private const int SpokeCount = 16;                  // the world states: 16 spokes of 256
    private const int ItemSlots = 1000;                 // Item[]: MAX_ITEMS

    private readonly StartingGame _start;
    private readonly WalkLevel _level;
    private readonly WorldClip _clip;
    private readonly TerrainRegistry _registry;
    private readonly PartySteering _steering;
    private readonly MarchingOrder _marching;
    private readonly ViewCamera _viewCamera;
    private readonly WalkPartySeams _partySeams;
    private readonly CreatureTable _roster = new();
    private readonly NpcTimers _npcTimers;
    private readonly SteeringVectors _vectors = new();
    private readonly GameRandom _random;
    private readonly WorldMover _mover;
    private readonly CreatureDecisions _decisions;
    private readonly CreatureTurn _creatureTurn;
    private readonly PartyMemberTurn _memberTurn;
    private readonly WalkCreatureSeams _creatureSeams;
    private readonly CreatureEntry _entry;
    private readonly SpellWorld _spellWorld;           // the safe mode is set on it (UseOptions)
    private readonly RiderSwap _riders;                // SwapRider_, over the deed seams' riding answers
    private int _frameMs;
    private readonly NetRole _net = new(MultiPlayer: false, Controller: true);
    private readonly WalkSpeechDriver _speechDriver;
    private PartyFrame _partyFrame;
    private ViewFrame _viewFrame;

    /// <summary>Starts a game: places the party and builds the frame's machinery.</summary>
    /// <remarks>
    /// The order of construction, which the code keeps: (1) nothing draws from the generator before <see cref="LevelLoad.Run"/>, whose draws are the game's
    /// first (it throws when the generator was drawn before it); (2) the services every seam is handed (the animation sets, the sounds, the fight's log) come
    /// before the seams; (3) the march order comes before the load, whose tail runs it; (4) the frame's steps (<see cref="FrameSteps"/>) call the systems built
    /// here only once frames run, so they need no wiring; (5) where two systems need each other (the fight and its deeds, the missiles and the item rules, the
    /// spells' lines and the effects) the first is handed a lambda that reads the second once it is built.
    /// </remarks>
    public WalkWorld(StartingGame start, WalkLevelData level)
    {
        // the game works on copies of the start's members' records and event tables, so two games built from one start begin alike (a talk's
        // SETPARTYREG writes the records)
        start = start with
        {
            Members = [.. start.Members.Select(m => m with { Record = StartCopy.Member(m.Record) })],
            Events = start.Events is { } saved ? StartCopy.Events(saved) : null,
        };
        _start = start;
        Steered = start.Steered;
        CameraMan = start.CameraMan;
        _random = new GameRandom(start.RandomSeed);
        // the world's sounds, which every seam that makes a sound is given (no draws)
        var sounds = Sounds = WalkSoundWiring.Make(SoundCues, _roster, World, start);
        var animations = Animations = new AnimationSets(_roster, World, _random);
        var turning = TurningObjects = new TurningObjects(World.Grid);
        _level = new WalkLevel(level, turning);
        _clip = new WorldClip(_level);
        _registry = new TerrainRegistry(level.Tiles.Width, level.Tiles.Height, () => level.Tiles, () => level.Interiors, i => level.Areas[i]);
        var party = Party = new Party();
        foreach (var member in start.Members)
        {
            party[member.Slot] = member.Record;
        }
        var collider = Collider = new ObjectCollider(World.Grid, () => level.Tiles);
        var moveSeams = new WalkMoveSeams(_level, World, _clip, collider, party, level, _registry, turning, () => Simulation!.WavePhase) { SeatRiders = SeatRiders, GameRules = start.GameRules };
        _mover = new WorldMover(moveSeams) { GameRules = start.GameRules };
        _partySeams = new WalkPartySeams(_level, moveSeams, _mover, animations) { Ships = new ShipTurning(_roster, World, new WalkShipSeams(World, moveSeams.TurningMover, _mover.PushList, () => Items?.ObjectExtensions)) };
        _steering = new PartySteering(World, party, Motion, Body, _partySeams);
        _marching = new MarchingOrder(World, Motion, _partySeams);
        _npcTimers = new NpcTimers(_roster, World);
        _viewCamera = new ViewCamera(World, Motion, TrigTables.Game, _clip, _level, _partySeams);
        // the frame's own steps call the systems built below, once the world is built (FrameSteps)
        var frameSeams = _frameSteps = new FrameSteps(this, World, _registry);
        Simulation = new Simulation(World, _roster, new WorldClock(), _level, this, frameSeams) { Spoke = start.Spoke, ResetSkyFlag = true };
        (_clearSeams, Clearing) = MakeClearing();
        Simulation.Clock.SetSeconds(start.WorldClockSeconds);
        Sky = frameSeams.Sky;
        // the view distance the start-up's options give (the image's 16 never plays: ConfigOptions_Load_ sets it before the game)
        Sky.ViewDistance = start.ViewDistance;
        var state = new GameState(_roster, World, party, Motion, _random);
        // the save's ready modes and data, as RestoreCurrentGame_ reads them (the walk started them at 0 and -1)
        if (start.Ready is { } ready)
        {
            ready.Modes.ToArray().CopyTo(Controls.Modes, 0);
            ready.Data.ToArray().CopyTo(Controls.Data, 0);
        }
        start.ReadyTargets?.ToArray().CopyTo(Controls.Targets, 0);
        var nav = start.Nav is { } files ? WalkNavigation.Build(files, level, _mover) : new NavTables();
        var leaves = start.Nav is { } source ? source.Interiors.ToDictionary(i => i.Key, i => i.Value.LeafToPoint) : new Dictionary<int, IReadOnlyList<short>>();
        var creatureTurning = new CreatureTurning(_roster, World) { Ships = _partySeams.Ships };
        _creatureSeams = new WalkCreatureSeams(_roster, World, _level, level, moveSeams, _mover, _clip, creatureTurning, turning, leaves, animations, _random, sounds) { GameRules = start.GameRules };
        // the steered member turns to its locked target as the creatures turn (MonsterRotate_)
        _partySeams.Rotate = moveSeams.Rotate = (slot, heading) => creatureTurning.Rotate(slot, heading, _frameMs, (int)Simulation.UpdateFrequency, Steered);
        var targetFacts = new TargetFacts();
        foreach (var member in start.Members)
        {
            targetFacts.Members[member.Slot] = member.Record;
        }
        var targets = new TargetSearch(World, _creatureSeams, _random, targetFacts);
        // the frame's march order step (gMarchOrder: the target search and FindATarget_ read it); the load's tail runs it first
        MarchOrder = new MarchOrder(_roster, targetFacts);
        var paths = new PathFinder(World, _creatureSeams, _random, nav, new PathAvoidance(World, () => level.Tiles, _creatureSeams));
        _creatureSeams.Targets = targets;
        _creatureSeams.Walker = new CreatureWalker(World, paths, targets, _creatureSeams, _random);
        // the turns call the C# fight (FightTurnSeams, as the oracle's wiring), and the members run their real turn
        var memberSeams = new WalkMemberSeams(_creatureSeams, Motion, m => _marching.March(m, _partyFrame), () => Clicks, m => Events?.MemberMoved(m), animations, () => _upkeep ??= UpkeepOf(start, party), Simulation);
        var turnSeams = TurnSeams = new FightTurnSeams(memberSeams, () => Fight!, () => Deeds!);
        _decisions = new CreatureDecisions(_roster, World, _random, turnSeams);
        _creatureTurn = new CreatureTurn(_roster, World, Motion, _decisions, creatureTurning, _random, turnSeams) { GameRules = start.GameRules };
        _memberTurn = new PartyMemberTurn(_roster, World, Motion, _decisions, _creatureTurn, _random, turnSeams);
        var items = start.ItemKinds.Count > 0 ? start.ItemKinds : [.. Enumerable.Range(0, ItemSlots).Select(_ => new ItemKind())];
        // the messages: the fight's, the deeds' and the spells' reports become the game's lines in the dialog window; none where the game's texts are missing
        // the speech queue over the speech files (its talk bits time the NPCs' and the narrator's talk), run by the frame after the
        // driver's time passed; the NPCs' talking gestures
        _speechDriver = new WalkSpeechDriver(start.Speech.Exists, start.Speech.PlayMs, SoundCues, sounds.Stage, mon => (_roster[mon].Height, _roster[mon].Species));
        Speech = new SpeechQueue(_speechDriver, mon => _roster[mon].Species, start.Speech.Folders);
        _creatureSeams.Speaking = mon => mon is >= 0 and <= SpeechQueue.NarratorSpeaker && Speech.TalkBit(mon) != 0;
        var gestures = new TalkGestures(_roster, _random, new WalkTalkGestureSeams(animations, () => Npcs?.Acts));
        Messages = start.Texts is { } texts
            ? new WalkMessages(texts, _roster, party, items, start.Spells, () => Fight!.Landing.Message, () => Fight!.Damage.MadeLine, Speech, gestures, defender => FightSeams!.TakeBrokenArmor(defender), slot => start.Props.TryGetValue(slot, out var prop) ? prop.Name : string.Empty, () => Fight!.Damage.SurvivalLine)
            : null;
        // the fight's log: every rule's lines go to the messages (none where the game's texts are missing)
        var reports = Log = new CombatLog(Messages);
        FightSeams = new WalkFightSeams(_roster, World, animations, _mover, reports, _random, sounds, party);
        FightSeams.BlowShown = Messages is null ? null : Messages.BlowShown;
        // the deeds are built over the fight and answer through PortedFightSeams, PortedQueueDeeds and FightTurnSeams; the fight's own tables come from it;
        // the witness notes which blow is under way for its message
        var blowStarts = Messages is null ? (_, _, _) => { } : new Action<int, int, int>(Messages.BlowStarts);
        // the world states are the events' array, so a kill's quest flags (the fight's) and the spells' states are the ones the triggers watch;
        // a fresh set where the save has no events
        var stateBytes = start.Events?.WorldStates ?? new byte[WorldStates.PerSpoke * SpokeCount];
        Fight = new Fight.Fight(_roster, World, party, Motion, items, start.FightSounds, _decisions, _random, new WalkBlowWitness(new PortedFightSeams(FightSeams, () => Deeds!), blowStarts),
            new PortedQueueDeeds(FightSeams, () => Deeds!), stateBytes);
        var states = new WorldStates(stateBytes, start.Spoke);
        // the level kind from the save; the portals, calls home and members' home towns are put on it by SeedFromTheSave
        var spellWorld = _spellWorld = new SpellWorld { Spoke = start.Spoke, SafeMode = start.SafeMode };
        // the level's item objects (missiles, drops, a box's treasure, loot) and the missiles' flight in the C# (MissileParts); the sweep through
        // the level's objects is ObjectCollider's. The thrown weapon's return is ItemDeeds' too, reached through WalkMissileSeams.ReturnItem: MissileParts cannot be
        // given the item deeds, which are built after the fight's deeds (their inventory needs FightDeeds.Spells and Weapons)
        ItemObjects = new WalkItemObjects(start, items, World, _registry, _level, _mover, _roster, ItemSweep, _random);
        var groups = start.Members.ToDictionary(m => m.Slot, m => (int)m.Group);
        var missileSeams = new WalkMissileSeams(World, _registry, _level, ItemObjects, _creatureSeams.LevelLine, () => Items!.World, () => Items!.Deeds,
            m => groups.GetValueOrDefault(m), () => Messages?.MissileShown(), Animations);
        // the fight's deeds get the spells' helpers (SpellEffects over the creatures' search), so a landing spell does its damage in the C#
        var spellSeams = SpellSeams = new WalkSpellEffectSeams(reports, sounds) { Creatures = _roster, Minds = new Scripts.MindReading(_roster, _random, new WalkMindSeams(() => Messages)) };
        // and the line helpers' seams, with the summoning over the walk's world (a summoned creature is made by MakeCreature);
        // the summons' slots are the fight's own (one state, gConjureSlot)
        var lineSeams = new WalkSpellLineSeams(reports, _level, World, _roster, () => Effects!);
        // the summons' grid (slotPos, slotIdx) is the random encounters' too
        var conjured = Conjured = new ConjureState(Fight.Flags.Conjured);
        var summons = new SummonParts(() => level.Tiles, conjured, TrigTables.Game, RulesHere: true,
            new WalkSummonSeams(_level, World, _roster, _creatureSeams, _mover, MakeCreature) { Holds = () => Events?.World.Holds, GameRules = start.GameRules });
        var deedSeams = new WalkDeedSeams(_roster, World, () => _creatureTurn, () => _creatureSeams.Frame, animations, _creatureSeams, reports, ItemObjects.Attachments, sounds, start.Spells, RiderLanding());
        _riders = new RiderSwap(_roster, deedSeams);
        Deeds = new FightDeeds(Fight, _roster, World, party, items, start.Spells, states, start.FightSounds, _decisions, Motion, spellWorld, _random, new PortedFightSeams(FightSeams, () => Deeds!),
            deedSeams, spellSeams, targets, spellSeams, lineSeams, missiles: new MissileParts(new MissileTable(), TrigTables.Game, RulesHere: true, missileSeams, collider), summons: summons);
        // the game time's speed and the frame's game time, as MonsterUpdate_ works them out
        Time = new GameTime(_roster, Motion, _decisions);
        Fight.Rules.PhaseMultiplier = Time.PhaseMultiplier;
        // the party's inventory: the items' rules over the save's records (one composition file, WalkInventory)
        Inventory = new WalkInventory(party, items, start.ItemIcons, start.SpellPlaces, _roster, _random, Fight.Damage, Deeds.Spells, Deeds.Weapons, Levels = LevelRulesOf(start));
        // a made creature's set-up (MonsterEntry_'s rules: InitMONSToMonster_, its loot and worn items), over the fight's dice and the items' treasure
        _entry = new CreatureEntry(_roster, Deeds.Air, Fight.Damage, new TreasureRules(start.TreasureLists, Inventory.Maker, _random), items, _random, ItemObjects.Attachments, new WalkBodyLookSeams(World, _creatureSeams.Appearance, start.HelmHair)) { Difficulty = start.Difficulty };
        ItemObjects.WeaponsReset = mon => _entry.ResetWeapons(mon, Load!.TemplateOf(mon));
        // the item use rules (the mode balls' use list, the sheet's use of an item)
        ItemUseLines = new WalkItemUse(Deeds.Sheet) { Creatures = member => _roster[member], Hurt = (member, amount) => Fight.Damage.Hurt(member, amount, -1, -1, -1) };
        ItemUse = new ItemUse(items, start.SpellPlaces, Deeds.Spells.ItemSpell, Inventory.Equipment, _roster, Inventory.Members, _random, ItemUseLines, ItemUseLines);
        // the charges are the item rules' (WalkInventory's ChargeRules; FightDeeds cannot take the charges' parts, see WalkFightSeams.DepleteMemberCharges)
        (FightSeams.Charges, FightSeams.HandObjects, FightSeams.Pack, FightSeams.ItemList) = (Inventory.Charges, ItemObjects, Inventory.Inventory, () => Items!.World);
        (_creatureSeams.Attachments, _creatureSeams.ClearAttackQueue) = (ItemObjects.Attachments, mon => Fight.Queue.RemoveCreature(mon, true, FightSeams));
        deedSeams.Inventory = Inventory;
        // the level's party and creatures; its random draws are the game's first (LevelLoad.Run keeps their order)
        (Load, FoliageKinds) = LoadTheLevel(start, state, animations, items, frameSeams);
        (EventDeeds, Events) = WireEvents(start, state, nav, party, creatureTurning, frameSeams, sounds, targetFacts);
        // the items in the world (boxes, traps, world items, item deeds) and the members' requests about objects; the events' object ids and switches where the save has them
        Items = new WalkItemsInWorld(start, state, sounds, Fight, Deeds, FightSeams, ItemObjects, Inventory, Events?.World.Ids ?? new ObjectIds(new int[SpokeCount], []),
            Events?.World.Switches ?? [new EventSwitch()], (member, tag, slot, power) => Events?.HitTheSwitch(member, tag, slot, power), Controls);
        Requests = new ItemRequests(Controls, Motion, _roster, Items);
        (deedSeams.Items, spellSeams.Items, deedSeams.Allies, FightSeams.Regrow) = (Items, Items, Allies = new AllySpellTargets(_roster, World, targets) { GameRules = start.GameRules }, Items.Regrow);
        WireProps(start, deedSeams);
        Inventory.Dropping = (kind, member, lifted, item) => Requests.DropItem(kind, DropPlace(member, lifted), item);
        // the spells' effects, made by a cast or a spell landing, run by the frame; their sweep is ModelSweep over the object sweep, as the missiles'
        var effectSweep = new ModelSweep(_roster, World, _random, new PortedMissileSeams(missileSeams, Fight, Deeds.Spells, new LevelObjectSweep(_roster, World, collider)));
        var effectSeams = new WalkEffectSeams(_creatureSeams.LevelLineStopping, _creatureSeams.LevelLine, at => _creatureSeams.IsWater(at, -1), effectSweep, _mover,
            Deeds.SpellHitsAt, start.EffectSetFrames,
            start.EffectModelFrames, _level, World) { Surfaces = _creatureSeams.Surfaces, Sounds = sounds, Clip = _clip, ClipOptionsNow = () => _mover.ClipOptionsNow, SetPictures = start.EffectSetPictures, MasterPicture = start.TwistedMasterSize };
        Effects = new WalkEffects(_roster, World, _random, sounds.Forked, start.Spells, effectSeams, new WalkAccumulationSeams(World, Fight, () => Deeds, _decisions, () => Effects!, sounds, Messages, _roster),
            EffectPool = new WalkEffectPoolSeams(_level, level) { Surfaces = _creatureSeams.Surfaces }, start.BurstTypes, start.GameRules); // the plasma, bubbles, chain lightning; bursts
        StartWeather(start);
        WireEffects(spellSeams, missileSeams, deedSeams);
        // the props' fires (the Mystic and Black Fire props), started as the level's objects are loaded; an event's twiddle switches a Mystic Fire
        PropFires = new WalkPropEmitters(Effects.Emitters.Props);
        PropFires.Start(World.TerrainObjects, start.Props);
        if (EventDeeds is not null)
        {
            EventDeeds.Twiddled = PropFires.Twiddle;
        }
        // a creature breathing under water makes the bubbles (kind 43), as BreathUnderwater_ tells NetMsg_EFX_
        _creatureSeams.BubblesRule = Bubbles;
        FightSeams.QueuedEffects = new QueuedEffectStart(_roster, World, Effects.Making.Tell);
        FightSeams.HitEffects = new CombatEffectStart(_roster, World, Effects.Making.Tell); // a hit's visual (CombatEffect_) is told as the queued effects are
        WireItemTexts(start.Texts);
        // the NPCs' talk: the NPC machine over the level's NPCs, its seams answered by the walk (WalkNpcSeams); the world states are the fight's and events'
        var npcSeams = new WalkNpcSeams(party, Inventory.Inventory, Deeds.Sheet, Fight, Deeds.Spells, _decisions, Messages is null ? null : Messages.StandIn,
            slot => Messages?.Text.MyName(slot) ?? $"creature {slot}", animations, Levels, () => ItemUse) { Sounds = sounds, DroppedItemsTaken = ItemObjects.RemoveMade };
        // an NPC's GOTO finds its nav point (the load's scripts send NPCs on their way: creature 17's goal at frame 1)
        WireLateSeams(frameSeams, npcSeams, targets, nav);
        Npcs = new WalkNpcTalk(start, state, states, npcSeams, targets, () => Steered, Fight.Book, Inventory, Deeds.Spells, slot => Messages?.Text.MyName(slot) ?? $"creature {slot}");
        // the talk's lexicon; an NPC's message teaches its keywords (NpcMsgAddKeys_), a locked reply clears the member's request (ClearPCLexiReq_)
        LexiconWorld = new WalkLexiconWorld(this) { Steered = _start.Steered };
        Lexicon = new Screens.MemberLexicon(Npcs.Lexicon, LexiconWorld, Controls);
        Npcs.TalkSeams.KeysHeard = Lexicon.AddKeys;
        Npcs.Local.LexiconCleared = member => Lexicon.Clear(member, toTop: true);
        WireTalk(gestures, npcSeams, deedSeams, memberSeams);
        EnterTheLevelsCreatures(start, frameSeams);
        Torches = start.Torches.Copy();
        PartyRest = StartRest(start, party);
        Clicks = Events is null ? null : ClicksOn(Events, start, state, spellWorld);
        SetUpSegmentsAndRiding(start, deedSeams, frameSeams);
        // the random encounters (RollForRandomEncounter_, GenerateEncounter_), over the image's tables, the summons' grid and the walk's world
        var encounterSeams = new WalkEncounterSeams(_level, level.Interiors, World, _roster, _creatureSeams, _mover, MakeCreature,
            m => Events?.FindATarget(m) ?? m, paths) { MemberTalk = MemberTalk };
        Encounters = new RandomEncounters(_roster, World, () => level.Tiles, party, Deeds.Sheet, start.EncounterTables, EncounterState, conjured, TrigTables.Game, Fight.Damage, _random,
            encounterSeams) { GameRules = start.GameRules };
        var objectMoves = WireTheRulesParts(lineSeams, party);
        Loose = new LooseObjects(World, () => (ItemObjects.Objects.First, ItemObjects.Objects.End), _mover.PushList, objectMoves);
        // the segment's slots and lists; the fauna's spawn, over the encounters' seams, grid and ring spot
        TakeTheSegmentsSlots(start);
        Fauna = new Fauna(FaunaState, _roster, World, start.EncounterTables, conjured, Encounters, EncounterState, Fight.Damage, _random, encounterSeams, new WalkFaunaSeams(Clearing));
        Purges = WireThePurges(conjured);
        _partySeams.Encounter = member => Encounters.Roll(member, force: true, EncounterFacts());
        WalkPartyWiring.Wire(_partySeams, WithLatches(memberSeams), new PartyWiringParts(_roster, World, moveSeams.Pusher, Fight.Damage, Deeds.Sheet, party, ItemObjects, items, Inventory, Requests, Simulation, () => _frameMs, start.Spoke, Pulls(start, objectMoves), Seating, Messages, objectMoves, _mover.PushList));
        // the marching order's fades are the creatures' own (the members fade as they fall in behind their row's leader)
        _partySeams.Fade = (mon, direction, level, target, period) => _creatureTurn.BeginFade(mon, _roster[mon], World.CreatureObjects[mon], direction, level, target, period, _creatureSeams.Frame);
        // the load's view: Deep6Spoke_ makes the steered member the camera man (SetCamMan_) and puts the camera on it before the first frame
        // orig: Deep6Spoke_ (d6spoke.c); as the original behaves: PCToCam_(gCamMan, gCamera), after NewPLoc_ and SetCamMan_; C# (ViewCamera.Update)
        _viewFrame = new ViewFrame(0f, false, _start.OwnCamera, SmartCamera: true);
        LoadView(CameraMan);
    }

    // ---- what the frame's steps read (FrameSteps) ----

    /// <summary>The frame's whole milliseconds (<c>g_frameMS</c>).</summary>
    internal int FrameMs => _frameMs;

    /// <summary>The frame's time in seconds.</summary>
    internal float FrameSeconds => (float)(_frameMs / MsPerSecond);

    // time_throttle, as the frame's clock takes it
    internal float FrameThrottle => _frameMs / ThrottleBase;

    /// <summary>The level's number (<c>gSpokeNumber</c>).</summary>
    internal int Spoke => _start.Spoke;

    /// <summary>Whether the view is the camera man's own (the save's camera flag).</summary>
    internal bool OwnCamera => _start.OwnCamera;

    /// <summary>This machine runs the world: single play, or the network's controller (<c>!gMultiPlayer || gController</c>).</summary>
    internal bool OwnsTheWorld => !_net.MultiPlayer || _net.Controller;

    /// <summary>The members' records.</summary>
    internal Party Party { get; }

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    internal IGround Ground => _mover;

    /// <summary>The party's march order (<c>gMarchOrder</c>).</summary>
    internal MarchOrder MarchOrder { get; }

    /// <summary>The party's game minute (<c>RestUp_</c>).</summary>
    internal Characters.PartyRest PartyRest { get; }

    /// <summary>The level's fauna.</summary>
    internal Fauna Fauna { get; }

    /// <summary>The encounters' and the summons' purges.</summary>
    internal CreaturePurges Purges { get; }

    /// <summary>The loose props' and items' physics.</summary>
    internal LooseObjects Loose { get; }

    /// <summary>The speech files' driver.</summary>
    internal WalkSpeechDriver SpeechDriver => _speechDriver;

    /// <summary>The world's sound cues (the walk takes them into its frames).</summary>
    public SoundCues SoundCues { get; } = new();

    /// <summary>The world's sounds: the seams' requests, the placed sounds, the ambient slots, the bell.</summary>
    public WorldSounds Sounds { get; }

    /// <summary>The NPCs' talk: the NPC machine over the level's NPCs.</summary>
    public WalkNpcTalk Npcs { get; }

    /// <summary>The walk's answers to the events' instructions' callees, or null where the save has no events.</summary>
    public WalkEventDeedSeams? EventDeeds { get; }

    /// <summary>The level's event chain, or null where the save has no events.</summary>
    public WalkEvents? Events { get; }

    /// <summary>The player's clicks and the steered member's order, or null where the save has no events.</summary>
    public WalkClicks? Clicks { get; }

    /// <summary>The object tests: the walk's moves and the missiles' sweep through the level's objects.</summary>
    public ObjectCollider Collider { get; }

    /// <summary>The spells' effects.</summary>
    public WalkEffects Effects { get; }

    /// <summary>The C# fight.</summary>
    public Fight.Fight Fight { get; }

    /// <summary>The walk's messages and the dialog window, or null where the game's texts are missing.</summary>
    public WalkMessages? Messages { get; }

    /// <summary>The deeds: the weapon choice, spells, theft, items, special deeds and smashing.</summary>
    public FightDeeds Deeds { get; }

    /// <summary>The walk's answers to the fight's seams.</summary>
    public WalkFightSeams FightSeams { get; }

    /// <summary>The fight's log, with the fight's last lines.</summary>
    public CombatLog Log { get; }

    /// <summary>The animation sets every rule asks (asets.c, the queue of monster.c).</summary>
    public IAnimationSets Animations { get; }

    /// <summary>The party's controls: the ready modes and data, the inspection, the action lock.</summary>
    public PartyControls Controls { get; } = new();

    /// <summary>The talk's lexicon: the members' keywords, the list, the text typed.</summary>
    public Screens.MemberLexicon Lexicon { get; }

    /// <summary>The lexicon's facts over the walk; the interface sets its steered member.</summary>
    public WalkLexiconWorld LexiconWorld { get; }

    /// <summary>The level's item objects.</summary>
    public WalkItemObjects ItemObjects { get; }

    /// <summary>The items in the world: boxes, traps, world items, item deeds.</summary>
    public WalkItemsInWorld Items { get; }

    /// <summary>The members' requests about objects: taking, inspecting, hitting a switch, disarming, dropping.</summary>
    public ItemRequests Requests { get; }

    /// <summary>Each member's ready mode (<c>gPCReadyMode</c>); the interface's mode balls set it (<see cref="Screens.ModeBalls"/>).</summary>
    public int[] ReadyModes => Controls.Modes;

    /// <summary>Each member's ready data (<c>gPCReadyData</c>): in the use-item ready mode, the pack slot readied.</summary>
    public int[] ReadyData => Controls.Data;

    /// <summary>
    /// The effect key: the steered member starts an effect of a kind at the nearest live creature of the level, from chest to chest, through
    /// <c>EFX_Init_</c>'s C# (kind 46 is chain lightning: <c>CastSpell_</c> queues it for the creature spells 1013 and 1045, which the members do not have).
    /// STAND-IN(CastSpell_, ATQCheck_): start the effect directly for display. Returns its slot, or -1 if no effect was made or no creature is alive.
    /// </summary>
    // orig: CastSpell_ (combat.c), ATQCheck_ (atqlist.c); STAND-IN(CastSpell_, ATQCheck_): the host starts the effect directly.
    // the start is EFX_Init_'s C#
    public int StartEffectAtNearest(int kind, int spell)
    {
        var member = _roster[Steered];
        var target = -1;
        var best = double.MaxValue;
        foreach (var (slot, body) in World.CreatureObjects)
        {
            var c = _roster[slot];
            if (slot < CreatureTable.PartySlots || c.InUse == 0 || c.DeathState != 0)
            {
                continue;
            }
            var reach = Collision.VectorMath.Magnitude(Collision.VectorMath.Delta(c.Position, member.Position));
            if (reach < best)
            {
                best = reach;
                target = slot;
            }
        }
        if (target < 0)
        {
            return -1;
        }
        var from = Chest(member);
        var to = Chest(_roster[target]);
        return Effects.Making.Make(kind, from, to, Steered, target, spell, 0, facing: Missiles.MissileGeometry.Facing(from, to));
    }

    // the straight line between two creatures' collision bases as the level stops it: its flags (NpcOKToTalk_'s CameraHit_)
    private int ViewLine(int from, int to)
    {
        var end = World.CreatureObjects[to].CollisionBase;
        return _creatureSeams.LevelLine(World.CreatureObjects[from].CollisionBase, ref end);
    }

    // NpcLeaveAll_'s C# (KillBookkeeping.NpcLeavesAll) over the one reply state: the fight's copy of _PCReply's two words is filled from the talk's
    // (NpcMessages.Replies) before and written back after (STAND-IN(-): one memory where the C# keeps two)
    // orig: NpcLeaveAll_ (npc.c); _PCReply (d6glob.c)
    private void NpcLeavesAll(int npc)
    {
        var book = Fight.Book;
        var replies = Npcs.Messages.Replies;
        for (var m = 0; m < replies.Length; m++)
        {
            book.ReplyOpen[m] = replies[m].Waiting;
            book.ReplyFrom[m] = replies[m].Npc;
        }
        Deeds.Bookkeeping.NpcLeavesAll(npc);
        for (var m = 0; m < replies.Length; m++)
        {
            replies[m].Waiting = book.ReplyOpen[m];
        }
    }

    // a creature's chest, three quarters of its height above its place (as init_chain_lightning_ aims its forks)
    private static Vec3 Chest(Creature c) => c.Position with { Y = c.Position.Y + c.Height * 0.75f };


    // where an item dropped falls from: the member's place, raised by its model's height (model +0x6A0, the body's ModelLift) when lifted
    // orig: NetMsg_DROPITEM_ (network.c); its callers' place (the sheet's drop: Y 2,080.5 + 832.5, then DropItemInTheWorld_'s 256, in session 17)
    private Vec3 DropPlace(int member, bool lifted)
    {
        var c = _roster[member];
        return lifted ? c.Position with { Y = c.Position.Y + World.CreatureObjects[member].ModelLift } : c.Position;
    }

    /// <summary>The party's inventory.</summary>
    public WalkInventory Inventory { get; }

    /// <summary>The item use rules.</summary>
    public ItemUse ItemUse { get; }

    /// <summary>What the item use rules asked to be shown.</summary>
    public WalkItemUse ItemUseLines { get; }

    /// <summary>A member lets go of its target: a mode ball's first deed.</summary>
    // orig: ProcessModeOp_ (d6spoke.c) calls Monster_SetTarget_ (monster.c); with -1 and 0
    public void LetGoTarget(int member) => _decisions.SetTarget(member, -1, 0);

    /// <summary>The creature table.</summary>
    public CreatureTable Creatures => _roster;

    /// <summary>The creatures and objects.</summary>
    public ObjectWorld World { get; } = new();

    /// <summary>The party's motion state.</summary>
    public PartyMotion Motion { get; } = new();

    /// <summary>The steered member's body.</summary>
    public BodyInertia Body { get; } = new();

    /// <summary>The view.</summary>
    public CameraState Camera { get; } = new();

    /// <summary>The props' fires.</summary>
    public WalkPropEmitters PropFires { get; }

    /// <summary>The game's generator (the level-up's draws).</summary>
    public GameRandom Random => _random;

    /// <summary>The level's map (its explored masks and markers), null where the level has none; the runner gives it at the level's load.</summary>
    public Automap.LevelAutomap? Automap { get; set; }

    /// <summary>The ported frame.</summary>
    public Simulation Simulation { get; }

    /// <summary>The sky's and the fog's colours, written by the frame's sky step; read-only for a renderer.</summary>
    public Atmosphere.Sky Sky { get; }

    /// <summary>The last frame's published state.</summary>
    public WorldFramePublished Published { get; private set; }

    // a nav point by its number: the open terrain's (-1) by the load's map of the nav file's records to points (each nav record is its own number; another record
    // is none), an interior's by the interior's lookup (GetNavPntIdx_); null where the number names none
    // orig: LoadTerrainNavPnts_ (scenload.c), _terrnavid2idx (scenload.c), GetNavPntIdx_ (nav_sys.c); as the original behaves
    // C: the terrain's map is the identity over the nav records: a record of another kind leaves its number 0, which the walk's points mark by an empty head entry
    private Vec3? NavPointOf(NavTables nav, int bsp, int id)
    {
        if (bsp == -1)
        {
            var points = _start.Nav?.Terrain;
            return nav.Terrain is { } terrain && points is not null && id > 0 && id < terrain.Count && id < points.Count && points[id].Links != points[0].Links
                ? terrain.Nodes[id].Position : null;
        }
        var index = Events?.NavPointIndex(bsp, id) ?? 0;
        return index > 0 && nav.Areas.TryGetValue(bsp, out var area) && index < area.Count ? area.Nodes[index].Position : null;
    }

    /// <summary>
    /// A creature of a kind is made at a place, turned, after a target, with the maker's flags (a summoning, an encounter, the fauna): in the slot given, or a new one
    /// after the last (-1). Its slot, or -1 when the kind has no template.
    /// </summary>
    // orig: CreateMonsterObject_, RECreateMonsterObject_ (scenload.c), MonsterEntry_ (monster.c); C# (LevelLoad.MakeCreature)
    public int MakeCreature(int slot, int kind, Vec3 at, Vec3 angles, int target, int flags) => Load.MakeCreature(slot, kind, at, angles, target, flags, Events?.World.Holds, Npcs);

    /// <summary>The kind each record of the level's foliage list drew as the level loaded, an index into the list's kinds: the scene places that tree.</summary>
    public IReadOnlyList<int> FoliageKinds { get; private set; } = [];

    /// <summary>The creatures made while the walk runs (summoned), by slot; the scene draws them.</summary>
    public IReadOnlyCollection<int> MadeCreatures => Load.MadeCreatures;

    /// <summary>The level's load: the party, the creatures and the placed objects (a scene's props are placed through it).</summary>
    public LevelLoad Load { get; }

    /// <summary>One more turn of the pump in a frame: a loop entered from the world loop pumps at its own top too (the talk's first turn).</summary>
    /// <param name="frameMs">The frame's whole milliseconds (<c>g_frameMS</c>).</param>
    // orig: Deep6Spoke_, InputKeyStr_ (d6spoke.c), CheckW95Msg_ (d6win95.c); the first pumps before it calls the second, whose
    // loop pumps again at its top
    public void Pump(int frameMs) => Simulation.Clock.PumpTick(frameMs, RunningStatusFlag, _net);

    /// <summary>One turn of the movement loop: the clock, the steering and the world frame, then the keys that the next frame's move consumes.</summary>
    /// <param name="keys">The keys held.</param>
    /// <param name="frameMs">The frame's whole milliseconds (<c>g_frameMS</c>).</param>
    /// <param name="pick">The object under the cursor (none yet).</param>
    /// <param name="pointer">The cursor and the buttons of this turn (the mouse's look).</param>
    public void Turn(MovementKeys keys, int frameMs, uint pick, Screens.ScreenPointer pointer = default)
    {
        _frameMs = frameMs;
        var seconds = (float)(frameMs / MsPerSecond);
        var clock = new FrameClock(frameMs, frameMs / ThrottleBase, seconds);
        Simulation.Clock.PumpTick(frameMs, RunningStatusFlag, _net);
        _partySeams.Physics = new PhysicsFrame(seconds, Gravity, SwimSink, JumpVelocity, DesignPace: true);
        _creatureSeams.Physics = _partySeams.Physics;
        _partyFrame = new PartyFrame(clock, Simulation.Ramping, EncounterState.Distance, _start.Spoke, Time.PhaseMultiplier, keys.Run, _start.OwnCamera, Steered);
        _viewFrame = new ViewFrame(seconds, keys.Run, _start.OwnCamera, SmartCamera: true);
        Published = Simulation.MovementTurn(new WorldFrameInput(frameMs, seconds, pick, Steered, _net, SoundsOff: false), new FrameView(Camera, CameraMan, IsMain: true));
        // the frame's draw holds the cursor for a look (DrawTargetName_), then ProcessMouseIO_'s world half puts the look's turn in the move
        // vectors and its walking flags beside the keys'; ProcessKeyboardIO_ -> ViewCam_Walking_ adds the keys' for the next turn
        Mouse.AfterDraw(Interface.PointerRules.NamedTarget(pick, slot => _roster[slot].Type?.KindFlags ?? 0, slot => (Clicks as ITargetActionSeams)?.Prop(slot), EntityNamed));
        Mouse.Read(0, pointer, () => MouseMotion(), frameMs, _vectors, (x, y) => InterfaceFieldAt(x, y), keys, MoveArrows.FieldCount > 0, MoveArrows.FirstField);
        var m = Mouse.Keys;
        keys = keys with
        {
            Forward = keys.Forward || m.Forward, Back = keys.Back || m.Back, MoveLeft = keys.MoveLeft || m.StepLeft, MoveRight = keys.MoveRight || m.StepRight,
            LookLeft = keys.LookLeft || m.LookLeft, LookRight = keys.LookRight || m.LookRight,
        };
        Body.Walk(World.CreatureObjects[CameraMan], keys, clock, _vectors, World);
        _viewCamera.TakeRoll(Camera, _vectors.ViewRoll);
    }

    /// <inheritdoc />
    public void PartyFollow() => _decisions.Follow(Motion, Steered, _net.MultiPlayer);

    /// <inheritdoc />
    public void Steer(int member)
    {
        // D6ProcessMoveIO_ reads gMonstersRamping after CheckFightRamp_ (MovementLoop_'s first call) set it this frame; the frame's facts
        // were taken before it, so a fight's first ramped step came one frame late
        _steering.ProcessMoveInput(member, _vectors, _partyFrame with { Ramping = Simulation.Ramping });
        // the point the original's state trace writes its line (the entry of D6ProcessSpoke_, after D6ProcessMoveIO_)
        FrameStarting?.Invoke();
    }

    /// <summary>
    /// Called once a frame where the original's state trace takes its line: after the steering (<c>D6ProcessMoveIO_</c>), before the world frame (<c>D6ProcessSpoke_</c>).
    /// The replay reads the state here; null in a game.
    /// </summary>
    // new: an observer, no work of the original's
    public Action? FrameStarting { get; set; }

    /// <summary>The mouse's world half: the look, its hold of the cursor, the walking it does.</summary>
    /// <remarks>The GOG edition's options (the up-down dead zone removed): the user's game and its recordings are GOG's.</remarks>
    public MouseLook Mouse { get; private set; } = new(MouseOptions.Gog, WorldViewArea.Initial);

    /// <summary>
    /// The original's options a host's settings chose, set where the rules read them (the encounters' frequency, the difficulty, the safe mode, the view
    /// distance, the mouse's options, the fight speed), as the original's options screen sets its globals. A replay never calls it: the world keeps the values it starts with.
    /// </summary>
    // orig: GameOptions_Update_, GraphicsOptions_Update_, KeyboardOptions_Update_ (config.c); the globals they set
    public void UseOptions(RuleOptions options)
    {
        EncounterState.SpawnFrequency = options.SpawnFrequency;
        _entry.Difficulty = options.Difficulty;
        _spellWorld.SafeMode = options.SafeMode;
        Sky.ViewDistance = options.ViewDistance;
        MoveArrows.Shown = options.MoveArrows;
        Mouse = new MouseLook(options.Mouse, WorldViewArea.Initial);
        // the fight speed (GameOptions_Update_ sets the running clock too), the fight's copy of the multiplier with it
        Time.UseOptionsClock(options.PhaseClock);
        Fight.Rules.PhaseMultiplier = Time.PhaseMultiplier;
    }

    /// <summary>The speech queue: the lines waiting to be spoken and the talk bits.</summary>
    public SpeechQueue Speech { get; }

    /// <summary>
    /// No speech starts, as in the oracle's runs with the sound off (the session's reference was recorded so): each segment of a found speech file ends at the
    /// queue's next step. Off by default: a started file plays for its play time.
    /// </summary>
    public bool SoundOff
    {
        get => _speechDriver.SoundOff;
        set => _speechDriver.SoundOff = value;
    }

    /// <summary>
    /// The platform's mouse motion since the last read (<c>GetMouseDelta_</c>): a game answers with its host's (<c>FrameInput.MouseMoveX</c>),
    /// a replay with the original's; none until one is given.
    /// </summary>
    public Func<(int X, int Y)> MouseMotion { get; set; } = () => (0, 0);

    /// <summary>The interface's field under a place (1 the first, 0 none): the look stops on it. None until the interface is built.</summary>
    public Func<int, int, int> InterfaceFieldAt { get; set; } = (_, _) => 0;

    /// <summary>The member the player steers (<c>gPCaop</c>, <c>gPCidx</c>): the walk's body, view and followers go with it.</summary>
    public int Steered { get; private set; }

    /// <summary>The member the view is taken from (<c>gCamMan</c>); its body is not shown.</summary>
    public int CameraMan { get; private set; }

    /// <summary>
    /// Another member is steered: the old one's waiting reply is given up and its walk ended; in the same row a rider's mount passes over (labelled), else a new
    /// member under water is raised to the old one's height; the leap in progress passes to it; it leads its row, the view is taken from it, a combat target gone
    /// from play is let go, the mouse's motion history is emptied, it goes last in the turn order (<see cref="TurnOrder"/>), every member's queued deed is dropped (<see cref="ClearActions"/>), and the sky is set again.
    /// </summary>
    // orig: SetPCAOP_ (d6spoke.c); its world half, as the original behaves; the interface's half (the ball glow, the action cursor, the
    // refresh flags, the lexicon) is WorldInterface's; the sound first (sfxHandle[43], unconditional)
    public void SetSteered(int member)
    {
        SoundCues.Play(InterfaceSounds.SelectMember);
        var old = Steered;
        var o = _roster[old];
        var n = _roster[member];
        if (Npcs.Messages.Replies[old].Waiting != 0)
        {
            Npcs.Messages.AbortReply(old);
        }
        if (o.Action == CreatureAction.Walking)
        {
            o.Action = 0;
            o.ActionArg = 0;
            o.Gait = 0;
            Animations.EndWalk(old);
        }
        if (o.Group == n.Group)
        {
            if (o.Riding != -1 && n.Riding == -1)
            {
                _riders.Swap(old, member);
            }
            else if ((n.Flags & MoveFlags.HeadUnder) != 0 && X87.Below(n.Height, o.Height))
            {
                n.Position = n.Position with { Y = (float)((double)o.Position.Y + o.Height - n.Height) };
            }
            n.Flags = (n.Flags & ~MoveFlags.Impulse) | (o.Flags & MoveFlags.Impulse);
            n.ImpulseDirection = o.ImpulseDirection;
            n.ImpulseSpeed = o.ImpulseSpeed;
            o.Flags &= ~MoveFlags.Impulse;
        }
        Steered = member;
        if (Clicks is not null)
        {
            Clicks.Steered = member;
        }
        Items.Steered = member;
        if (Events is not null)
        {
            Events.World.Steered = member;
        }
        PartyEntry.Lead(member, World.Party, _roster, Motion.Follow, Motion.BannerLeader);
        SetCameraMan(member);
        LetGoOfGoneTarget(member);
        Mouse.ClearFilter();                            // ResetRemoteCamera_ jumps to ClearMouseFilter_
        TurnOrder.PutLast(member, World.Party.Count);   // the steered member goes last (SetPCAOPNextOrder_)
        ClearActions(PartyMotion.EveryMember);
        Simulation.ResetSkyFlag = true;
    }

    /// <summary>A member's queued deed is dropped, every member's for -1 (member 4's second order of frame 3,236 ended so).</summary>
    // orig: ClearActionQ_ (d6spoke.c); C# (PartyMotion.ClearActions) over the party
    public void ClearActions(int member) => Motion.ClearActions(member, World.Party, _roster);

    // SetPCAOP_: action 1 is the steered member's walk; gPCCombatID's tag bits (its top byte): 0x20 a creature, 0x48 an item or a prop

    /// <summary>The order the steering passes through the members in a turn-based fight (<c>gPCNextOrder</c>).</summary>
    public TurnOrder TurnOrder { get; } = new();

    // the member's combat target is let go when its creature is out of play or has no object, or its item or prop is no longer on the level
    // orig: SetPCAOP_ (d6spoke.c); as the original behaves
    private void LetGoOfGoneTarget(int member)
    {
        var id = (uint)Motion.CombatId[member];
        if (id == 0)
        {
            return;
        }
        var slot = new ObjectRef(id).Index;
        if (new ObjectRef(id).IsCreature)
        {
            if (_roster[slot].InUse == 0 || !World.CreatureObjects.ContainsKey(slot))
            {
                Motion.CombatId[member] = 0;
            }
        }
        else if ((new ObjectRef(id).IsItem || new ObjectRef(id).IsProp) && !World.TerrainObjects.ContainsKey(slot))
        {
            Motion.CombatId[member] = 0;
        }
    }

    // the view is taken from the member: the old camera man's body is shown again when the view is a member's own or the two are members of different rows; the
    // new one's is hidden
    // orig: SetCamMan_ (d6spoke.c); as the original behaves
    private void SetCameraMan(int member)
    {
        var old = CameraMan;
        if (_start.OwnCamera || (old < Party.Size && member < Party.Size && _roster[old].Group != _roster[member].Group))
        {
            World.CreatureObjects[old].Visible = 1;
        }
        CameraMan = member;
        World.CreatureObjects[member].Visible = 0;
        if (Events is not null)
        {
            Events.World.CameraMan = member;
        }
    }

    /// <summary>The random encounters' timers and slots.</summary>
    public EncounterState EncounterState { get; } = new();

    /// <summary>The level's fauna.</summary>
    public FaunaState FaunaState { get; } = new();

    /// <summary>The random encounters: the frame's roll, the steered member's forced roll, the events' encounters.</summary>
    public RandomEncounters Encounters { get; }

    // the events' world state byte of level 6 that lets its encounters come (WState +0x601)
    private const int SpokeSixOpenState = 0x601;

    /// <summary>What an encounter roll reads of the frame and the game now.</summary>
    // orig: RollForRandomEncounter_, GenerateEncounter_ (genenc.c)
    // g_frameMS, gSpokeNumber, gMultiPlayer, gController, gNpcStopTime, WState[0x601]
    public EncounterFrame EncounterFacts() => new(_frameMs, _start.Spoke, !_net.MultiPlayer || _net.Controller, _net.MultiPlayer, Npcs.Npc.StopTime,
        Events is { } e && e.World.States.All.Length > SpokeSixOpenState && e.World.States.All[SpokeSixOpenState] != 0);

    /// <summary>Single play: the one player is this machine's (<c>gLocalPlayer</c>).</summary>
    internal const int LocalPlayer = 1;

    /// <summary>The world's random generator's seed now (<c>Random_</c>'s seed), for the replay's comparison.</summary>
    public uint RandomSeed => _random.Seed;

    /// <summary>Sets the generator's seed from outside: the replay's seam for the draws of a screen the walk does not have; a game never calls it.</summary>
    // new: a replay seam, no work of the original's
    public void ReseedFromRecording(uint seed) => _random.Reseed(seed);

    /// <summary>
    /// The real turn of a creature; a party member (no type) has none: none is a mount, since OpMount_ wants a type with a mount, ship or raft bit.
    /// </summary>
    // orig: MonsterUpdateMON_ (monster.c); through CreatureTurn; the frame's facts as the world holds them
    public void CreatureTurn(int creature, int ticks)
    {
        if (_roster[creature].Type is null)
        {
            return;
        }
        _creatureSeams.Frame = TurnFacts();
        _creatureTurn.Run(creature, ticks, _creatureSeams.Frame);
    }

    // the facts a turn reads of the frame
    private TurnFrame TurnFacts()
    {
        var steeredHasOrder = Motion.OrderType[Steered] != 0;
        var walk = new WalkFrame(_frameMs, Simulation.UpdateFrequency, (float)(_frameMs / MsPerSecond), Simulation.CrushTick, true, _start.Spoke, Steered, steeredHasOrder, Simulation.Ramping);
        // an NPC's talk holds the random encounters' creatures out of the party's view (MonsterNpcStop_: gNpcStopTime, gViewDist,
        // gGenEncSlot); the walk passed no hold
        return new TurnFrame(walk, Time.RampUpSubtract, Time.PhaseMultiplier, false, Npcs.Npc.StopTime, Sky.ViewDistance, _net.MultiPlayer, _net.Controller, EncounterState.Creature,
            Motion.BannerLeader, SwimRollEnabled: false, SwimRoll: []);
    }

    /// <summary>The game time's speed and the frame's game time (<c>UserPhaseMult</c>, <c>gRampUpSubtract</c>).</summary>
    public GameTime Time { get; }

    /// <inheritdoc />
    public void NpcTimers(int frameMs) => _npcTimers.Run(frameMs);

    /// <summary>A member's real turn: timers, afflictions, the marching order, orders and the order walk, the queued deed (a blow), the fight's animation; its stand-ins are WalkMemberSeams'.</summary>
    // orig: MonsterUpdatePC_ (monster.c); through PartyMemberTurn
    public void MemberTurn(int member, int ticks)
    {
        var frame = TurnFacts();
        _creatureSeams.Frame = frame;
        _memberTurn.Run(member, ticks, new MemberFrame(frame, OwnedHere: true, ReadyModes, [Steered]));
    }

    /// <inheritdoc />
    public Vec3 View(FrameView view)
    {
        _viewCamera.Update(World.CreatureObjects[view.Member], view.Member, view.Camera, Body, _viewFrame);
        return view.Camera.Position;
    }
}
