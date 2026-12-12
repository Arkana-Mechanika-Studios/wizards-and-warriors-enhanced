using WW.Core;
using WW.Core.Characters;

namespace WW.Content.Saves;

/// <summary>The fields of a member's character record that the walk's rules read; the rest of the record's 10,232 bytes are not read yet.</summary>
/// <param name="Player">The network player that controls the member.</param>
/// <param name="Name">The member's name.</param>
/// <param name="Gender">0 male, 1 female.</param>
/// <param name="Race">The race, 0 to 9.</param>
/// <param name="ClassCode">The current class.</param>
/// <param name="Abilities">The eight ability scores.</param>
/// <param name="HitPoints">Current hit points.</param>
/// <param name="BodySize">The body size.</param>
/// <param name="ModelKind">The body model, as an index into the EXE's monster model table.</param>
/// <param name="SkillPoints">The 33 skill points.</param>
/// <param name="TraitWords">The three trait words.</param>
/// <param name="LifeState">0 alive, 1 stone, 2 inanimate, 3 dead, 4 bones, 5 ash, 6 lost.</param>
/// <param name="WalkSpeed">The walking speed.</param>
/// <param name="PartyGroup">The marching row.</param>
/// <param name="PartyFollow">The byte copied from the row's leader.</param>
/// <param name="PolymorphForm">The form the member is polymorphed into, 0 none.</param>
// orig: RestoreCurrentGame_ (segwrite.c); the fields of the pc record it restores whole, by rewrite/semantics/pc.csv
public sealed record SavedCharacter(
    int Player, string Name, short Gender, short Race, short ClassCode, IReadOnlyList<short> Abilities, short HitPoints, short BodySize, short ModelKind,
    IReadOnlyList<short> SkillPoints, IReadOnlyList<uint> TraitWords, short LifeState, int WalkSpeed, byte PartyGroup, byte PartyFollow, ushort PolymorphForm);

/// <summary>One party member as a save holds it: its character and its creature's moving state.</summary>
/// <param name="Slot">The creature slot, 0 to 5.</param>
/// <param name="Character">The character record's fields.</param>
/// <param name="Position">Where it stands.</param>
/// <param name="Angles">Pitch, heading and roll in steps of 1/1024 of a turn.</param>
/// <param name="AiFlags">The AI flags word (+0xC); 0x200000 marks a follower of its row's leader.</param>
/// <param name="Visible">Whether its object is drawn.</param>
/// <param name="WalkGoal">Where the walking code takes it.</param>
/// <param name="LastStep">The step its last move asked for.</param>
/// <param name="Height">Its body height.</param>
/// <param name="Target">The creature it is after, -1 none.</param>
/// <param name="Riding">The creature it rides, -1 none.</param>
/// <param name="Mount">The mount slot it fills, -1 none.</param>
/// <param name="MoveFlags">The two movement flag bytes (+0x270: low byte, +0x271: high byte).</param>
/// <param name="PhysicsState">The object's physics state byte.</param>
/// <param name="FallTime">Seconds since its object left the floor.</param>
/// <param name="ImpulseDirection">The direction of a blast or leap.</param>
/// <param name="ImpulseSpeed">Its speed.</param>
/// <param name="HasTurningObject">Its object has a turning object saved (not read: no party member of the walk has one).</param>
// orig: RestoreCurrentGame_ (segwrite.c); the member block, read from its C
public sealed record SavedMember(
    int Slot, SavedCharacter Character, Vec3 Position, Vec3 Angles, int AiFlags, bool Visible, Vec3 WalkGoal, Vec3 LastStep, float Height, int Target, short Riding, short Mount,
    ushort MoveFlags, byte PhysicsState, float FallTime, Vec3 ImpulseDirection, float ImpulseSpeed, bool HasTurningObject)
{
    /// <summary>The fight's half of the character record; null only where a test builds a member by hand.</summary>
    public SavedFightSheet? Sheet { get; init; }

    /// <summary>The 28 attach places' items (the objects hung on the body, as a level's creatures save them); null keeps the save's.</summary>
    // orig: SaveCurrentGame_ (segwrite.c); the member loop's 28 shorts after the record (SegWrite_MonsterData_'s attach items)
    public IReadOnlyList<short>? AttachedItems { get; init; }

    /// <summary>The member's man record, which <c>LoadNetManToMan_</c> copies over what <c>InitPCToMonster_</c> made; null only where a test builds a member by hand.</summary>
    public SavedManRecord? Man { get; init; }

    /// <summary>The mount record of a member others ride (<c>gPCMount</c> at its +0x276, 18 bytes), null where it carries no one.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); its fread of 0x12 bytes into _gPCMount when +0x276 is not -1
    public byte[]? MountRecord { get; init; }

    /// <summary>+0xFC of the member's creature.</summary>
    public int ThrownWord { get; init; }

    /// <summary>The creature's walking distance (+0xE4).</summary>
    public int WalkDistance { get; init; }

    /// <summary>The creature it has locked onto (+0xE8), -1 none.</summary>
    public int LockedTarget { get; init; } = -1;

    /// <summary>The target's flag (+0xEC).</summary>
    public int TargetFlag { get; init; }

    /// <summary>The spell it casts (+0xF4).</summary>
    public int CurrentSpell { get; init; }

    /// <summary>The item it uses (+0xF8).</summary>
    public int CurrentItem { get; init; }

    /// <summary>The member's mana of each school (pc +0x1D8, six words); empty only where a test builds a member by hand.</summary>
    public IReadOnlyList<short> Mana { get; init; } = [];

    /// <summary>The member's most mana of each school (pc +0x1E4, six words).</summary>
    public IReadOnlyList<short> MaxMana { get; init; } = [];

    /// <summary>+0x272 of the member's creature: one bit per party member who hurt it.</summary>
    public byte Damagers { get; init; }

    /// <summary>
    /// The member's remembered spells, the latest first (<c>gPCSpellMemory</c>, five), -1 none; a member from the town starts with none (<c>InitSpoke_</c>).
    /// </summary>
    // orig: RestoreCurrentGame_ (segwrite.c); fread(gPCSpellMemory[slot], 20), then gPCVampireBoon[slot] and gPCSpecOpMode[slot], 4 bytes each
    public IReadOnlyList<int> SpellMemory { get; init; } = [-1, -1, -1, -1, -1];

    /// <summary>The boon the member's vampirism gives now (<c>gPCVampireBoon</c>), already in its creature's scores.</summary>
    public int VampireBoon { get; init; }

    /// <summary>The member's special operation (<c>gPCSpecOpMode</c>), 0 to 4.</summary>
    public int SpecialOperation { get; init; }

    /// <summary>The whole character record as saved (<c>pc[i]</c>, 10,232 bytes): the replay's member record starts from it; empty only where a test builds a member by hand.</summary>
    public IReadOnlyList<byte> Record { get; init; } = [];
}

