using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.RuleSets;
using WW.Runner.Assets;

namespace WW.Runner.Walk;

/// <summary>
/// The working files of a game: what the original keeps in its folder between screens, held here in memory: the world data
/// (<c>D6WORLD.DAT</c>), the levels' segments, the journals, the automap's files and the shops' files (one <see cref="GameArchive"/>, the roster being the
/// town's own file), and the archive of the last adventure's start (<c>D6ARCHIV.DAT</c>). A new game finds them in the game's folder as the original finds
/// them there; a loaded save's archive replaces them (<c>RestoreArchive_</c>); the gate writes the adventure's archive, the inn's revert restores it, a save
/// packs them (<c>SaveArchive_</c>).
/// </summary>
// orig: SaveArchive_, RestoreArchive_, RestoreCurrentGame_, SaveWorldGameData_
// orig: LoadWorldGameData_ (segwrite.c)
// orig: ResetAdventures_ (deep6.c); the files RestoreArchive_ deletes first
// orig: Deep6Spoke_ (d6spoke.c); SaveArchive_ of D6ARCHIV.DAT when the party enters a level from the town
// tests: NewGameSaveTests, NewGameTests
public sealed class WorkingFiles
{
    /// <summary>The adventure's archive's name.</summary>
    public const string AdventureFile = "D6ARCHIV.DAT";

    // the automap's files in the game's maps folder (lm<level>b<part>.fog and .mrk), as many as a probe of the names finds
    private const int AutomapLevels = 16, AutomapParts = 16;

    private WorkingFiles(GameArchive files, byte[]? adventure)
    {
        Files = files;
        Adventure = adventure;
    }

    /// <summary>No working files (a walk with no game folder and no save: a test's).</summary>
    public static WorkingFiles Empty => new(new GameArchive(), null);

    /// <summary>The host's working files when a new multiplayer adventure was recorded.</summary>
    public static WorkingFiles FromRecording(byte[] archive, byte[]? adventure) =>
        new(GameArchive.Parse(archive), adventure) { UseInstalledSegments = false };

    // A town checkpoint has no active level. Its next gate reads the saved segments and extra rules data.
    internal static WorkingFiles FromCheckpoint(GameArchive files, GameExtras extras, bool installedSegments) =>
        new(files, null) { Extras = extras, UseInstalledSegments = installedSegments };

    // A missing segment in a recording means the host built that level from its lists.
    internal bool UseInstalledSegments { get; private init; } = true;

    /// <summary>The folder's files: world data, segments, journals, automap, shops, the roster as last restored (the town keeps its own); the party's flags in its header.</summary>
    public GameArchive Files { get; private set; }

    /// <summary>What the game keeps beyond the original's save (a loaded save's gap's, else nothing yet): the town and the walk share it, a save writes it.</summary>
    public GameExtras Extras { get; private init; } = new();

    /// <summary>The archive of the last adventure's start (<c>D6ARCHIV.DAT</c>), null where the folder has none; the inn offers the revert while there is one.</summary>
    public byte[]? Adventure { get; private set; }

    /// <summary>
    /// A new game's files: the game's folder's, as the original finds its working files there (the world data, the levels' segments, the journals, the
    /// shops' files, the automap's files, the adventure's archive).
    /// </summary>
    // orig: SaveArchive_ (segwrite.c); access of each name in the folder
    // orig: jhpMap_WriteAllFogMasks_, jhpMap_WriteAllMarkers_ (jhpmap.c)
    // FindFirstFileA of maps/*.fog and maps/*.mrk, in the folder's (name) order
    public static WorkingFiles FromGameFolder(IGameFiles game)
    {
        var files = new GameArchive();
        var names = new List<string> { GameArchive.WorldFile };
        names.AddRange(Enumerable.Range(0, GameArchive.Segments).Select(GameArchive.SegmentFile));
        names.AddRange(Enumerable.Range(0, GameArchive.Journals).Select(GameArchive.JournalFile));
        names.AddRange(GameArchive.ShopFiles);
        foreach (var name in names.Where(game.Exists))
        {
            files.Set(name, game.Read(name));
        }
        files.Automap = GameArchive.AutomapOf(MapFiles(game, "fog"), MapFiles(game, "mrk"));
        return new WorkingFiles(files, game.Exists(AdventureFile) ? game.Read(AdventureFile) : null);
    }

