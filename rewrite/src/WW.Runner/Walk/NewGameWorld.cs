using WW.Content;
using WW.Content.ExeTables;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Frame;
using WW.Core.Screens;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

/// <summary>
/// The world of a new game: the level a gate of the town leads to, from its starting segment in the game's folder (<c>D6SEGnn.GAM</c>, the one
/// the original reads for a level not yet visited) where the folder has one, else built from the level's own files (its object lists), the town's party as
/// its members (from the roster's records), the clock at the game's start and the generator as creation left it. The party then enters at the gate's entry as
/// a party coming from the town does.
/// </summary>
// orig: PlayLocalParty_, SetSpokeEntry_ (deep6.c), Deep6Spoke_, LoadSpokeSegment_ (d6spoke.c); its sprintf of the
// segment's name and its call of SegRead_Segment_ (segwrite.c)
// orig: InitStuff_ (deep6.c); SetWorldTime_ of gWorldStartTime
// the world states (WState), the NPCs' mind bits and the clock come from the working files' world data (WorkingFiles: the game folder's
// D6WORLD.DAT at a new game, as LoadWorldGameData_ reads it); the level from the folder's segment where it has one, else from its lists (LevelLoader)
public static class NewGameWorld
{
    private const int WorldStateBytes = 4096, MindWords = 160, Members = 6, TalkReadyMode = 21;

    /// <summary>The name of a level's starting segment in the game's folder.</summary>
    // orig: LoadSpokeSegment_ (d6spoke.c); its format string
    public static string SegmentFile(int spoke) => $"D6SEG{spoke:00}.GAM";

    /// <summary>The level can be entered from the town: the game's folder has its outdoor map (its segment, where the folder has none, is built from its lists).</summary>
    public static bool CanEnter(IGameFiles files, int spoke) => files.Exists($"SPOKE{spoke:00}.TMR");

    /// <summary>The game's clock at its start, in seconds (<c>SetWorldTime_</c> of <c>gWorldStartTime</c>): day 0, 6:00.</summary>
    // the image holds 0 at gWorldStartTime; _WinMain@16 sets 0x258 (600: day 0, hour 6, minute 0) before InitStuff_ reads it (the original's new
    // game's archive has 21,600 s); ParseCommandLine_ sets the same
    // orig: _WinMain@16 (winmain.c); mov of 0x258 to gWorldStartTime
    public static uint StartSeconds()
    {
        const uint DayHourMinute = 0x258;
        var clock = new WorldClock();
        clock.SetDayHourMinute(DayHourMinute);
        return clock.Seconds;
    }

    // At a multiplayer gate the incoming party belongs to the player, but the world always belongs to the host.
    internal static WalkStart FromTown(TownGame town, int spoke, WorkingFiles world, uint seed) =>
        Start(town.Files, town.Party, town.Roster, spoke, world.WorldClock, seed, world.ReadSegment(spoke),
            world.WorldStates, world.MindBits, world.Portals, world.NpcStatus, world.UseInstalledSegments);

    /// <summary>
    /// The walk's start of a party entering level <paramref name="spoke"/> from the town: the party's members in its order, made as from the town; the level
    /// from <paramref name="segment"/> where the party left it before, else from its starting segment, else from its own files; the world states, the NPCs'
    /// mind bits and status and the portals carried, else 0.
    /// </summary>
    /// <exception cref="ContentFormatException">The level has no outdoor map.</exception>
    public static WalkStart Start(IGameFiles files, TownParty party, RosterFile roster, int spoke, uint clockSeconds, uint seed, LevelSegment? segment = null,
        byte[]? worldStates = null, uint[]? mindBits = null, WW.Core.Fight.PortalState? portals = null, short[]? npcStatus = null, bool useInstalledSegments = true)
    {
        if (!CanEnter(files, spoke))
        {
            throw new ContentFormatException($"level {spoke} has no outdoor map: a party from the town enters only such a level");
        }
        var members = party.Members.Select((m, place) => SaveGameReader.MemberOf(roster.RecordOf(m), place)).ToList();
        var places = Enumerable.Range(0, members.Count).ToArray();
        var save = new SaveGame("", "", spoke, places, new int[Members], 0, 0, new Vec3[Members], false, clockSeconds, members)
        {
            Segment = segment ?? (useInstalledSegments && files.Exists(SegmentFile(spoke)) ? SegmentReader.Parse(files.Read(SegmentFile(spoke))) : null),
            WorldStates = worldStates ?? new byte[WorldStateBytes],
            // orig: InitSpoke_ (d6spoke.c); SetPCReadyMode_ with 21, 0, 1 for each member
            ReadyModes = [.. Enumerable.Repeat(TalkReadyMode, Members)],
            ReadyTargets = [.. Enumerable.Repeat(1, Members)],
            NpcMindBits = mindBits ?? new uint[MindWords],
            // orig: LoadWorldGameData_ (segwrite.c); gNpcStatus from D6WORLD.DAT (a new world's has NPC 2 at 2)
            NpcStatus = npcStatus ?? WorldData.NpcStatus(WorldData.New()),
            Portals = portals,
        };
        var start = LevelLoader.Load(save, files);
        return start with { Game = start.Game with { RandomSeed = seed, Members = [.. start.Game.Members.Select(m => m.FromTown())], RestoredFromSave = false } };
    }
}
