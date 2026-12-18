using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Flow;

/// <summary>The game's stage: what the program plays now.</summary>
// orig: _gGameState (deep6.c); PlayDeep6_'s states 0 (the main menu), 2 (the town), 9 (the hub's load), the world, 99 (the end)
public enum ProgramStage
{
    /// <summary>The main menu (the original's, or a host's own list).</summary>
    Front,

    /// <summary>A new game's screens: party creation, the inn, the village's hub, its buildings, before its first walk.</summary>
    NewGame,

    /// <summary>The main menu's load screen (also opened by the hub's load ball).</summary>
    Load,

    /// <summary>A walk (the world, and the town of its party once it is back).</summary>
    Walk,

    /// <summary>The end: the guild saved, nothing more is played.</summary>
    Done,
}

/// <summary>
/// The program's order around the walk, one for every host: the main menu; START THE GAME's hub (or party creation); a gate's walk; the hub's or the main
/// menu's load screen and a walk from the loaded save with its town; the end of a walk back to the main menu. It owns the roster, the shops' stock files
/// and the saves (the player's folder), the new games' and the loads' seeds (the clock) and the settings' rule inputs every walk is made with. A host
/// plays each stage's turns (<see cref="NewGame"/>, <see cref="Load"/>, <see cref="Walk"/>) and tells the flow after each; the flow changes the stage.
/// </summary>
// orig: PlayDeep6_ (deep6.c); its game states 0 (the main menu), 2 (the town), 9 (the hub's load), the world, 99 (the end)
public sealed class ProgramFlow(IGameFiles files, IPlayerFolder folder, Func<uint> clock, FrontScreen? front)
{
    /// <summary>The roster's file in the player's folder (the original's ROSTER.DAT in its folder).</summary>
    public const string RosterName = "ROSTER.DAT";

    private bool _loadFromHub;

    /// <summary>The game's stage.</summary>
    public ProgramStage Stage { get; private set; } = ProgramStage.Front;

    /// <summary>Told how each walk is made (an input recording listens); null: nobody.</summary>
    public IWalkStartNote? StartNote { get; init; }

    /// <summary>The settings whose rule inputs (the difficulty, the options) every walk is made with; a host sets them as the player changes them.</summary>
    public GameSettings Settings { get; set; } = new();

    /// <summary>A language pack's words the journal's entries are laid out in (the host's, with a pack), given to each town and walk; null: the English.</summary>
    public Func<string, bool, int, IReadOnlyList<string>>? JournalWords { get; init; }

    /// <summary>The original's main menu, or null where a host shows its own (the plain menus) or the folder holds no game.</summary>
    public FrontScreen? Front { get; } = front;

    /// <summary>The new game's screens, at <see cref="ProgramStage.NewGame"/> (and behind the hub's load screen).</summary>
    public NewGame? NewGame { get; private set; }

    /// <summary>The load screen, at <see cref="ProgramStage.Load"/>.</summary>
    public MenuLoadScreen? Load { get; private set; }

    /// <summary>The walk, at <see cref="ProgramStage.Walk"/>.</summary>
    public WalkGame? Walk { get; private set; }

    /// <summary>The town in front: the new game's, or the walk's home.</summary>
    public TownGame? Town => NewGame?.Town ?? Walk?.Home;

    /// <summary>The player's folder: the saves, the roster, the shops' stock.</summary>
    public IPlayerFolder Folder => folder;

    /// <summary>The main menu again.</summary>
    // orig: PlayDeep6_ (deep6.c); gGameState 0 runs Deep6Main_ again
    public void ToFront()
    {
        Front?.Reopen();
        Stage = ProgramStage.Front;
    }

