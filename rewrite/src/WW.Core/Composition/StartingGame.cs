using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>One party member as a game starts it: its character's record and its creature's moving state.</summary>
/// <param name="Slot">The creature slot, 0 to 5.</param>
/// <param name="Record">The character's record, as far as the ported rules read it.</param>
/// <param name="Player">The member's player.</param>
/// <param name="Group">The marching row.</param>
/// <param name="PartyFollow">The byte copied from the row's leader.</param>
/// <param name="Position">Where it stands.</param>
/// <param name="Angles">Pitch, heading and roll in steps of 1/1024 of a turn.</param>
/// <param name="AiFlags">The AI flags word.</param>
/// <param name="Visible">Whether its object is drawn.</param>
/// <param name="WalkGoal">Where the walking code takes it.</param>
/// <param name="LastStep">The step its last move asked for.</param>
/// <param name="Height">Its body height.</param>
/// <param name="WalkSpeed">Its walking speed.</param>
/// <param name="Target">The creature it is after, -1 none.</param>
/// <param name="Riding">The creature it rides, -1 none.</param>
/// <param name="Mount">The mount slot it fills, -1 none.</param>
/// <param name="Flags">The first movement flag byte.</param>
/// <param name="Flags2">The second movement flag byte.</param>
/// <param name="State">The object's physics state.</param>
/// <param name="FallTime">Seconds since its object left the floor.</param>
/// <param name="ImpulseDirection">The direction of a blast or leap.</param>
/// <param name="ImpulseSpeed">Its speed.</param>
/// <param name="DeathState">0 alive, 3 and above dead.</param>
/// <param name="ModelLift">The collision lift of its model (half the model's height).</param>
/// <param name="ModelRadius">The model's horizontal radius.</param>
// new: what RestoreCurrentGame_ (segwrite.c) leaves in gMonster[i] and its GRAPHOBJ, as plain data: Core reads no file
public sealed record StartingMember(
    int Slot, PartyMember Record, int Player, byte Group, byte PartyFollow, Vec3 Position, Vec3 Angles, int AiFlags, bool Visible, Vec3 WalkGoal, Vec3 LastStep, float Height, float WalkSpeed,
    int Target, short Riding, short Mount, MoveFlags Flags, MoveFlags2 Flags2, PhysicsState State, float FallTime, Vec3 ImpulseDirection, float ImpulseSpeed, short DeathState, float ModelLift, float ModelRadius)
{
    /// <summary>The member's fight sheet; null where the save gave none, and the fight then reads the record's defaults.</summary>
    public StartingMemberFight? Fight { get; init; }

    /// <summary>The body model's animation sets: its sequences, which the fight's animation steps through, and which are loaded; null without a model.</summary>
    public Creatures.ModelAnimations? Animations { get; init; }

    /// <summary>The body model's attach points; null without a model.</summary>
    public Physics.ModelAttachments? Attachments { get; init; }

    /// <summary>The body model's frames' moves and turns; null without a model.</summary>
    public Physics.ModelFrameMotion? FrameMotion { get; init; }

    /// <summary>Its body model's polygon group count (the first part's), below which eye polygons can be shown.</summary>
    // orig: TwiddleEyes_ (monster.c); the byte its code reads through the object's model (+0x68, +0x68C, +0x88)
    public byte EyeParts { get; init; }

    /// <summary>The member's remembered spells, the latest first (<c>gPCSpellMemory</c>, five), -1 none.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); with gPCVampireBoon and gPCSpecOpMode, which InitSpoke_ (d6spoke.c) clears
    public IReadOnlyList<int> SpellMemory { get; init; } = [-1, -1, -1, -1, -1];

    /// <summary>The boon the member's vampirism gives now (<c>gPCVampireBoon</c>), already in its scores.</summary>
    public int VampireBoon { get; init; }

    /// <summary>The member's special operation (<c>gPCSpecOpMode</c>), 0 to 4.</summary>
    public int SpecialOperation { get; init; }

    /// <summary>The member's model is dressed in its own costume, which shuts the eyes (not polymorphed).</summary>
    // orig: PCMSetCostume_ (pcmodel.c); as the original behaves: TwiddleEyes_ (gPCModelGOBJ, 5) when the record's word +0x2762 (the polymorph form) is 0
    public bool EyesShutAtLoad { get; init; }

    /// <summary>Its model's animation sets as the party model loader reads them (each set's first and last frame): the sheet's left box animates them.</summary>
    public IReadOnlyList<(int First, int Last)> ModelSets { get; init; } = [];

    /// <summary>The frame its object shows (the saved man record's; 0 for a member made afresh): the object keeps it, and the frame's move, while the member is not drawn.</summary>
    // orig: LoadNetManToMan_ (network.c); the object's frame from the record's +246
    public int Frame { get; init; }

    /// <summary>Writes the member's saved man record's fields (the fade, the air, the animation) into its creature; null where the save has none.</summary>
    // orig: LoadNetManToMan_ (network.c); after InitPCToMonster_, in RestoreCurrentGame_ (segwrite.c)
    public Action<Creature>? RestoreMan { get; init; }

    /// <summary>
    /// The member as it enters a level from the town: its creature made afresh from its record, as <c>PCMonsterEntry_</c> makes it, with no
    /// man record over it; the placing at the entry (<see cref="PartyMovement.PartyEntry"/>) then sets it down.
    /// </summary>
    // orig: PCMonsterEntry_ (monster.c), InitPCToMonster_ (monster.c)
    // the first clears the creature's record and makes a new graphic object, its state 0; the second sets the place, angles, last step and AI flags 0, no target, riding and mount -1, the movement flags 0, the walk goal the place raised by the model's lift
    public StartingMember FromTown()
    {
        return this with
        {
            Position = default, Angles = default, AiFlags = 0, WalkGoal = new Vec3(0f, ModelLift, 0f), LastStep = default, Target = -1, Riding = -1, Mount = -1,
            Flags = 0, Flags2 = 0, State = PhysicsState.None, FallTime = 0f, ImpulseDirection = default, ImpulseSpeed = 0f, RestoreMan = null, Frame = 0,
            // InitSpoke_ clears the remembered spells, the boon and the special operation
            SpellMemory = [-1, -1, -1, -1, -1], VampireBoon = 0, SpecialOperation = 0,
        };
    }
}

