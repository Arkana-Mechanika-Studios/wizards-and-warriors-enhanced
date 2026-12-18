using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// One screen of the tour: its name, the frame it shows (a 2D screen) or the world's overlay (<see cref="World"/> set), the party's panels and the screen's
/// values, and where the pointer rests (null: off the screen). The frame is the game's own buffer: use it before the tour moves on.
/// </summary>
/// <param name="Name">The picture's name (<c>creation-race</c>, <c>town-inn</c> ...).</param>
/// <param name="Frame">The 2D screen's frame (its kind None in the world).</param>
/// <param name="World">The world's overlay, null on a 2D screen.</param>
/// <param name="Members">The party's panels the screen shows.</param>
/// <param name="Values">The screen's values.</param>
/// <param name="Pointer">The pointer on the 640 x 480 screen, or null.</param>
// new: no original counterpart; a viewing aid and the screens' check
internal sealed record TourStop(string Name, ScreenFrame Frame, WalkOverlay? World, IReadOnlyList<MemberPanel> Members, PanelValues Values,
    (short X, short Y)? Pointer)
{
    /// <summary>The scene of a world stop (the 3D view's), for a drawing that renders it.</summary>
    public SceneFrame Scene { get; init; }

    /// <summary>The game whose buffers the frame and the scene point into: kept alive while the stop is drawn.</summary>
    public object? Game { get; init; }

    /// <summary>
    /// One more turn of the stop's game, given that many milliseconds, with the pointer resting where it is: the stop as it is then (the window's profile plays a
    /// stop on as a window would, <c>TourProfile</c>); null where the stop is a still picture.
    /// </summary>
    public Func<uint, TourStop>? Turn { get; init; }
}

/// <summary>
/// Every screen a player reaches, played as a player would from a fresh game each (renderer.md, the inventory of the screens): our menus, every section of party
/// creation, the town's hub, inn, sheet, each building and the screens its balls open, and the world's interface, sheet, save screen and requests from a
/// save. <c>--menu-pictures</c> draws each into a PNG file; <c>ScreenTourTests</c> paints each and fails on an element that shows nothing.
/// </summary>
// new: no original counterpart
internal static partial class ScreenTour
{
    // a turn of the town's and creation's screens: the original's 45 ms; the turns a building waits for its guildmaster's greeting, after a click, and after a
    // click of creation (the creation tour waits 2 s)
    private const uint TurnMs = 45;
    private const int GreetingTurns = 300, ClickTurns = 40, CreationTurns = 45, Members = 3, GuideTurns = 33;
    private const PointerButtons Left = PointerButtons.LeftPressed | PointerButtons.LeftHeld, Right = PointerButtons.RightPressed | PointerButtons.RightHeld;

    /// <summary>Our own menus: the main menu, the in-game menu and each settings page, in the given words (none: English).</summary>
    public static IEnumerable<TourStop> Menus(GameSettings settings, MenuLayout layout, MenuTexts? texts = null)
    {
        var frames = new MenuFrames(new MenuScreens(layout));
        yield return Screen("main", frames.Frame(ListMenu.Main(canContinue: true, canStartNew: true, canLoad: true, texts)));
        yield return Screen("in-game", frames.Frame(ListMenu.InGame(canSave: true, texts)));
        var menu = new SettingsMenu(settings, null, texts ?? MenuTexts.English);
        for (var page = 0; page < SettingRows.Pages.Count; page++)
        {
            menu.Do(MenuCommand.Tab, page);
            yield return Screen($"settings-{page}-{SettingRows.Pages[page].ToLowerInvariant()}", frames.Frame(menu));
        }
    }

    /// <summary>Our own menus in a language pack's words (none: English), for a host that draws the tour.</summary>
    public static IEnumerable<TourStop> Menus(GameSettings settings, MenuLayout layout, TourWords? words) => Menus(settings, layout, words?.Texts);

    /// <summary>The options book in a language pack's words (none: English), our page laid out by <paramref name="bookWidth"/> with a pack.</summary>
    public static IEnumerable<TourStop> Options(IGameFiles files, TourWords? words, Func<string, int>? bookWidth) =>
        Options(files, words?.Texts, words is null ? null : bookWidth);

    /// <summary>The screens that are one picture and no element: the start's logo and the credits (the check sees their backdrop only).</summary>
    public static string[] PictureOnly => ["front-logo", "front-credits"];