    /// <summary>
    /// A new game over the roster file: START THE GAME's village hub (<paramref name="atHub"/>), or party creation at once (a host's own main menu); the
    /// generator from the clock, as the original seeds it. A returning player keeps their session party in the given town.
    /// </summary>
    // orig: Deep6Main_ (deep6.c): gGameState 2 after START THE GAME; MMClockTicks_, Random_Seed_ seed the generator
    public void BeginNewGame(bool atHub, int? returnToTown = null)
    {
        // the mods of new games as the settings say when the game begins (one missing is left out; the host refuses to start with a clash), over the files
        // as they change them
        var mods = NewGame.ModsOf(files, Settings.Packs.Mods);
        var modded = files.Playing(mods);           // the look mods among them too: they draw, and no save names them (InstalledMod.IsLook)
        var roster = SessionRoster.For(folder);
        var town = roster.OpenTown(modded, clock());
        // The inn rewrites membership on entry. Restore the matching contents before that first checkpoint.
        town.RestorePouches(roster.Pouches);
        var game = returnToTown is int destination ? NewGame.Back(town, destination) : NewGame.StartIn(town, atHub);
        game.Town.ShopFiles = ShopFiles(game.Town);
        game.Town.Messages = ProgramMessages(game.Town);
        game.Town.JournalWords = JournalWords;
        game.Difficulty = () => Settings.Gameplay.Difficulty;
        // the rules of new games as the settings say when the game begins (a later change is for the next), with those mods
        game.PlaysNewGamesRules(() => Settings, mods);
        NewGame = game;
        Stage = ProgramStage.NewGame;
    }

    /// <summary>
    /// After a turn of the new game's screens: a gate entered starts its walk; the load ball opens the load screen; the hub's quit (or a host's menu key,
    /// <paramref name="quitAsked"/>) goes back to the main menu.
    /// </summary>
    /// <exception cref="WW.Content.ContentFormatException">The gate's level cannot be made (the main menu is shown).</exception>
    // orig: TownBuild_ (townhub.c); PlayLocalParty_ at a gate, gGameState 9 for the load ball, gGameState 0 for the quit
    public void NewGameTurned(bool quitAsked = false)
    {
        var game = NewGame!;
        if (game.Entered)
        {
            EndNewGame();
            ToFront();
            StartNote?.FromElsewhere("the walk from a new game's gate (its party was made on the creation screens)");
            StartWalk(() => game.Walk!);
        }
        else if (game.LoadAsked)
        {
            OpenLoad(fromHub: true);
        }
        else if (game.Quit || quitAsked)
        {
            EndNewGame();
            ToFront();
        }
    }

    /// <summary>The main menu's load screen (or the hub's: leaving it shows the hub again).</summary>
    // orig: PlayDeep6_ (deep6.c); gGameState 9
    public void OpenLoad(bool fromHub = false)
    {
        Load = new MenuLoadScreen(folder, files);
        _loadFromHub = fromHub;
        Stage = ProgramStage.Load;
    }

    /// <summary>After a turn of the load screen: once it closes, a slot resumed starts the walk from it; left without one, the hub or the main menu again.</summary>
    /// <exception cref="WW.Content.ContentFormatException">The save cannot be loaded (the main menu is shown).</exception>
    public void LoadTurned()
    {
        if (Load is not { Closed: true } load)
        {
            return;
        }
        Load = null;
        if (_loadFromHub && load.Chosen is null && NewGame is { } game)
        {
            // the restore screen left: the hub again
            game.Town.LoadRefused();
            Stage = ProgramStage.NewGame;
            return;
        }
        EndNewGame();
        ToFront();
        if (load.Chosen is { } chosen)
        {
            StartFromSave(chosen);
        }
    }

    /// <summary>The main menu's continue: the walk from the newest save; false when the folder holds none.</summary>
    public bool Continue()
    {
        if (folder.Newest() is not { } slot || folder.Read(slot) is not { } save)
        {
            return false;
        }
        StartFromSave(save);
        return true;
    }

    /// <summary>
    /// A session's walk (round R5): made by <paramref name="make"/> over the game's files (the look mods ticked) with the player's own town at the seed given
    /// (its roster file, its shops' files), its save folder the player's; no globals carried from an earlier walk, so that the session's recording plays the
    /// same from its save.
    /// </summary>
    public void PlaySession(Func<IGameFiles, Func<IGameFiles, uint, TownGame>, WalkGame> make, Func<IGameFiles, uint, TownGame> openTown)
    {
        var walk = make(Looking(), (game, seed) =>
        {
            var town = openTown(game, seed);
            town.ShopFiles = ShopFiles(town);
            town.JournalWords = JournalWords;
            return town;
        });
        walk.SaveFolder = folder;
        walk.JournalWords = JournalWords;
        Walk = walk;
        Stage = ProgramStage.Walk;
    }