/// <summary>Where a started game stands: the level, the party and the clock.</summary>
/// <param name="Spoke">The level (<c>gSpokeNumber</c>).</param>
/// <param name="PartySlots">The party's creature slots in order (<c>gPartyI</c>).</param>
/// <param name="BannerLeaders">The leader of each marching row (<c>gBannerLeader</c>).</param>
/// <param name="Steered">The member the player steers (<c>gPCaop</c>).</param>
/// <param name="CameraMan">The creature the view follows (<c>gCamMan</c>).</param>
/// <param name="CameraRotation">Each member's view pitch, heading and roll (<c>PCCamRotation</c>).</param>
/// <param name="OwnCamera">The view follows a member's own camera (<c>gPCCamFlag</c>).</param>
/// <param name="WorldClockSeconds">Game seconds since day 0 (<c>gWorldClockTime</c>).</param>
/// <param name="Members">The members present.</param>
// new: the party half of what RestoreCurrentGame_ (segwrite.c) restores, as plain data
public sealed record StartingGame(
    int Spoke, IReadOnlyList<int> PartySlots, IReadOnlyList<int> BannerLeaders, int Steered, int CameraMan, IReadOnlyList<Vec3> CameraRotation, bool OwnCamera, uint WorldClockSeconds,
    IReadOnlyList<StartingMember> Members)
{
    /// <summary>The creatures of the level.</summary>
    public IReadOnlyList<StartingCreature> Creatures { get; init; } = [];

    /// <summary>
    /// The game was restored from a save: its load ends by putting every creature's object by its creature. False for a level read for a party that enters
    /// it (from the town, a new game): its objects stay where they were made until the first world frame puts them.
    /// </summary>
    // orig: RestoreCurrentGame_ (segwrite.c); its last loop (SetMonsterGraphObject_ for every creature in use), which Deep6Spoke_'s entry lacks
    public bool RestoredFromSave { get; init; } = true;

    /// <summary>
    /// The party comes from another segment (<c>NewSpokeSegment_</c>): the members keep their records and tables, so the level's load draws no party
    /// timers, sets no turn order and files no member (the move files them after it makes their places world places).
    /// </summary>
    // orig: NewSpokeSegment_ (d6spoke.c); LoadSpokeSegment_ alone, without InitPartyMonsters_, InitPCAOPNextOrder_ or Deep6Spoke_'s entry
    public bool FromOtherSegment { get; init; }

    /// <summary>
    /// The world replaces another of the same run (a load, a segment change, the way back from the town): the program's start is not run again, so the
    /// weather and the C run time's generator are not started (no InitAtmos_ draws); <see cref="WalkWorld.KeepAcrossTheLoad"/> carries both from the world before.
    /// </summary>
    // orig: InitAtmos_ (atmos.c); called by InitStuff_ at the program's start only; rand_ has one state for the process
    public bool FollowsAnotherWorld { get; init; }

    /// <summary>How many creature slots are in play (<c>gCreaturesN</c>).</summary>
    public int CreatureCount { get; init; }

    /// <summary>
    /// The level was never visited (no segment): its object lists' props, items and creatures in their load's order, each prop's and item's texture draws and
    /// each creature's entry; null for a level read from its segment.
    /// </summary>
    // orig: LoadSpokeSegment_ (d6spoke.c); LoadTerrainObjects_, LoadBspObjects_ (scenload.c) when SegRead_Segment_ answers -1
    public IReadOnlyList<StartingEntry>? FreshEntries { get; init; }

    /// <summary>The level's events, or null where the save has none.</summary>
    public StartingEvents? Events { get; init; }

    /// <summary>The game's texts and the names the messages use, or null where the game's text files are missing.</summary>
    public StartingTexts? Texts { get; init; }

    /// <summary>The level's navigation, or null where none was loaded.</summary>
    public StartingNav? Nav { get; init; }

    /// <summary>The item kinds (<c>Item[]</c>, 1,000 slots), which the fight reads; empty where none were loaded.</summary>
    public IReadOnlyList<Fight.ItemKind> ItemKinds { get; init; } = [];

    /// <summary>The spell rows (<c>gSpellData</c>, 105 rows in table order) that the spells and deeds read; empty where none were loaded.</summary>
    public IReadOnlyList<Fight.SpellFacts> Spells { get; init; } = [];

    /// <summary>The pack's icon sizes (<c>_icondata</c>) the item rules read; empty where none were loaded.</summary>
    public IReadOnlyList<Items.IconSize> ItemIcons { get; init; } = [];

    /// <summary>The bursts' 31 types (<c>emitters.dat</c>); empty where none were loaded.</summary>
    public IReadOnlyList<Particles.BurstType> BurstTypes { get; init; } = [];

    /// <summary>The effect cache's sets' frame counts by item (0 where an item has none), read from their <c>.ant</c> files.</summary>
    public IReadOnlyList<int> EffectSetFrames { get; init; } = [];

    /// <summary>The effect cache's sets' picture sizes and kinds by item, read from their <c>.ant</c> files (none where an item has no file).</summary>
    public IReadOnlyList<SpellAnimation.EffectSetPicture> EffectSetPictures { get; init; } = [];

    /// <summary>The twisted master's picture's width and height (efxgfx/tmaster.bmp; 0 where it is missing).</summary>
    public (int Width, int Height) TwistedMasterSize { get; init; }

    /// <summary>The named effect models' first animation ranges; a model missing here reads as frames 0.</summary>
    public IReadOnlyDictionary<SpellAnimation.EffectModelKind, EffectModelFrames> EffectModelFrames { get; init; } = new Dictionary<SpellAnimation.EffectModelKind, EffectModelFrames>();

    /// <summary>
    /// A fresh creature of a kind (a template's record id), for a summoning: its restore sets the template's values; its place is the summoning's. Null where
    /// the kind has no template.
    /// </summary>
    public Func<int, StartingCreature?> Summoned { get; init; } = _ => null;

    /// <summary>A member's body of a model kind, read for the member's own model slot (a change of form, a change of robes); null where the kind names no model file.</summary>
    // orig: LoadMonsterModel_ (monster.c), PCMChangeModel_ (pcmodel.c); their model and data sets for a member's slot (128 + member)
    public Func<MemberModelRead, StartingBodyModel?> MemberModelOf { get; init; } = _ => null;

    /// <summary>An item model's attach points by its model number (an item kind's <c>Model</c>), null where it has none.</summary>
    public Func<int, Physics.ModelAttachments?> ItemAttachments { get; init; } = _ => null;

    /// <summary>The first terrain slot the level's own objects use (<c>gFirstTerrObject</c>): the slots below are the foliage file's.</summary>
    // orig: _gFirstTerrObject (scenload.c); the saved level's first word
    public int FirstTerrainSlot { get; init; }

    /// <summary>The length of an item model's polygon group table by its model number (its first part's group count), 0 where it has none.</summary>
    // orig: GraphObj_Create_ (graphobj.c); the table it makes for an item's object, group 0 shown
    public Func<int, int> ItemPolygonGroups { get; init; } = _ => 0;

    /// <summary>The frame counts of an item model's animated textures by its model number, in its extensions' order; empty where it has none.</summary>
    // orig: LoadAttachItemObject_ (scenload.c); the model's extensions of kind 1 (_ItemMDLData +0x50, _MDLExtend +0x50 and +0x51)
    public Func<int, IReadOnlyList<int>> ItemTextureFrames { get; init; } = _ => [];

    /// <summary>The hair style a helmet's data names for a creature's model (model number, the helmet's +0x9C), null without data.</summary>
    // orig: GetHelmData_ (scenload.c); the record's word +0x24
    public Func<int, int, short?> HelmHair { get; init; } = (_, _) => null;

    /// <summary>The advancement rules' tables (experience per level, hit dice, race resistances) the level rules read.</summary>
    // orig: _expBase, _CharHD (pccreate.c)
    public required Characters.CharacterTables Characters { get; init; }

    /// <summary>The spells' places (<c>_gSpellData</c>'s id, school, level, slot, mana) the item rules read; empty where none were loaded.</summary>
    public IReadOnlyList<Items.SpellPlace> SpellPlaces { get; init; } = [];

    /// <summary>How long a sound of the sound list plays, in milliseconds (null: every sound ends at once).</summary>
    public Func<int, int>? SoundLengthMs { get; init; }

    /// <summary>The fight's sound tables: the fight draws from them (the level's load reads them from the EXE; every id 0 where none is given).</summary>
    public Fight.FightSounds FightSounds { get; init; } = new([.. new int[10]], [.. new int[3]], [.. new int[3]], [.. new int[3]], [.. new int[9]]) { MagicHit = [.. new int[5]] };

    /// <summary>The game's named BSP entities (the doors and levers the pointer names), read from the EXE.</summary>
    // orig: bspEntityName (bentname.c)
    public IReadOnlyList<BspEntityName> EntityNames { get; init; } = [];

    /// <summary>The prop type of each saved prop, by its object slot (the low word of its tag): what a click on it and a switch read.</summary>
    public Dictionary<int, StartingProp> Props { get; init; } = [];

    /// <summary>Makes a prop of a record at a place (what a smashed prop is replaced by); null where the record has no model. Null: the level cannot make props.</summary>
    // orig: LoadPropObject_ (scenload.c)
    public Func<int, Vec3, Vec3, NewProp?>? PropMaker { get; init; }

    /// <summary>The crate effects' table by effect number: the effect and the sound that play with a smashed prop (empty: none).</summary>
    // orig: _gCrateEfx (events.c)
    public IReadOnlyList<(short Effect, short Sound)> CrateEffects { get; init; } = [];

    /// <summary>The portals and calls home the world data holds (<c>gPortalFlag</c>, <c>gPortalBase</c>, <c>gPortalHRet</c>, <c>gPortalHome</c>); null starts them empty.</summary>
    // orig: LoadWorldGameData_, RestoreCurrentGame_ (segwrite.c)
    public Fight.PortalState? Portals { get; init; }

    /// <summary>The 32 bits of each NPC number (<c>gNpcMBits</c>) as the save holds them; empty leaves them clear.</summary>
    public IReadOnlyList<uint> NpcMindBits { get; init; } = [];

    /// <summary>The milliseconds an NPC's act still holds the game (<c>gNpcStopTime</c>) as the save holds it; 0 holds nothing.</summary>
    public int NpcStopTime { get; init; }

    /// <summary>The NPCs' message ids the level's segment holds (the last id given, the awaited ids and their NPCs); null for a level the load read no segment of.</summary>
    // orig: SegRead_NPCMSGQueue_ (segwrite.c); gMsgMDRID, _gMsgID and _gMsgIDNPC read whole
    public StartingMessageIds? MessageIds { get; init; }

    /// <summary>
    /// <c>gSafeMode</c>: above 0, fight clicks spare peaceful NPCs. Above 2, area spells spare the party. The product's value is the game options'
    /// (<c>GameOptions_Update_</c>: 3 less the option, set by <c>WalkWorld.UseOptions</c>); 1 is the start's (<c>WinMain</c>). Measured: the oracle's runs of the
    /// session and of a new game have 1 at their first world frame (and <c>gMonsterSpawnFreq</c> 1, <c>gMonsterDifficulty</c> 1, <c>gViewDist</c> 12).
    /// </summary>
    // orig: _WinMain@16 (winmain.c); as the original behaves: gSafeMode 1
    public int SafeMode { get; init; } = 1;

    /// <summary>
    /// <c>gMonsterDifficulty</c> (0 easy, 1 normal, 2 hard) the level's creatures are made with: their hit points, ratings, speed and experience. The product's value comes
    /// from the game settings (<c>WalkGame.Options</c>); 1 is the replay's.
    /// </summary>
    // orig: _gMonsterDifficulty (d6glob.c); InitMONSToMonster_ (monster.c) reads it as each creature is made
    public int Difficulty { get; init; } = 1;

    /// <summary>
    /// The rules the game plays with (the save's rules record, a new game's setting). Classic unless a save or a new game says otherwise: every recording,
    /// replay, oracle comparison and function test of the original plays the original's rules.
    /// </summary>
    // new: not in the original; the switch set of release 1.0
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>
    /// <c>gViewDist</c> in tiles (8 to 16): the encounters' creatures stay held while an NPC talks unless a member is within it (<c>MonsterNpcStop_</c>), and the sky
    /// reads it. The product's value comes from the game settings (WalkWorld.UseOptions); 12 is the replay's default, what the start-up gives on the session's machine: <c>ConfigOptions_Load_</c>
    /// sets the medium graphics options there (its gameopt.dat holds zeros, the driver checks put the medium set back), whose slider 50 makes 12 (8 + 50 / 100 × 8).
    /// </summary>
    // orig: GraphicsOptions_Update_ (config.c), ConfigOptions_Load_ (config.c); _s_defGraphicsMedium (+0x24: 50)
    // the oracle's run writes 12 at frame 0 (D6PLAT_TRACE_AT at GraphicsOptions_Update_'s store of gViewDist)
    public int ViewDistance { get; init; } = 12;

    /// <summary>The level's foliage list's records (each draws its tree's kind as the level loads) and the number of kinds it draws among.</summary>
    public World.FoliageDraw Foliage { get; init; } = new(0, 1);

    /// <summary>The frame counts of the saved props' animated textures, in the load's order: each draws its first frame as the level loads.</summary>
    public IReadOnlyList<int> PropTextureFrames { get; init; } = [];

    /// <summary>The mount records the save and the segment hold (<c>gPCMount</c>), by record index, in the order they are read: the members', then the creatures'.</summary>
    // orig: RestoreCurrentGame_, SegRead_MonsterData_ (segwrite.c); each reads 18 bytes into gPCMount[+0x276]
    public IReadOnlyList<(int Index, PartyMovement.MountRecord Record)> MountRecords { get; init; } = [];

    /// <summary>The level's locks and traps (<c>gTrap</c>): <c>D6TRAPnn.DAT</c>'s records with the save's run-time fields over them; empty where none were loaded.</summary>
    public IReadOnlyList<Items.Trap> Traps { get; init; } = [];
    /// <summary>The treasure records of <c>D6TREAS.DAT</c> by number (index 0 none): a box's treasure; empty where none were loaded.</summary>
    public IReadOnlyList<IReadOnlyList<Items.TreasureEntry>?> TreasureRecords { get; init; } = [];
    /// <summary>The treasure lists of <c>D6TRLIST.DAT</c> by number: the kinds a treasure entry draws from; empty where none were loaded.</summary>
    public IReadOnlyList<Items.TreasureList> TreasureLists { get; init; } = [];
    /// <summary>
    /// The generator's start. The loader fixes 1 (the replays' oracle build fixes its draws, visible-walk.md section 3); a game started by the product
    /// sets it from the clock (<c>LevelLoader.ClockSeed</c>), as the original does.
    /// </summary>
    public uint RandomSeed { get; init; } = 1;

    /// <summary>Each member's saved ready mode and its data (<c>gPCReadyMode</c>, <c>gPCReadyData</c>); null leaves the controls' own start (the save's fixture has all six in the fight mode).</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the two arrays of six it reads after gPCNextOrder
    public (IReadOnlyList<int> Modes, IReadOnlyList<int> Data)? Ready { get; init; }

    /// <summary>Each member's saved ready target (<c>gPCReadyTarg</c>); null leaves the controls' own start.</summary>
    public IReadOnlyList<int>? ReadyTargets { get; init; }

    /// <summary>Each member’s torch radius and brightness.</summary>
    public TorchLights Torches { get; init; } = new();

    /// <summary>Each member's light spell's radius and brightness (<c>gPCSpellLight</c>, <c>gPCSpellBrite</c>) as the save holds them.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); after gPCTorchBrite, then gPCSpiritEye
    public TorchLights SpellLights { get; init; } = new();

    /// <summary>
    /// Each member's fight target (<c>gPCCombatID</c>), dragged prop or body (<c>gPCLatchProp</c>), inspected trap's level and kind (<c>gPCInspectBits</c>,
    /// <c>gPCInspectTrap</c>) as the save holds them; empty leaves them 0.
    /// </summary>
    // orig: RestoreCurrentGame_ (segwrite.c)
    public (IReadOnlyList<int> CombatIds, IReadOnlyList<int> Latched, IReadOnlyList<int> InspectLevels, IReadOnlyList<int> InspectTraps) Held { get; init; } =
        ([], [], [], []);

    /// <summary>Each member's spirit eye's time left (<c>gPCSpiritEye</c>) as the save holds it.</summary>
    public IReadOnlyList<int> SpiritEye { get; init; } = new int[Party.Size];

    /// <summary>Each NPC's status (<c>gNpcStatus</c>, 160 words) as the save or the world data holds it; empty leaves them 0.</summary>
    // orig: LoadWorldGameData_, RestoreCurrentGame_ (segwrite.c)
    public IReadOnlyList<short> NpcStatus { get; init; } = [];

    /// <summary>The NPCs' scripts by NPC number (<c>NPCDATA.PAK</c> through the NPC machine's reader), empty where the file is missing.</summary>
    // orig: NPCLoadCode_ (npc.c); the scripts LoadNPC_ loads for each NPC of the level
    public IReadOnlyList<Scripts.DialogueScript> NpcScripts { get; init; } = [];

    /// <summary>The guildmasters' scripts by number (<c>GMDATA.PAK</c>); read at the start, run by the town screens (not the walk's).</summary>
    // orig: GMLoadCode_ (guild.c)
    public IReadOnlyList<Scripts.DialogueScript> GuildScripts { get; init; } = [];

    /// <summary>The lexicon (<c>NPCDATA.PAK</c> slot 0 through the NPC talk's reader): the keywords a member can say to an NPC; empty where the file is missing.</summary>
    // orig: LoadLexiKeys_ (npc.c)
    public Scripts.Lexicon Lexicon { get; init; } = Scripts.Lexicon.Empty;

    /// <summary>The NPCs' D6NPC.DAT records by NPC number: purse, stock records and percents; empty where the file is missing.</summary>
    // orig: LoadNPC_ (npc.c); the records it reads
    public IReadOnlyList<StartingNpcRecord> NpcRecords { get; init; } = [];

    /// <summary>The level's active NPCs as the save left them (the record's script half, which the segment reader skipped before), in the save's order.</summary>
    // orig: SegRead_NPCData_ (segwrite.c)
    public IReadOnlyList<StartingNpcState> NpcStates { get; init; } = [];

    /// <summary>The pools' kinds (<c>PoolData</c> from the EXE), by the number MAGICPOOL names.</summary>
    // orig: _PoolData (events.c)
    public IReadOnlyList<Events.HazardKind> Pools { get; init; } = [];

    /// <summary>The event code's sound records (<c>gSfxControl</c> from the EXE); none where the host gave none.</summary>
    // orig: _gSfxControl (events.c)
    public WW.Core.Events.EventSoundRecords EventSounds { get; init; } = WW.Core.Events.EventSoundRecords.None;

    /// <summary>The obelisk level's fixed places from the EXE, null where they were not read.</summary>
    // orig: _gBeamFixed, _ObeliskFixed, _AltarFixed, _AltarProxFixed (events.c)
    public Events.ObeliskPlaces? Obelisks { get; init; }

    /// <summary>The fires' kinds (<c>FireData</c> from the EXE), by the number MAGICFIRE names.</summary>
    // orig: _FireData (events.c)
    public IReadOnlyList<Events.HazardKind> Fires { get; init; } = [];

    /// <summary>The magic fountains (<c>gFountain</c>, the EXE's table) with the save's timers; none where the host gave none. The walk copies them.</summary>
    // orig: _gFountain (fountain.c), ReadFountainTimers_ (segwrite.c)
    public IReadOnlyList<Events.Fountain> Fountains { get; init; } = [];

    /// <summary>The random encounters' tables of the game's image; none where the host gave none.</summary>
    // orig: _EncTable, _EncWater, _EncTabArea (genenc.c)
    public Encounters.EncounterTables EncounterTables { get; init; } = Encounters.EncounterTables.None;

    /// <summary>The level's creature slots of what it made and its dropped items' list, as the segment keeps them; null: InitGenEnc_'s and InitWorldItemList_'s empty ones.</summary>
    // orig: SegRead_EventData_ (segwrite.c), InitGenEnc_ (genenc.c), InitWorldItemList_ (treasure.c): read after they emptied them
    public LevelMadeSlots? MadeSlots { get; init; }

    /// <summary>The speech files: their folders, whether one is there, its play time in ms; none where the host gave no game folder.</summary>
    // orig: LoadPaths_ (deep6.c); CheckSFXQueue_ (soundefx.c), its _access_ test
    public SpeechFileFacts Speech { get; init; } = SpeechFileFacts.None;
}