    /// <summary>
    /// The options book over the default settings: each page (the game's first, as the original opens it), the render quality's list open, the key list's
    /// three screens and its key dialog, the reset's warning; our words in the given words (none: English), our page laid out by <paramref name="shownWidth"/>
    /// (a pack's: the painter's <c>BookTextWidth</c>; none: the original-style places).
    /// </summary>
    public static IEnumerable<TourStop> Options(IGameFiles files, MenuTexts? texts = null, Func<string, int>? shownWidth = null)
    {
        var book = new OptionsScreen(new GameSettings(), files, page: 2, keyScreen: 0, canReset: true, texts, shownWidth);
        TourStop Stop(string name, ScreenFrame frame) => new(name, frame, null, [], PanelValues.Empty, null) { Game = book };
        ScreenFrame Click(int x, int y)
        {
            book.Turn((short)x, (short)y, Left, TurnMs, null);
            return book.Turn((short)x, (short)y, PointerButtons.None, TurnMs, null);
        }
        (int X, int Y) Centre(ScreenFrame frame, string command, int argument)
        {
            var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(ScreenKind.Options, e.Command) == command && e.Argument == argument);
            return ((e.Left + e.Right) / 2, (e.Top + e.Bottom) / 2);
        }
        var frame = book.Turn(0, 0, PointerButtons.None, TurnMs, null);
        yield return Stop("options-game", frame);
        yield return Stop("options-sound", Click(179, 100));
        frame = Click(179, 68);
        yield return Stop("options-graphics", frame);
        var arrow = Centre(frame, "DropArrow", 1);
        yield return Stop("options-graphics-list", Click(arrow.X, arrow.Y));
        Click(arrow.X, arrow.Y);
        frame = Click(310, 100);
        yield return Stop("options-keyboard", frame);
        yield return Stop("options-keyboard-2", Click(469, 356));
        yield return Stop("options-keyboard-3", Click(469, 356));
        Click(429, 356);
        var key = Centre(Click(429, 356), "KeyBox", 0);
        yield return Stop("options-keyboard-dialog", Click(key.X, key.Y));
        book.Turn(0, 0, PointerButtons.None, TurnMs, "Escape");
        yield return Stop("options-ours", Click(462, 100));
        Click(310, 68);
        yield return Stop("options-reset-warning", Click(462, 149));
    }

    /// <summary>The original's front end: the logo at start, the main menu (idle, pointed at, a button blinking down), the credits.</summary>
    public static IEnumerable<TourStop> Front(IGameFiles files)
    {
        if (FrontScreen.Open(files) is not { } front)
        {
            yield break;
        }
        (short X, short Y) start = (320, 300);
        yield return new("front-logo", front.Logo(), null, [], PanelValues.Empty, null) { Game = front };
        yield return new("front-menu", front.Turn(0, 0, PointerButtons.None, TurnMs, default), null, [], PanelValues.Empty, null) { Game = front };
        yield return new("front-menu-start", front.Turn(start.X, start.Y, PointerButtons.None, TurnMs, default), null, [], PanelValues.Empty, start) { Game = front };
        yield return new("front-menu-pressed", front.Turn(start.X, start.Y, Left, TurnMs, default), null, [], PanelValues.Empty, start) { Game = front };
        // the program's menu with MULTI-PLAYER CONNECT, the widest label (v18h: set closer in the original's lettering, never cut)
        var program = FrontScreen.Open(files, multiplayer: true)!;
        yield return new("front-menu-multiplayer", program.Turn(0, 0, PointerButtons.None, TurnMs, default), null, [], PanelValues.Empty, null) { Game = program };
        // the credits: their button clicked, its blink waited
        front.Reopen();
        front.Turn(320, 360, Left, TurnMs, default);
        for (var turn = 0; turn < ClickTurns; turn++)
        {
            front.Turn(320, 360, PointerButtons.None, TurnMs, default);
        }
        yield return new("front-credits", front.Turn(320, 360, PointerButtons.None, TurnMs, default), null, [], PanelValues.Empty, null) { Game = front };
    }

    /// <summary>The main menu's load screen over a save folder, its first slot chosen and pointed at.</summary>
    public static IEnumerable<TourStop> Load(IGameFiles files, ISaveFolder folder)
    {
        var load = new MenuLoadScreen(folder, files);
        load.Turn(200, 48, Left, TurnMs, default);
        var frame = load.Turn(200, 48, PointerButtons.None, TurnMs, default);
        yield return new("menu-load", frame, null, [], load.Values, (200, 48)) { Game = load };
    }

    // a screen of our menus or the town without a party
    private static TourStop Screen(string name, ScreenFrame frame) => new(name, frame, null, [], PanelValues.Empty, null);

    /// <summary>
    /// A new game's creation, section by section, as the creation tour plays it: a human male warrior (race, sex,
    /// likeness, role, abilities, skills, name) and an elf female wizard (her spells' book and a school's page); each section idle and with the pointer on
    /// its first choice; then the inn with the two made.
    /// </summary>
    public static IEnumerable<TourStop> Creation(IGameFiles files)
    {
        var game = NewGame.Begin(files, null, _ => { }, 1);
        var models = new ScreenModels(game.Town.Files);
        var frame = game.Turn(0, 0, PointerButtons.None, TurnMs, []);
        TourStop Stop(string name, (short X, short Y)? pointer)
        {
            if (pointer is { } p)
            {
                frame = Wait(game, p, 2);
            }
            return new(name, frame, null, [], ScreenValues.Town(game.Town) with { Models = models.Of(game.Town, CreationTurns * TurnMs) }, pointer)
            {
                Game = game, Turn = ms => CreationTurn(name, game, models, pointer, ms),
            };
        }
        void Click(short x, short y, PointerButtons buttons = Left)
        {
            game.Turn(x, y, buttons, TurnMs, []);
            frame = Wait(game, (x, y), CreationTurns);
        }
        // the inn left at once by its back ball opens creation: the race (the creation tour's first click is the create ball)
        yield return Stop("creation-race", null);
        yield return Stop("creation-race-human", (161, 192));
        yield return Stop("creation-race-back", (81, 300));
        Click(161, 192);
        yield return Stop("creation-sex", null);
        yield return Stop("creation-sex-male", (280, 244));
        Click(280, 244);
        yield return Stop("creation-likeness", null);
        yield return Stop("creation-likeness-first", (161, 192));
        Click(161, 192);
        yield return Stop("creation-role", null);
        yield return Stop("creation-role-warrior", (201, 244));
        Click(201, 244);
        yield return Stop("creation-abilities", null);
        yield return Stop("creation-abilities-will", (180, 233));
        for (var point = 0; point < CreationPoints; point++)
        {
            Click(180, 233);
        }
        yield return Stop("creation-abilities-spent", (81, 266));
        Click(81, 266);
        yield return Stop("creation-skills", null);
        yield return Stop("creation-skills-first", (175, 189));
        foreach (var row in new short[] { 189, 206, 223 })
        {
            Click(175, row);
        }
        Click(81, 266);
        yield return Stop("creation-name", null);
        foreach (var letter in System.Text.Encoding.Latin1.GetBytes("aldo"))                // typed as the creation tour types it (the original raises it when the member is made)
        {
            frame = game.Turn(0, 0, PointerButtons.None, TurnMs, [letter]);
        }
        yield return Stop("creation-name-typed", null);
        Click(210, 314);
        yield return Stop("creation-inn-one-made", null);
        // the second member: an elf female wizard; her spells' book, a school's page
        Click(27, 228);
        foreach (var (x, y) in new (short, short)[] { (240, 192), (359, 244), (319, 244), (280, 244) })
        {
            Click(x, y);
        }
        // three clicks on each ability, as the creation tour spends them (a click without points left beeps)
        foreach (var row in new short[] { 293, 199, 217, 235, 311, 329, 347, 253 })
        {
            for (var click = 0; click < 3; click++)
            {
                Click(180, row);
            }
        }
        Click(81, 266);
        yield return Stop("creation-spells", null);
        yield return Stop("creation-spells-school", (137, 210));
        Click(137, 210);
        yield return Stop("creation-spells-page", (386, 238));
    }

    // the points a new member has to spend on its abilities
    private const int CreationPoints = 7;

    // a creation stop's next turn, its values and pictures made as the window makes them each turn (MenuHost.NewGameTurn)
    private static TourStop CreationTurn(string name, NewGame game, ScreenModels models, (short X, short Y)? pointer, uint ms)
    {
        var at = pointer ?? (0, 0);
        var frame = game.Turn(at.X, at.Y, PointerButtons.None, ms, []);
        return new(name, frame, null, TownPanels.Of(game.Town.PartyFrame()), ScreenValues.Town(game.Town) with { Models = models.Of(game.Town, ms) }, pointer)
        {
            Game = game, Turn = next => CreationTurn(name, game, models, pointer, next),
        };
    }

    // turns with the pointer resting at a place, the last frame
    private static ScreenFrame Wait(NewGame game, (short X, short Y) at, int turns)
    {
        var frame = default(ScreenFrame);
        for (var turn = 0; turn < turns; turn++)
        {
            frame = game.Turn(at.X, at.Y, PointerButtons.None, TurnMs, []);
        }
        return frame;
    }

    // the balls clicked for a building's sub screens: the large balls (the shipyard's buy, the town hall's bank, then the bank's deposit or withdrawal);
    // the small ball at (3, 252): the eight-ball buildings' third
    private static readonly (short X, short Y) LargeLeft = (27, 228), LargeRight = (72, 228), SmallUpLeft = (17, 266);

    // the guild's ball (the small ball at (3, 286)), the pool (35, 286), the second member's portrait, a list's first entry
    private static readonly (short X, short Y) SmallDownLeft = (17, 300), Pool = (49, 300), Second = (590, 120), FirstOffer = (180, 328), Done = (81, 300);

    /// <summary>
    /// The town's screens over <paramref name="open"/>'s town with the roster's first members in the party: the hub, the inn, the member's sheet, each
    /// building ported after its guildmaster's greeting and the screens its balls open.
    /// </summary>
    public static IEnumerable<TourStop> Town(Func<TownGame> open)
    {
        TourStop? One(string name, Action<TownGame> to, int turns = 1, params (short X, short Y)[] clicks) => Pointed(name, to, null, turns, clicks);
        TourStop? Pointed(string name, Action<TownGame> to, (short X, short Y)? pointer, int turns = 1, params (short X, short Y)[] clicks) =>
            Waited(name, to, pointer, ClickTurns, turns, clicks);
        TourStop? Waited(string name, Action<TownGame> to, (short X, short Y)? pointer, int clickTurns, int turns, params (short X, short Y)[] clicks) =>
            TownStop(open, name, to, pointer, clickTurns, turns, clicks);
        var stops = new List<Func<TourStop?>>
        {
            () => One("town-hub", _ => { }), () => One("town-hub-quit-question", _ => { }, 1, (18, 458)),
            () => One("town-inn", t => t.OpenInn()),
            () => One("town-sheet", t => t.SteeredSheet()),
            // the inn's review of the first member, its rename ball: GetPCName_'s text request (one line, OK on both buttons), as the original's town tour
            () => One("town-sheet-rename", t => t.OpenInn(), 1, (590, 40), (81, 266), (21, 222)),
            // the graveyard after a party wipe: four graves (an even and an odd place's names above and below)
            () => One("town-graveyard", t => t.OpenGraveyard([("Aldo", 0), ("Mix", 1), ("Thief", 2), ("Pixie", 3)])),
            // the guide's scene over the village's hub 1.5 s in, without speech, as the original's capture with the sound off
            () => One("town-guide", t => { t.SpeechOff = true; t.OpenGuide(); }, GuideTurns),
        };
        foreach (var (name, state) in Buildings)
        {
            stops.Add(() => One("town-" + name, t => t.OpenBuilding(state), GreetingTurns));
        }
        stops.AddRange(new Func<TourStop?>[]
        {
            () => One("town-shipyard-buy", t => t.OpenBuilding(6), GreetingTurns, LargeLeft),
            () => One("town-townhall-bank", t => t.OpenBuilding(5), GreetingTurns, LargeRight),
            () => One("town-townhall-deposit", t => t.OpenBuilding(5), GreetingTurns, LargeRight, LargeLeft),
            () => One("town-townhall-withdraw", t => t.OpenBuilding(5), GreetingTurns, LargeRight, LargeRight),
            () => One("town-pawnshop-buy", t => t.OpenBuilding(13), GreetingTurns, LargeLeft),
            () => One("town-pawnshop-sell", t => t.OpenBuilding(13), GreetingTurns, LargeRight),
            () => One("town-dojo-buy", t => t.OpenBuilding(11), GreetingTurns, LargeLeft),
            // the armory's repair list, the magic shop's enchant list, the temple's rites and bless list
            () => One("town-armory-repair", t => t.OpenBuilding(7), GreetingTurns, SmallUpLeft),
            () => One("town-magicshop-enchant", t => t.OpenBuilding(10), GreetingTurns, SmallUpLeft),
            () => One("town-temple-rites", t => t.OpenBuilding(8), GreetingTurns, LargeLeft),
            () => One("town-temple-bless", t => t.OpenBuilding(8), GreetingTurns, LargeRight),
            // the info bar's lines: a ball, a portrait, a list's entry, the inn's door from the hub
            () => Pointed("town-magicshop-ball", t => t.OpenBuilding(10), LargeLeft, GreetingTurns),
            () => Pointed("town-magicshop-portrait", t => t.OpenBuilding(10), (590, 40), GreetingTurns),
            () => Pointed("town-pawnshop-buy-item", t => t.OpenBuilding(13), (180, 328), GreetingTurns, LargeLeft),
            () => Pointed("town-magicshop-sell-item", t => t.OpenBuilding(10), FirstOffer, GreetingTurns, LargeLeft, FirstOffer, Done, LargeRight),
            () => Pointed("town-tavern-ale", t => t.OpenBuilding(12), LargeLeft, GreetingTurns),
            () => Pointed("town-magicshop-buy-item", t => t.OpenBuilding(10), FirstOffer, GreetingTurns, LargeLeft),
            () => Pointed("town-hub-inn", _ => { }, (430, 170)),
            // the Wizards' guild with the second member steered (the shops tour's clicks): its menu, its training and roles with the first offer pointed at
            () => Waited("town-mageguild", t => t.OpenBuilding(10), null, GreetingTurns, GreetingTurns, Second, Pool, SmallDownLeft),
            () => Waited("town-mageguild-training", t => t.OpenBuilding(10), FirstOffer, GreetingTurns, GreetingTurns, Second, Pool, SmallDownLeft, LargeRight),
            () => Waited("town-mageguild-roles", t => t.OpenBuilding(10), FirstOffer, GreetingTurns, GreetingTurns, Second, Pool, SmallDownLeft, LargeLeft),
        });
        foreach (var stop in stops)
        {
            if (stop() is { } shown)
            {
                yield return shown;
            }
        }
    }

    // a stop of a town: the roster's first members in its party, then what the action opens, the turns played, each click waiting its answer
    // (clickTurns), the pointer resting last; null without members
    internal static TourStop? TownStop(Func<TownGame> open, string name, Action<TownGame> to, (short X, short Y)? pointer, int clickTurns, int turns,
        params (short X, short Y)[] clicks) => TownStop(open, Members, name, to, pointer, clickTurns, turns, clicks);

    // the same with the roster's first `members` in the party (new: Tools 1, the Port of Brimloch Roon's whole party)
    internal static TourStop? TownStop(Func<TownGame> open, int members, string name, Action<TownGame> to, (short X, short Y)? pointer, int clickTurns,
        int turns, params (short X, short Y)[] clicks)
    {
        var town = open();
        town.SpeechOff = true;
        if (!town.HubWithMembers(members))
        {
            return null;
        }
        to(town);
        var frame = town.Frame();
        // the 3D pictures as a window makes them, each turn (Tools 2: the keeper's talking sets start with each message shown, as WalkSession.Step's)
        var pictures = new ScreenModels(town.Files);
        IReadOnlyDictionary<string, ScreenModel> models = pictures.Of(town, 0);
        for (var turn = 0; turn < turns; turn++)
        {
            frame = town.Turn(0, 0, PointerButtons.None, TurnMs, []);
            models = pictures.Of(town, TurnMs);
        }
        foreach (var (x, y) in clicks)
        {
            frame = town.Turn(x, y, Left, TurnMs, []);
            models = pictures.Of(town, TurnMs);
            for (var turn = 0; turn < clickTurns; turn++)
            {
                frame = town.Turn(x, y, PointerButtons.None, TurnMs, []);
                models = pictures.Of(town, TurnMs);
            }
        }
        if (pointer is { } p)
        {
            frame = town.Turn(p.X, p.Y, PointerButtons.None, TurnMs, []);
        }
        return new(name, frame, null, TownPanels.Of(town.PartyFrame()), ScreenValues.Town(town) with { Models = models }, pointer)
        {
            Game = town, Turn = ms => TownTurn(name, town, pictures, pointer, ms),
        };
    }

    // a town stop's next turn, its party, values and pictures made as the window makes them each frame (WalkSession.Step)
    private static TourStop TownTurn(string name, TownGame town, ScreenModels pictures, (short X, short Y)? pointer, uint ms)
    {
        var at = pointer ?? (0, 0);
        var frame = town.Turn(at.X, at.Y, PointerButtons.None, ms, []);
        return new(name, frame, null, TownPanels.Of(town.PartyFrame()), ScreenValues.Town(town) with { Models = pictures.Of(town, ms) }, pointer)
        {
            Game = town, Turn = next => TownTurn(name, town, pictures, pointer, next),
        };
    }

    /// <summary>
    /// The Port of Brimloch Roon (town 2), where the original's travel tour went: its hub, and its dojo, shipyard and pawn shop after the greeting, their
    /// buy lists with the first entry pointed at, the dojo's and the pawn shop's sell lists, the dojo's guild ball and the shipyard's second ball.
    /// The party is the roster's first six (the original's captures: the fixture brimloch-game01's six); the hub's and the dojo's pointer rest where
    /// the original's captures leave it (town 2's dojo.txt: t2_hub at 300, 400 and d1_dojo at 320, 150, the click that opened the dojo).
    /// </summary>
    public static IEnumerable<TourStop> Brimloch(Func<TownGame> open)
    {
        const int Port = 2, Party = 6;                                  // new: Tools 1: the whole party, as the original's captures show it
        TourStop? At(string name, int building, (short X, short Y)? pointer, params (short X, short Y)[] clicks) => TownStop(open, Party, name,
            t => { t.OpenHub(Port); if (building > 0) { t.OpenBuilding(building); } }, pointer, ClickTurns, building > 0 ? GreetingTurns : 1, clicks);
        var stops = new[]
        {
            At("brimloch-hub", 0, (300, 400)),
            At("brimloch-dojo", (int)GameStage.Dojo, (320, 150)), At("brimloch-dojo-buy", (int)GameStage.Dojo, null, LargeLeft),
            At("brimloch-dojo-buy-item", (int)GameStage.Dojo, FirstOffer, LargeLeft),
            At("brimloch-dojo-sell", (int)GameStage.Dojo, null, LargeRight), At("brimloch-dojo-sell-item", (int)GameStage.Dojo, FirstOffer, LargeRight),
            At("brimloch-dojo-guild", (int)GameStage.Dojo, null, SmallDownLeft),
            At("brimloch-shipyard", (int)GameStage.Shipyard, null), At("brimloch-shipyard-buy", (int)GameStage.Shipyard, null, LargeLeft),
            At("brimloch-shipyard-buy-item", (int)GameStage.Shipyard, FirstOffer, LargeLeft), At("brimloch-shipyard-ship", (int)GameStage.Shipyard, FirstOffer, LargeRight),
            At("brimloch-pawnshop", (int)GameStage.PawnShop, null), At("brimloch-pawnshop-buy", (int)GameStage.PawnShop, null, LargeLeft),
            At("brimloch-pawnshop-buy-item", (int)GameStage.PawnShop, FirstOffer, LargeLeft), At("brimloch-pawnshop-sell", (int)GameStage.PawnShop, null, LargeRight),
        };
        return stops.OfType<TourStop>();
    }

    // the buildings ported, by a name and their game state (the main program's state after the hub)
    private static IReadOnlyList<(string Name, int GameState)> Buildings { get; } =
    [
        ("tavern", (int)GameStage.Tavern), ("shipyard", (int)GameStage.Shipyard), ("townhall", (int)GameStage.TownHall), ("pawnshop", (int)GameStage.PawnShop),
        ("dojo", (int)GameStage.Dojo), ("magicshop", (int)GameStage.MagicShop), ("temple", (int)GameStage.Temple), ("armory", (int)GameStage.Armory),
    ];

    // a click: at which frame of a world stop, where on the 640 x 480 screen, which button
    // new: no original counterpart
    internal readonly record struct WorldClick(uint Frame, short X, short Y, PointerButtons Buttons)
    {
        /// <summary>The keys typed in that frame.</summary>
        public string Typed { get; init; } = "";
    }

    /// <summary>
    /// The world's interface from a save, each a fresh game of it driven by clicks as a player would: the world with the pointer in the view and on a ball,
    /// the sheet's four books (a right click on the first portrait, then its tabs), the save screen and the description's request over it.
    /// </summary>
    public static IEnumerable<TourStop> World(Func<WalkGame> newGame)
    {
        yield return Walked("world", newGame(), 6, new WorldClick(4, 300, 200, PointerButtons.None));
        yield return Walked("world-pointer-on-spell-ball", newGame(), 6, new WorldClick(3, 72, 228, PointerButtons.None));
        // the loading message over the view, as the window's walk shows it for the frame before a segment's load: a segment asked for after a few frames (the
        // crypt, as the crypt chamber's lever asks LOADSEGMENT 1, 1, 21, 1; the original's capture: session 4's script, D6PLAT_TRACE_AT at LoadSpokeSegment_)
        var loading = newGame();
        loading.ShowsLoading = true;
        Walked("world-loading", loading, 4);
        loading.AskSegment(1, 1, 21, 1);
        yield return Walked("world-loading", loading, 1);
        yield return Walked("sheet-inventory", newGame(), 8, new WorldClick(3, 590, 45, Right));
        // the map ball (mode 71): the parchment's small map
        yield return Walked("world-map-mode", newGame(), 8, new WorldClick(3, 81, 300, Left));
        for (var tab = 1; tab < 6; tab++)
        {
            yield return Walked($"sheet-tab{tab}", newGame(), 14, new WorldClick(3, 590, 45, Right), new WorldClick(9, (short)(108 + (34 * tab) + 14), 102, Left));
        }
        // the map book (tab 5): zoomed in; a red marker set and its note typed (the cursor shown), then ended by Enter
        WorldClick MapTab() => new(9, 108 + (34 * 5) + 14, 102, Left);
        yield return Walked("sheet-map-zoom", newGame(), 18, new WorldClick(3, 590, 45, Right), MapTab(), new WorldClick(14, 378, 184, Left));
        // as the original's capture run: zoomed out (scale 2), the red button, a click on the map, the text typed
        WorldClick[] Marker(string typed) => [new(3, 590, 45, Right), MapTab(), new(16, 378, 210, Left), new(18, 378, 255, Left),
            new(21, 230, 250, Left), new(24, 230, 250, PointerButtons.None) { Typed = typed }];
        yield return Walked("sheet-map-typing", newGame(), 26, Marker("gareth"));
        yield return Walked("sheet-map-marker", newGame(), 28, [.. Marker("gareth\r"), new(26, 450, 300, PointerButtons.None)]);
        // the journal (tab 4): the quests' list, Gareth's entry, its second page, the characters' list
        WorldClick JournalTab() => new(9, 108 + (34 * 4) + 14, 102, Left);
        WorldClick[] Journal(params (short X, short Y)[] clicks) => [new(3, 590, 45, Right), JournalTab(), .. clicks.Select((c, i) => new WorldClick((uint)(14 + 4 * i), c.X, c.Y, Left))];
        yield return Walked("sheet-journal-quests", newGame(), 18, Journal((450, 215)));
        yield return Walked("sheet-journal-entry", newGame(), 22, Journal((450, 215), (450, 215)));
        yield return Walked("sheet-journal-entry-next", newGame(), 26, Journal((450, 215), (450, 215), (378, 209)));
        yield return Walked("sheet-journal-characters", newGame(), 26, Journal((450, 215), (450, 200), (450, 232)));
        yield return Walked("sheet-spells-school", newGame(), 18, new WorldClick(3, 590, 270, Right), new WorldClick(9, 156, 102, Left), new WorldClick(13, 300, 280, Left));
        yield return Walked("sheet-itembox", newGame(), 14, new WorldClick(3, 590, 45, Right), new WorldClick(9, 127, 180, Right));
        // a portrait taken by its name bar and carried down the party panel; the dialog window's skull taken and pulled up (both while the button is held)
        yield return Walked("world-party-drag", newGame(), 8, new WorldClick(3, 575, 12, Left), new WorldClick(4, 575, 60, PointerButtons.LeftHeld),
            new WorldClick(5, 575, 130, PointerButtons.LeftHeld), new WorldClick(6, 575, 200, PointerButtons.LeftHeld), new WorldClick(7, 575, 200, PointerButtons.LeftHeld));
        yield return Walked("world-dialog-scroll", newGame(), 8, new WorldClick(3, 520, 428, Left), new WorldClick(4, 520, 400, PointerButtons.LeftHeld),
            new WorldClick(5, 520, 380, PointerButtons.LeftHeld), new WorldClick(6, 520, 360, PointerButtons.LeftHeld), new WorldClick(7, 520, 360, PointerButtons.LeftHeld));
        yield return Walked("save", newGame(), 10, new WorldClick(3, 81, 457, Left));
        // the quit ball opens the save screen; its exit asks before the game ends
        yield return Walked("save-exit-question", newGame(), 22, new WorldClick(3, 18, 458, Left), new WorldClick(10, 118, 352, Left));
        yield return Walked("request-description", newGame(), 16, new WorldClick(3, 81, 457, Left), new WorldClick(8, 230, 93, Left), new WorldClick(12, 344, 352, Left));
        // the description typed, as the requests tour of the original types it (MsgReqSpokeInputStrVerify_'s line in font 3)
        yield return Walked("request-description-typed", newGame(), 18, new WorldClick(3, 81, 457, Left), new WorldClick(8, 230, 93, Left),
            new WorldClick(12, 344, 352, Left), new WorldClick(15, 344, 352, PointerButtons.None) { Typed = "tour" });
    }

    /// <summary>
    /// The level-up, from the fixture whose first member has its next level's experience: the sheet's level-up ball pressed, the new level shown, the three
    /// lines, the ability points' dialog, the points spent (the continue ball), the skill to pick.
    /// </summary>
    public const string LevelUpFixture = "levelup-game00.sav";

    /// <summary>The fixture whose fourth member (Pixie, a priest) has its next level's experience: the level-up's spell step.</summary>
    public const string CasterLevelUpFixture = "levelup-caster-game00.sav";

    /// <summary>The fixture whose first member carries a readable item (the Prophetic Scroll, kind 244) in its pack's third cell: the sheet's text page.</summary>
    public const string ReadFixture = "read-game00.sav";

    /// <summary>The scroll's item box (its cell right-clicked on the first member's sheet), then its text page (the box's read ball).</summary>
    public static IEnumerable<TourStop> Reading(Func<WalkGame> newGame)
    {
        WorldClick[] Box(params WorldClick[] more) => [new(3, 590, 45, Right), new(9, 183, 182, Right), .. more];
        yield return Walked("sheet-itembox-scroll", newGame(), 14, Box());
        yield return Walked("sheet-text-page", newGame(), 40, Box(new WorldClick(15, 333, 336, Left), new WorldClick(17, 300, 420, PointerButtons.None)));
    }

    /// <summary>The level-up's stops (see the class's list); with <paramref name="caster"/>'s game, a caster's spell step: the schools offered, one opened.</summary>
    public static IEnumerable<TourStop> LevelUp(Func<WalkGame> newGame, Func<WalkGame>? caster = null)
    {
        WorldClick[] Rise(params (uint Frame, short X, short Y)[] clicks) =>
            [new(3, 590, 45, Right), new(9, 21, 222, Left), .. clicks.Select(c => new WorldClick(c.Frame, c.X, c.Y, Left))];
        // the sheet as it opens on the member who can rise: its level-up ball (ICLVLUP) beside the others
        yield return Walked("levelup-ball", newGame(), 8, new WorldClick(3, 590, 45, Right));
        yield return Walked("levelup-level", newGame(), 36, Rise());
        yield return Walked("levelup-points", newGame(), 80, Rise());
        yield return Walked("levelup-abilities", newGame(), 104, Rise());
        yield return Walked("levelup-abilities-spent", newGame(), 112, Rise((104, 180, 292), (107, 180, 292)));
        yield return Walked("levelup-skills", newGame(), 130, Rise((104, 180, 292), (107, 180, 292), (110, 81, 266)));
        yield return Walked("levelup-skill-picked", newGame(), 140, Rise((104, 180, 292), (107, 180, 292), (110, 81, 266), (132, 180, 189)));
        yield return Walked("levelup-done", newGame(), 170, Rise((104, 180, 292), (107, 180, 292), (110, 81, 266), (132, 180, 189), (142, 81, 266)));
        if (caster is null)
        {
            yield break;
        }
        // the fourth member's sheet, its level-up, the two points and the skill as above, then the spell book: Spirit opened on the circle (210, 172)
        WorldClick[] Cast(params (uint Frame, short X, short Y)[] clicks) =>
            [new(3, 590, 270, Right), new(9, 21, 222, Left), .. new (uint Frame, short X, short Y)[] { (104, 180, 292), (107, 180, 292), (110, 81, 266), (132, 180, 189), (142, 81, 266) }
                .Concat(clicks).Select(c => new WorldClick(c.Frame, c.X, c.Y, Left))];
        yield return Walked("levelup-spells", caster(), 175, Cast());
        yield return Walked("levelup-spells-school", caster(), 195, Cast((178, 210, 172)));
    }

    /// <summary>
    /// A fight: the party set down beside the village's Giant Tree Spider (the tests' place), the pointer resting on the spider while it attacks (the target's name
    /// and health under the pointer), then the party attacking it (the fight's lines), then the first blow a member takes (its splatter number on the box).
    /// </summary>
    public static IEnumerable<TourStop> Fight(Func<WalkGame> placed)
    {
        const uint CreatureTag = 0x20000000, Spider = 62;
        int SpiderOf(WalkGame game) => Enumerable.Range(0, 5000).First(p => game.Scene.TagOf(p) == (CreatureTag | Spider));
        var game = placed();
        yield return Walked("world-fight-target", game, 200, SpiderOf(game), new WorldClick(3, 320, 190, PointerButtons.None));
        game = placed();
        yield return Walked("world-fight-attacking", game, 400, SpiderOf(game), [.. Enumerable.Range(1, 12).Select(k => new WorldClick((uint)(30 * k), 320, 190, Left))]);
        game = placed();
        yield return Bitten("world-fight-splatter", game, 600, SpiderOf(game));
        // the party's wipe: each member dealt 30,000 (as the original's capture run's test step, DamageMonster_), then the frames to the warning card
        game = placed();
        game.HurtTheParty(WipeDamage);
        yield return Walked("world-party-wipe", game, 300, new WorldClick(3, 350, 360, PointerButtons.None));
    }

    // the Enter key typed (the talk's word said)
    private const string EnterKey = "\r";

    // more than any member's hit points (the fixture's party has 9,999)
    private const int WipeDamage = 30000;

    // the fight played on, the pointer on the spider, until a member's box shows a blow's number (its splatter, a second long), at most the given frames
    private static TourStop Bitten(string name, WalkGame game, uint most, int pick)
    {
        var output = default(FrameOutput);
        uint frame = 0;
        while (frame < most && (frame == 0 || !game.LastOverlay.Members.Any(m => m.Values.Text("damage").Length > 0)))
        {
            output = game.Frame(new FrameInput(frame++, TurnMs, 0, 320, 190, pick));
        }
        return WalkedStop(name, game, output, (320, 190), pick, frame);
    }

    /// <summary>The place beside the village's Giant Tree Spider (x, y, z, direction): the fight tests' place.</summary>
    public static IReadOnlyList<float> BesideTheSpider { get; } = [91970, 2200, 36300, 512];

    /// <summary>A game played some frames with clicks; its screen or world then, the pointer where the last click put it (the view's middle without one).</summary>
    public static TourStop Walked(string name, WalkGame game, uint frames, params WorldClick[] clicks) => Walked(name, game, frames, ScenePick.None, clicks);

    /// <summary><see cref="Walked(string, WalkGame, uint, WorldClick[])"/> with <paramref name="pick"/> under the pointer in the view.</summary>
    public static TourStop Walked(string name, WalkGame game, uint frames, int pick, params WorldClick[] clicks)
    {
        (short X, short Y) pointer = (320, 200);
        FrameOutput output = default;
        for (uint frame = 0; frame < frames; frame++)
        {
            var buttons = PointerButtons.None;
            var typed = "";
            foreach (var click in clicks.Where(c => c.Frame == frame))
            {
                (pointer, buttons, typed) = ((click.X, click.Y), click.Buttons, click.Typed);
            }
            output = game.Frame(new FrameInput(frame, TurnMs, 0, pointer.X, pointer.Y, pick) { Pointer = buttons, Typed = TypedKeys.Of(typed) });
        }
        return WalkedStop(name, game, output, pointer, pick, frames);
    }

    // a world stop from a frame's output; its next turn plays the game on with the pointer resting (the values made as the window makes them each frame)
    private static TourStop WalkedStop(string name, WalkGame game, in FrameOutput output, (short X, short Y) pointer, int pick, uint frame)
    {
        TourStop Next(uint ms) => WalkedStop(name, game, game.Frame(new FrameInput(frame, ms, 0, pointer.X, pointer.Y, pick)), pointer, pick, frame + 1);
        return output.Screen.Kind != ScreenKind.None
            ? new(name, output.Screen, null, output.Party.Given ? TownPanels.Of(output.Party) : ScreenValues.Panels(game), ScreenValues.Of(game), pointer)
            {
                Scene = output.Scene, Game = game, Turn = Next,     // a town screen's party comes with its frame, as the walk's session draws it
            }
            : new(name, output.Screen, game.LastOverlay, game.LastOverlay.Members, game.LastOverlay.Values, pointer) { Scene = output.Scene, Game = game, Turn = Next };
    }
}
