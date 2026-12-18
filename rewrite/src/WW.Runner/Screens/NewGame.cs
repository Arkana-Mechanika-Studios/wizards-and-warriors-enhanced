using WW.Content.ExeTables;
using WW.Content.Saves;
using WW.Content.Text;
using WW.Core;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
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
    /// in its text and data) in the given words, or null when it can or is missing (the game folder's check names missing files).
    /// </summary>
    // new: the launcher's check of the game folder, so a refused file is said before the game starts, not when a new game begins
    public static Func<MenuTexts, string>? ExeRefusal(IGameFiles files) =>
        files.Exists(ExeName) && ExeImage.Refusal(files.Read(ExeName)) is { } refusal ? texts => texts.Say(refusal) : null;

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
    public static NewGame Start(IGameFiles files, byte[]? roster, Action<byte[]> saveRoster, uint seed) => StartIn(TownGame.Open(files, roster, saveRoster, seed));

    /// <summary>Start in an open town at the hub or go straight to party creation.</summary>
    public static NewGame StartIn(TownGame town, bool atHub = true) => new(town, atHub);

    /// <summary>The mods of new games (their ids as the settings name them; one not installed is left out) on the shelf of <paramref name="files"/>.</summary>
    // new: the settings' mods of a new game (ProgramFlow's and a session's new adventure's, v18d)
    public static IReadOnlyList<Mods.InstalledMod> ModsOf(IGameFiles files, IReadOnlyList<string> ids) => files.Shelf.Choose(ids, [], []);

    /// <summary>
    /// The game plays the rules of new games as <paramref name="settings"/> say them when it begins (a later change is for the next), with the rule mods among
    /// <paramref name="mods"/> (the look mods draw only).
    /// </summary>
    // new: ProgramFlow's new game and a session's new adventure (v18d)
    public void PlaysNewGamesRules(Func<GameSettings> settings, IReadOnlyList<Mods.InstalledMod> mods) =>
        Rules = () => settings().RulesForNewGames().WithMods([.. mods.Where(m => !m.IsLook).Select(m => m.Mod)]);

    /// <summary>
    /// A session's player that lost its host back in its own game (as <see cref="Start"/>): the hub of <paramref name="town"/> (the session's start town), and
    /// every roster member that was out with the player (out on the adventure, or in its town's party, as the host last sent the roster back) in the party
    /// again, its mana full and the level's afflictions cleared, as a party returning to town is.
    /// </summary>
    // orig: HostLost_ (network.c): ReturnToTown_ with state 18; ReturnParty_ writes nothing for that state and leaves the town's party empty
    // DIVERGENCE (v17c): the original's player found an empty party and its members still out; ours finds them in its party (TownReturn.ToTown)
    public static NewGame Back(IGameFiles files, byte[]? roster, Action<byte[]> saveRoster, uint seed, int town) =>
        Back(TownGame.Open(files, roster, saveRoster, seed), town);

    /// <summary>Return the session's party to a local town with its pouch contents already restored.</summary>
    public static NewGame Back(TownGame home, int town)
    {
        // Keep party membership before the new game's inn resets it.
        var were = home.Roster.Values.ToArray();
        var game = StartIn(home);
        game.Town.OpenHub(Math.Clamp(town, 0, 2));
        foreach (var slot in RosterRules.Listed(game.Town.Roster).Where(s => were[s] != Inn.AtTheInn).Take(TownParty.Size))
        {
            var member = game.Town.Roster.Read(slot);
            TownReturn.ToTown(member);
            TownReturn.Record(game.Town.Roster, member, Inn.InTheParty);
            game.Party.Add(member);
        }
        return game;
    }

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
    public WalkGame? Walk => World is { } world ? _walk ??= new WalkGame(Played(world.Start), world.Entry, Town) : null;

    // a walk's start with the game's difficulty and rules
    private WalkStart Played(WalkStart start) => start with { Game = start.Game with { Difficulty = Difficulty(), GameRules = Rules() } };

    /// <summary>
    /// A multiplayer session's world of a new adventure (v18d): the level the village's first gate leads to, made as a gate makes it (<see cref="WorldAt"/>)
    /// with the game's difficulty and rules, and set aside: no party in it. The first player to leave its town by a gate makes the level it enters again from
    /// the same working files (<c>WalkGame</c>'s entry of a set-aside world calls <see cref="NewGameWorld.Start"/> as this game's gate does).
    /// </summary>
    // new: the session plays the game's starting world, as single play's new game (the user, 2026-12-13); the original's controller played its own adventure
    public WalkGame SessionWorld() => WalkGame.SetAside(Played(WorldAt(TownGates.Leads(Village, 0, 0).Spoke)), Town);

    // the level a gate leads to, the clock, the world states and the NPCs' mind bits and status from the working files (Deep6Spoke_'s LoadWorldGameData_)
    private WalkStart WorldAt(int spoke) => NewGameWorld.FromTown(Town, spoke, Town.Folder, GateSeed ?? Town.Random.Seed);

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
            World = (WorldAt(gate.Spoke), TownGates.Place(gate.Spoke, gate.Entry, default));
            Town.Leave();
        }
        return frame;
    }
}