/// <summary>The level a started game moves through: the static data the ported collision reads.</summary>
/// <param name="Tiles">The outdoor map.</param>
/// <param name="Water">The outdoor water.</param>
/// <param name="Interiors">Where the interiors stand.</param>
/// <param name="Areas">Each interior's collision and placement, by its number.</param>
// new: what InitSpoke_ and LoadSpokeSegment_ (d6spoke.c) leave in gTerrain and bspListBSP for an outdoor spoke, as plain data
public sealed record WalkLevelData(TerrainTiles Tiles, TerrainWater Water, InteriorMap Interiors, IReadOnlyList<BspArea> Areas);

/// <summary>A body model as a member's change of form reads it: what its new object takes.</summary>
/// <param name="Animations">Its animation sets.</param>
/// <param name="Attachments">Its attach points.</param>
/// <param name="FrameMotion">Its frames' moves and turns.</param>
/// <param name="EyeParts">Its first part's polygon groups.</param>
/// <param name="Height">Its height at frame 0 (<c>CalcModelHeight_</c>).</param>
/// <param name="ModelLift">The height its middle stands above its feet (half the height).</param>
/// <param name="ModelRadius">Its horizontal radius.</param>
// orig: LoadMonsterModel_ (monster.c), GraphObj_Create_ (graphobj.c); what the model gives the object, as plain data
public sealed record StartingBodyModel(Creatures.ModelAnimations? Animations, Physics.ModelAttachments? Attachments, Physics.ModelFrameMotion? FrameMotion, byte EyeParts, float Height,
    float ModelLift, float ModelRadius);