    // the automap's files of a kind in the game's maps folder, by name
    private static List<GameArchive.AutomapFile> MapFiles(IGameFiles game, string kind)
    {
        var found = new List<GameArchive.AutomapFile>();
        for (var level = 0; level < AutomapLevels; level++)
        {
            for (var part = 0; part < AutomapParts; part++)
            {
                var name = $"lm{level}b{part}.{kind}";
                if (game.Exists($"maps/{name}"))
                {
                    found.Add(new GameArchive.AutomapFile(name, game.Read($"maps/{name}")));
                }
            }
        }
        found.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
        return found;
    }

    /// <summary>A file of the levels' maps in the folder's maps folder (<c>lm0b&lt;level&gt;.fog</c> or <c>.mrk</c>), null where there is none.</summary>
    // orig: jhpMap_ReadFogTempFile_, jhpMap_ReadMarkerTempFile_ (jhpmap.c); fopen of maps/lm%db%d.fog and .mrk
    public byte[]? MapFile(string name)
    {
        var (fog, markers) = GameArchive.AutomapFiles(Files.Automap);
        return fog.Concat(markers).FirstOrDefault(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase))?.Bytes;
    }

    /// <summary>A file of the levels' maps written to the maps folder: it replaces the file of its name or joins the others, in the folder's (name) order.</summary>
    // orig: jhpMap_SaveFogTempFile_, jhpMap_SaveMarkerTempFile_ (jhpmap.c); the folder's order is what FindFirstFileA lists later
    public void WriteMapFile(string name, byte[] bytes)
    {
        var (fog, markers) = GameArchive.AutomapFiles(Files.Automap);
        var kind = name.EndsWith(".fog", StringComparison.OrdinalIgnoreCase) ? fog : markers;
        var at = kind.FindIndex(f => string.Equals(f.Name, name, StringComparison.OrdinalIgnoreCase));
        if (at >= 0)
        {
            kind[at] = kind[at] with { Bytes = bytes };
        }
        else
        {
            kind.Add(new GameArchive.AutomapFile(name, bytes));
            kind.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
        }
        Files.Automap = GameArchive.AutomapOf(fog, markers);
    }

    /// <summary>
    /// A loaded save's files (<c>RestoreCurrentGame_</c>): its archive unpacked over a folder emptied of the adventure's files (<c>RestoreArchive_</c> calls
    /// <c>ResetAdventures_</c> first), and its copy of the adventure's archive (an empty file where the save has none, as the original writes it).
    /// </summary>
    public static WorkingFiles FromSave(byte[] save)
    {
        var file = SaveFile.Parse(save);
        var files = file.Archive is { } archive ? GameArchive.Parse(archive) : new GameArchive();
        files.Warship = file.Warship;
        files.UniqueBits = file.UniqueBits;
        return new WorkingFiles(files, file.AdventureArchive ?? []) { Extras = ExtrasRecord.Read(SaveGap.Extras(file.Gap)) };
    }

    /// <summary>The folder's files packed (<c>SaveArchive_</c>), with the town's roster where it is given (else the roster the files hold).</summary>
    public byte[] Pack(byte[]? roster)
    {
        var files = Files.Copy();
        if (roster is not null)
        {
            files.Set(GameArchive.RosterFile, roster);
        }
        return files.Bytes();
    }

    /// <summary>The adventure begins at a gate: the folder's files with the town's roster (its party out on the adventure) become the adventure's archive.</summary>
    // orig: Deep6Spoke_ (d6spoke.c); RecordPC_ with 1 for the party's members, then SaveArchive_ of D6ARCHIV.DAT
    public void AdventureBegins(byte[] roster) => Adventure = Pack(roster);

    /// <summary>
    /// The inn's revert: the adventure's archive restored (<c>RestoreArchive_</c>): the folder's files are its own; the roster it holds, or null where the
    /// archive is not one (the original warns and restores nothing).
    /// </summary>
    // orig: RestoreArchive_ (segwrite.c); the magic checked, ResetAdventures_ with 0, each file of the archive written (ROSTER.DAT among them)
    public byte[]? Revert()
    {
        if (Adventure is not { } adventure || !GameArchive.IsArchive(adventure))
        {
            return null;
        }
        Files = GameArchive.Parse(adventure);
        return Files.Roster;
    }

    /// <summary>
    /// The adventures' files deleted (reset adventures): the world data, the levels' segments, the journals, the shops' files and the automap's fog masks
    /// and markers; the adventure's archive stays. A new world, the levels' first segments and new stocks are made where they are read next.
    /// </summary>
    // orig: ResetAdventures_ (deep6.c); unlink_ of D6WORLD.DAT, D6SEG%02d.GAM (0-15), JOURNAL.%03d (0-14), the 24 townshopDataFileName
    // orig: jhpMap_ResetFogMasks_, jhpMap_DeleteMarkerDataFiles_ (jhpmap.c); remove_ of maps/*.fog, maps/*.mrk; Levelmap_Create_ empty
    public void ResetAdventures()
    {
        Files.Set(GameArchive.WorldFile, null);
        foreach (var name in Enumerable.Range(0, GameArchive.Segments).Select(GameArchive.SegmentFile)
            .Concat(Enumerable.Range(0, GameArchive.Journals).Select(GameArchive.JournalFile)).Concat(GameArchive.ShopFiles))
        {
            Files.Set(name, null);
        }
        Files.Automap = GameArchive.NoAutomap;
    }

    /// <summary>A level's segment written as the party leaves it (<c>SegWrite_Segment_</c> of <c>D6SEGnn.GAM</c>).</summary>
    public void WriteSegment(int spoke, byte[] segment) => Files.Set(GameArchive.SegmentFile(spoke), segment);

    /// <summary>A level's segment as the folder has it, or null (the level is entered from its starting segment).</summary>
    public byte[]? Segment(int spoke) => Files.File(GameArchive.SegmentFile(spoke));

    internal LevelSegment? ReadSegment(int spoke) => Segment(spoke) is { } bytes ? SegmentReader.Parse(bytes) : null;

    /// <summary>The world data (<c>D6WORLD.DAT</c>); a new world's (<c>LoadWorldGameData_</c> without the file, which then writes it) where the folder has none.</summary>
    // orig: LoadWorldGameData_ (segwrite.c)
    public byte[] World()
    {
        if (Files.File(GameArchive.WorldFile) is { Length: WorldData.Bytes } world)
        {
            return world;
        }
        var made = WorldData.New();
        Files.Set(GameArchive.WorldFile, made);
        return made;
    }

    /// <summary>The world data's clock in seconds.</summary>
    public uint WorldClock => WorldData.Clock(World());

    /// <summary>The world data's world states (<c>WState</c>, 4,096 bytes).</summary>
    public byte[] WorldStates => WorldData.States(World());

    /// <summary>The world data's NPC mind bits (<c>gNpcMBits</c>).</summary>
    public uint[] MindBits => WorldData.MindBits(World());

    /// <summary>The world data's portals and calls home.</summary>
    public PortalState Portals => WorldData.Portals(World());

    /// <summary>The world data's NPC status words (<c>gNpcStatus</c>).</summary>
    public short[] NpcStatus => WorldData.NpcStatus(World());

    /// <summary>
    /// The world as it stands written to the world data (<c>SaveWorldGameData_</c>): its clock, NPC mind bits, world states, portals and, where given, the
    /// NPCs' status; the rest kept.
    /// </summary>
    // orig: SaveWorldGameData_ (segwrite.c)
    public void WriteWorld(uint clock, IReadOnlyList<uint>? mindBits, IReadOnlyList<byte>? states, PortalState? portals = null, IReadOnlyList<short>? npcStatus = null)
    {
        var world = World().ToArray();
        WorldData.Write(world, 0, clock, mindBits, states, portals, npcStatus: npcStatus);
        Files.Set(GameArchive.WorldFile, world);
    }

    /// <summary>The walk's world written to the world data as a level is left (<c>SaveWorldGameData_</c>).</summary>
    // orig: SaveWorldGameData_ (segwrite.c); called by ReturnToTown_ and NewSpokeSegment_ (d6spoke.c)
    public void WriteWorld(Core.Composition.WalkWorld world) =>
        WriteWorld(world.Simulation.Clock.Seconds, world.Npcs.Npc.MindBits, world.Events?.World.States.All, world.Portals, world.Fight.Book.NpcStatus);

    /// <summary>
    /// The town's guide greets a new party the first time it leaves the inn (Gareth): the world data loaded, the village's world state 31 set, the clock at
    /// the game's start, the world data written.
    /// </summary>
    // orig: InitGareth_ (townhub.c); LoadWorldGameData_, WState[31] = 1, SetWorldTime_ of gWorldStartTime, SaveWorldGameData_
    // orig: Deep6GarethTown_, Deep6Town_ (townhub.c); the hub runs the guide while gInitGarethFlag is set
    // orig: PlayDeep6_ (deep6.c); gInitGarethFlag set after the inn when gGarethFlag is on and the party has members
    // the scene itself: C# GuideScene, TownGame.OpenGuide
    public void GarethGreets(uint startSeconds)
    {
        const int GarethState = 31;
        var states = WorldStates;
        states[GarethState] = 1;
        WriteWorld(startSeconds, null, states);
    }
}
