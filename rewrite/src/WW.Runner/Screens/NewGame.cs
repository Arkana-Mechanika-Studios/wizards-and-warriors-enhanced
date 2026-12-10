using WW.Content.ExeTables;
using WW.Content.Saves;
using WW.Content.Text;
using WW.Core;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// A new game before the world: the village's hub (the main menu's START THE GAME, <see cref="Start"/>), or party creation at once in the village's inn
/// (<see cref="Begin"/>: the tours' and tests' way in); a gate takes the party into the world (<see cref="World"/>, <see cref="Walk"/>), which comes back to the same town (<see cref="TownGame"/>).
/// One turn per host frame, each giving the screen to draw. The roster is the player's own file and persists from game to game, as the original's.
/// </summary>
// orig: PlayDeep6_ (deep6.c), Deep6TownInn_, CreateChar_ (pccreate.c); the main menu's play sets the game state 2 (the hub),
// the hub's inn 3, the inn's create ball runs creation
// orig: InitParty_ (deep6.c), PartyResetToInn_ (pccreate.c); the roster's members back at the inn when a game begins
// new: Begin goes to creation first, a shortcut of the tests and tours; Start is the original's way
public sealed class NewGame
{
    private const int Village = 0;

    private const string ExeName = "deep6.exe";

    /// <summary>
    /// Why the game's <c>deep6.exe</c> cannot serve a new game (<see cref="ExeImage.Refusal"/>: it is neither the GOG build nor a copy of it edited only
    /// in its text and data), or null when it can or is missing (the game folder's check names missing files).
    /// </summary>
    // new: the launcher's check of the game folder, so a refused file is said before the game starts, not when a new game begins
    public static string? ExeRefusal(IGameFiles files) => files.Exists(ExeName) ? ExeImage.Refusal(files.Read(ExeName)) : null;

    /// <summary>The mod the game folder holds (its <c>deep6.exe</c> is the mod's program: <see cref="LudmeisterBridge"/>), which a new game plays; null: none.</summary>
    // new: 1.0 bridge, removed in 1.1 by the mod format (planned.md "Mods")
    public static Core.RuleSets.GameMod? FolderMod(IGameFiles files) => files.Exists(ExeName) ? LudmeisterBridge.ModOf(files.Read(ExeName)) : null;

    /// <summary>The name of the mod the game folder holds ("Ludmeister mod v1.1", <see cref="FolderMod"/>), for the launcher; null: none.</summary>
    public static string? FolderModName(IGameFiles files) => FolderMod(files)?.Name;

    private readonly SoundFrameBuffer _sounds = new();

    /// <summary>The sound requests the screens made since the last call (the host plays them with the turn; valid until the next call).</summary>
    public SoundFrame TakeSounds() => _sounds.Frame(Town.Sounds.Take());

    /// <summary>A new game over the game's files and the player's roster, its generator seeded with <paramref name="seed"/> (the original's: the clock).</summary>
    public NewGame(IGameFiles files, CreationContent content, TownContent town, RosterFile roster, uint seed)
        : this(new TownGame(files, content, town, roster, new GameRandom(seed)))
    {
    }

    private NewGame(TownGame town, bool atHub = false)
    {
        RosterRules.ResetToInn(town.Roster);
        Town = town;
        Town.GarethGreeting = true;
        Town.OpenHub(Village);
        if (atHub)
        {
            return;
        }
        Town.OpenInn();
        if (RosterRules.FreeSlot(town.Roster) is var slot and >= 0)
        {
            Town.Create(slot, () => { });
        }
    }

    /// <summary>A new game over the game's files, in party creation at once: the contents read, the roster from its file's bytes (null: none yet), handed back
    /// to <paramref name="saveRoster"/> at each change.</summary>
    public static NewGame Begin(IGameFiles files, byte[]? roster, Action<byte[]> saveRoster, uint seed) => new(TownGame.Open(files, roster, saveRoster, seed));