/// <summary>A read of a member's body model.</summary>
/// <param name="Member">The member (its model slot is 128 + member).</param>
/// <param name="Kind">The model kind (<see cref="Characters.MemberForms.Model(Characters.PartyMember)"/>, or the sheet's <see cref="Characters.MemberForms.SheetModel(Characters.PartyMember)"/>).</param>
/// <param name="Robed">Whether it wears robes (<see cref="Characters.MemberForms.InRobes(Characters.PartyMember, IReadOnlyList{Fight.ItemKind})"/>): a character body is read as its robe variant.</param>
/// <param name="FixUps">Whether the read is the creatures' loader's, with its fix-ups of the sequences (<c>LoadMonsterModel_</c>), or the sheet's plain read (<c>PCMChangeModel_</c>).</param>
// orig: LoadMonsterModel_ (monster.c), PCMChangeModel_ (pcmodel.c); what each asks of the model reader
public readonly record struct MemberModelRead(int Member, int Kind, bool Robed, bool FixUps);

/// <summary>
/// The NPCs' message ids and queue a level's segment holds: the last id given, the awaited ids (0 a free place) with each one's NPC, and the messages
/// queued with the tables' 129 places.
/// </summary>
/// <param name="Last">The last id given (<c>gMsgMDRID</c>).</param>
/// <param name="Ids">The awaited ids (<c>gMsgID</c>).</param>
/// <param name="Npcs">Each place's NPC (<c>gMsgIDNPC</c>).</param>
// orig: SegRead_NPCMSGQueue_ (segwrite.c)
public sealed record StartingMessageIds(int Last, IReadOnlyList<int> Ids, IReadOnlyList<int> Npcs)
{
    /// <summary>How many messages are queued (<c>npcMsgIDX</c>).</summary>
    public int Queued { get; init; }

    /// <summary>The tables' places as read (the first <see cref="Queued"/> with their texts), or null: none read.</summary>
    public IReadOnlyList<NpcMessage>? Places { get; init; }

    /// <summary>The level's load on the program's message globals: their start and this segment's read.</summary>
    // orig: NpcInitSpoke_ (npc.c), SegRead_NPCMSGQueue_ (segwrite.c)
    public static void EnterLevel(MessageTables tables, StartingMessageIds? read) =>
        tables.EnterLevel(read?.Last, read?.Ids ?? [], read?.Npcs ?? [], read?.Queued ?? 0, read?.Places);
}