/// <summary>A saved game: where the party is, and what the walk needs of it. Everything else stays unread.</summary>
/// <param name="Description">The player's text of the slot.</param>
/// <param name="DateText">The save's date, as the game wrote it.</param>
/// <param name="Spoke">The level (<c>gSpokeNumber</c>).</param>
/// <param name="PartySlots">The party's creature slots in order (<c>gPartyI</c>).</param>
/// <param name="BannerLeaders">The leader of each marching row (<c>gBannerLeader</c>).</param>
/// <param name="Steered">The member the player steers (<c>gPCaop</c>).</param>
/// <param name="CameraMan">The creature the view follows (<c>gCamMan</c>).</param>
/// <param name="CameraRotation">Each member's view pitch, heading and roll (<c>PCCamRotation</c>).</param>
/// <param name="OwnCamera">The view follows a member's own camera (<c>gPCCamFlag</c>).</param>
/// <param name="WorldClockSeconds">Game seconds since day 0 (<c>gWorldClockTime</c>).</param>
/// <param name="Members">The members present, by slot order.</param>
// orig: RestoreCurrentGame_ (segwrite.c); read from its C
public sealed record SaveGame(
    string Description, string DateText, int Spoke, IReadOnlyList<int> PartySlots, IReadOnlyList<int> BannerLeaders, int Steered, int CameraMan, IReadOnlyList<Vec3> CameraRotation,
    bool OwnCamera, uint WorldClockSeconds, IReadOnlyList<SavedMember> Members)
{
    /// <summary>The saved state of the level the party is on, from the save's archive; null if the archive has none.</summary>
    public LevelSegment? Segment { get; init; }

    /// <summary>
    /// The rules the game plays with: read from the save's rules record (Classic where it has none or it cannot be read), written back into it
    /// (<see cref="RulesRecord"/>).
    /// </summary>
    // new: not in the original; the save's rules record
    public Core.RuleSets.GameRules GameRules { get; init; } = Core.RuleSets.GameRules.Classic;

    /// <summary>What the game keeps beyond the original's save, written into the save's gap after the rules record (<see cref="ExtrasRecord"/>); null: nothing.</summary>
    // new: not in the original
    public Core.RuleSets.GameExtras? Extras { get; init; }

    /// <summary>What the player is told of the save's records when it is loaded (an unreadable record, a mod not installed: <see cref="SavedMods"/>), each a sentence.</summary>
    public IReadOnlyList<TextReason> RulesNotices { get; init; } = [];

    /// <summary>The save's gap holds a record of the program's own (rules or extras): its rules and its mods (or none) are the game's (<see cref="SavedMods"/>).</summary>
    // new: not in the original
    public bool KeepsOwnRecord { get; init; }

    /// <summary>The save was read from a file (<see cref="SaveGameReader.Parse"/>), not made in memory (a new game's entry, a level change): a file with no
    /// record of the program's own plays no mod, while a save made in memory plays the mods of the game it was made in.</summary>
    // new: not in the original
    public bool FromFile { get; init; }

    /// <summary>The mods the save's extras record names (<see cref="ExtrasRecord.Mods"/>), installed or not.</summary>
    // new: not in the original
    public IReadOnlyList<ModMark> ModMarks { get; init; } = [];

    /// <summary>The world states of all 16 spokes, 256 bytes each (<c>WState</c>): what the event code's states and switches have set.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c): fread(WState, 4096) after gNpcMBits
    public IReadOnlyList<byte> WorldStates { get; init; } = [];

    /// <summary>The order the steering passes through the members in a fight (<c>gPCNextOrder</c>, six ints); null keeps the save's.</summary>
    // orig: SaveCurrentGame_ (segwrite.c); the array of six it writes after gPCCombatID
    public IReadOnlyList<int>? NextOrder { get; init; }

    /// <summary>
    /// The milliseconds an NPC's talk still holds the game (<c>gNpcStopTime</c>): a save made while an NPC talks keeps the hold. The reader always sets
    /// it; for the writer, null keeps the save's.
    /// </summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the dword it reads after gWorldClockTime
    // orig: SaveCurrentGame_ (segwrite.c) and SaveWorldGameData_ (segwrite.c): the int after the clock
    public int? NpcStopTime { get; init; }

    /// <summary>Each member's ready mode (<c>gPCReadyMode</c>, six ints).</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the array of six it reads after gPCNextOrder
    public IReadOnlyList<int> ReadyModes { get; init; } = new int[6];

    /// <summary>Each member's ready mode's data (<c>gPCReadyData</c>, six ints).</summary>
    public IReadOnlyList<int> ReadyData { get; init; } = new int[6];

    /// <summary>Each member's ready mode's target (<c>gPCReadyTarg</c>, six ints; the talk keeps it aside and gives it back).</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the array of six it reads after gPCReadyData
    public IReadOnlyList<int> ReadyTargets { get; init; } = new int[6];

    /// <summary>Each member’s torch radius and brightness.</summary>
    public TorchLights Torches { get; init; } = new();

    /// <summary>Each member's light spell's radius and brightness (<c>gPCSpellLight</c>, <c>gPCSpellBrite</c>).</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the two arrays of six it reads after gPCTorchBrite, then gPCSpiritEye
    public TorchLights SpellLights { get; init; } = new();

    /// <summary>Each member's fight target (<c>gPCCombatID</c>: a creature's, an item's or a prop's tag), 0 none.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the arrays of six after gBannerLeader (gPCCombatID), after gPCReadyTarg (gPCLatchProp) and after
    // gPCSpiritEye (gPCInspectBits, gPCInspectTrap)
    public IReadOnlyList<int> CombatIds { get; init; } = new int[6];

    /// <summary>The prop or body each member drags (<c>gPCLatchProp</c>: its tag), 0 none.</summary>
    public IReadOnlyList<int> LatchedProps { get; init; } = new int[6];

    /// <summary>The level of the trap each member inspects (<c>gPCInspectBits</c>).</summary>
    public IReadOnlyList<int> InspectLevels { get; init; } = new int[6];

    /// <summary>The kind of the trap each member inspects (<c>gPCInspectTrap</c>).</summary>
    public IReadOnlyList<int> InspectTraps { get; init; } = new int[6];

    /// <summary>Each member's spirit eye's time left (<c>gPCSpiritEye</c>).</summary>
    public IReadOnlyList<int> SpiritEye { get; init; } = new int[6];

    /// <summary>Each NPC's status (<c>gNpcStatus</c>, 160 words): its death state once it died; null keeps the save's.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the 320 bytes it reads after gNpcStopTime (LoadWorldGameData_ the same from D6WORLD.DAT)
    public IReadOnlyList<short>? NpcStatus { get; init; }

    /// <summary>The 32 bits of each NPC number (<c>gNpcMBits</c>, 160 dwords): the scripts' MBIT, and bit 31 set once the party has fought the NPC.</summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the 640 bytes it reads after gNpcStatus
    public IReadOnlyList<uint> NpcMindBits { get; init; } = new uint[160];


    /// <summary>The portals the spells set and the calls home (<c>gPortalFlag</c>, <c>gPortalBase</c>, <c>gPortalHRet</c>, <c>gPortalHome</c>); null where none were read.</summary>
    // orig: RestoreCurrentGame_, LoadWorldGameData_ (segwrite.c)
    public WW.Core.Fight.PortalState? Portals { get; init; }

    /// <summary>The fountains' timers (<c>gFountain</c>'s six per fountain, in the table's order): the turns until each fountain works again for each member.</summary>
    // orig: ReadFountainTimers_ (segwrite.c); the count and 24 bytes a fountain; empty where none were read
    public IReadOnlyList<int> FountainTimers { get; init; } = [];

    /// <summary>The roster's file to write in the save's archive (the town's, as <c>SaveArchive_</c> packs <c>ROSTER.DAT</c>); null keeps the loaded save's.</summary>
    // orig: SaveArchive_ (segwrite.c); its ROSTER.DAT block
    public byte[]? Roster { get; init; }
}