    /// <summary>The main menu's START THE GAME: a new game at the village's hub, as <see cref="Begin"/> otherwise.</summary>
    // orig: Deep6Main_ (deep6.c); gGameState 2: PlayDeep6_ runs Deep6Town_ in the town InitTown_ made at start (the village)
    public static NewGame Start(IGameFiles files, byte[]? roster, Action<byte[]> saveRoster, uint seed) =>
        new(TownGame.Open(files, roster, saveRoster, seed), atHub: true);

    /// <summary>The town: the roster, the party and its screens.</summary>
    public TownGame Town { get; }

    /// <summary>The town's party.</summary>
    public TownParty Party => Town.Party;

    /// <summary>The inn, as last opened.</summary>
    public Inn Inn => Town.Inn ?? _lastInn!;

    private Inn? _lastInn;

    /// <summary>The creation running, or null.</summary>
    public PartyCreation? Creation => Town.Creation;

    /// <summary>The hub, while the party is in it.</summary>
    public TownScreen? Hub => Town.Hub;

    /// <summary>The world the party entered by a gate (the walk's start and the entry), or null while it is in the town.</summary>
    public (WalkStart Start, EntryPlace Entry)? World { get; private set; }

    /// <summary>The party entered the world by a gate.</summary>
    public bool Entered => World is not null;

    /// <summary>The walk of the world the party entered (<see cref="World"/>), made when it is first asked; null while the party is in the town.</summary>
    public WalkGame? Walk => World is { } world ? _walk ??= new WalkGame(world.Start with { Game = world.Start.Game with { Difficulty = Difficulty(), GameRules = Rules() } }, world.Entry, Town) : null;

    /// <summary>
    /// The seed the level's load draws from as the party goes through the gate, where an earlier recording of the same steps gives the original's (the town's
    /// generator then: the input script's writer, <c>PlaythroughCrawl</c>); null in a game: the town's generator's.
    /// </summary>
    public uint? GateSeed { get; set; }

    /// <summary>The game options' difficulty (<c>gMonsterDifficulty</c>) the first level's creatures are made with; the host sets it from its settings.</summary>
    public Func<int> Difficulty { get; set; } = () => 1;

    /// <summary>The rules the new game plays with (the settings' rules of new games); Classic unless the host says otherwise, as the original's recordings play.</summary>
    public Func<Core.RuleSets.GameRules> Rules { get => Town.Rules; set => Town.Rules = value; }

    private WalkGame? _walk;

    /// <summary>The hub's exit chose to end the game.</summary>
    public bool Quit => Town.Quit;

    /// <summary>The hub's load ball was chosen: the owner opens the load screen, then <see cref="TownGame.LoadRefused"/> or the loaded game.</summary>
    // orig: PlayDeep6_ (deep6.c); gGameState 9: SaveRestore_Display_, then the hub again or Deep6Spoke_ with the save
    public bool LoadAsked => Town.LoadAsked;

    /// <summary>What the town asked for that is not ported (a building, a level without a starting segment), by name.</summary>
    public List<string> Asked => Town.Asked;

    /// <summary>One turn: the screen open reads the pointer (and the keys typed); the screen to draw.</summary>
    public ScreenFrame Turn(short x, short y, PointerButtons buttons, uint ms, IReadOnlyList<byte> typed)
    {
        _lastInn = Town.Inn ?? _lastInn;
        var frame = Town.Turn(x, y, buttons, ms, typed);
        _lastInn = Town.Inn ?? _lastInn;
        if (Town.Gate is { } gate && World is null)
        {
            // the level, the clock, the world states and the NPCs' mind bits and status from the working files (Deep6Spoke_'s LoadWorldGameData_)
            var folder = Town.Folder;
            World = (NewGameWorld.Start(Town.Files, Town.Party, Town.Roster, gate.Spoke, folder.WorldClock, GateSeed ?? Town.Random.Seed,
                    folder.Segment(gate.Spoke) is { } left ? SegmentReader.Parse(left) : null, folder.WorldStates, folder.MindBits, folder.Portals,
                    folder.NpcStatus),
                TownGates.Place(gate.Spoke, gate.Entry, default));
            Town.Leave();
        }
        return frame;
    }
}