    /// <summary>
    /// A walk from a save's bytes with the town of the game (its roster the save's, written to the roster file as the original's load restores ROSTER.DAT);
    /// the generator seeded from the clock and the settings' difficulty, as a load in the original.
    /// </summary>
    /// <exception cref="WW.Content.ContentFormatException">A file is malformed (the main menu is shown).</exception>
    // orig: RestoreCurrentGame_ (segwrite.c); the generator is seeded from the clock (timeGetTime) before the level's first draws
    public void StartFromSave(byte[] save)
    {
        StartNote?.FromSave(save);
        StartWalk(() =>
        {
            var start = LevelLoader.WithDifficulty(LevelLoader.LoadSave(save, Looking(), ClockSeed()), Settings.Gameplay.Difficulty);
            return new WalkGame(start) { Home = OpenTown(start.Files ?? files) };
        });
    }

    /// <summary>A walk a host made itself (a command line's walk) is played.</summary>
    public void Play(WalkGame walk)
    {
        walk.JournalWords = JournalWords;
        Walk = walk;
        Stage = ProgramStage.Walk;
    }

    private WalkGame? _campaign;

    /// <summary>Play a detached host world. Personal saves and the next game's globals stay separate.</summary>
    public void PlayCampaign(WalkGame game)
    {
        _campaign = game;
        Play(game);
    }

    /// <summary>The walk has ended (its game's end, the host's menu): its town's guild saved, the main menu again.</summary>
    public void WalkEnded()
    {
        Walk?.Home?.SaveGuild();
        if (Walk != _campaign) _worldBefore = Walk?.World ?? _worldBefore;
        _campaign = null;
        Walk = null;
        ToFront();
    }

    /// <summary>The program ends: whatever town is open saves its guild.</summary>
    // orig: DoneStuff_ (deep6.c); gGameState 99
    public void End()
    {
        EndNewGame();
        Walk?.Home?.SaveGuild();
        Walk = null;
        Load = null;
        Stage = ProgramStage.Done;
    }

    // the world of the walk that ended last (null: none yet this run): the next walk goes on from the globals no load sets
    private WW.Core.Composition.WalkWorld? _worldBefore;

    // a walk made: the settings' rule inputs set on it and the player's folder for its save screen; one that cannot be made leaves the stage as it was.
    // The program's globals live on from the walk that ended before it (a quit to the main menu and a load, or a new game): body.c's inertia, bob and the
    // view's catch-up, the weather, the C run time's generator, the encounters' timer (WalkWorld.KeepAcrossTheLoad)
    // orig: PlayDeep6_ (deep6.c); the main menu, the hub and the load run in the one process, and no load sets those globals
    private void StartWalk(Func<WalkGame> make)
    {
        var walk = make();
        if (_worldBefore is { } before)
        {
            walk.World.KeepAcrossTheLoad(before);
        }
        walk.SaveFolder = folder;
        walk.JournalWords = JournalWords;
        Settings.ApplyTo(walk);
        walk.LevelStarts();       // the walk's first level starts as the settings ask (time-phase by default)
        Walk = walk;
        Stage = ProgramStage.Walk;
    }

    // the new game's screens are left: its guild saved
    private void EndNewGame()
    {
        NewGame?.Town.SaveGuild();
        NewGame = null;
    }

    // the game's files with the look mods the settings tick (InstalledMod.IsLook: pictures only), which play over every game, a loaded one too; the load
    // settles the save's own mods over them (ModsAtLoad)
    private IGameFiles Looking() => files.Playing(files.Shelf.Looks(Settings.Packs.Mods));

    // a seed from the clock for a game started from a save (never 0)
    private uint ClockSeed() => clock() is var tick and not 0 ? tick : 1;

    // the town between adventures over the roster file, over the game's files as its mods change them
    private TownGame OpenTown(IGameFiles game)
    {
        // RestoreHome supplies both the roster and its pouch table from the save.
        var town = SessionRoster.For(folder).OpenTown(game, clock());
        town.ShopFiles = ShopFiles(town);
        town.Messages = ProgramMessages(town);
        town.JournalWords = JournalWords;
        return town;
    }

    // the NPCs' and guildmasters' message globals of the program: the walk's that ended last, else the town's own (the program's first)
    // orig: _gMsgMDRID, _gMsgID, _gMsgIDNPC, _npcMsgIDX and the queue's tables (npc.c): globals no main menu or new game sets
    private WW.Core.Scripts.MessageTables ProgramMessages(TownGame town) => _worldBefore?.Npcs.Messages.Tables ?? town.Messages;

    // the shops' stock files in the town's working files (the original's folder, packed by a save, restored by a load), the guild's in the player's folder
    private TownFiles ShopFiles(TownGame town) => new(files, () => town.Folder.Files, folder.ReadFile, folder.WriteFile);
}
