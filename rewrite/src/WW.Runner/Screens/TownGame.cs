using WW.Content.ExeTables;
using WW.Content.Saves;
using WW.Content.Text;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Core.Scripts;
using WW.Core.Sound;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// The town between adventures: the roster and the town's party, and the screens the main program runs while the party is in a town: the hub,
/// the inn with party creation, the requests over them. A new game begins in it (<see cref="NewGame"/>); the walk comes back to it when the party leaves a
/// level for a town (<see cref="WalkGame"/>), and leaves it by a gate (<see cref="Gate"/>). One turn per host frame, each giving the screen to draw.
/// </summary>
// orig: PlayDeep6_ (deep6.c), Deep6Town_ (townhub.c), Deep6TownInn_, CreateChar_ (pccreate.c); its states while the
// party is in a town: 2 the hub, 3 the inn, the buildings (5 to 13); the inn's create ball runs creation
public sealed partial class TownGame : IInnSeams, ITownRecords, ITownSheetSeams, ITownBuildingSeams
{
    private const int LocalPlayer = 1;
    private readonly CreationContent _content;
    private readonly TownContent _town;
    private readonly ScreenFrameBuffer _frame = new(80, 2048);
    private Inn? _inn;
    private PartyCreation? _creation;
    private Action? _created;
    private ButtonRequest? _request;
    private Action<int>? _answered;
    private TownScreen? _hub;

    /// <summary>The town over the player's roster; its rules draw from <paramref name="random"/> (the game's generator, shared with the world).</summary>
    public TownGame(IGameFiles files, CreationContent content, TownContent town, RosterFile roster, GameRandom random)
    {
        Files = files;
        _content = content;
        _town = town;
        Roster = roster;
        Random = random;
        View = new TownView(town.Tables.StartFrame);
        CanEnter = spoke => NewGameWorld.CanEnter(files, spoke);
        Folder = WorkingFiles.FromGameFolder(files);
        ShopFiles = TownFiles.InMemory(files, () => Folder.Files);
    }

    /// <summary>The sound cues of the town's screens (the walk takes them into its frames).</summary>
    public SoundCues Sounds { get; } = new();

    /// <summary>The game's working files (the original's folder): the game folder's at a new game, a loaded save's after a load.</summary>
    public WorkingFiles Folder { get; set; }

    /// <summary>The guide greets the party when it first leaves the inn with members (a new game's; <see cref="WorkingFiles.GarethGreets"/>).</summary>
    public bool GarethGreeting { get; set; }

    /// <summary>
    /// The town of a game over the game's files: the contents read, the roster from its file's bytes (null: none yet), handed back to
    /// <paramref name="saveRoster"/> at each change; the generator seeded with <paramref name="seed"/> (a loaded game's world gives it its own at the return).
    /// </summary>
    public static TownGame Open(IGameFiles files, byte[]? roster, Action<byte[]> saveRoster, uint seed)
    {
        var town = TownContent.Load(files, ExeImage.Open(files.Read(ExeName)), TextReaders.ReadStrings(files.Read(TextReaders.StringFile)));
        return new TownGame(files, CreationContent.Load(files), town, new RosterFile(roster, saveRoster), new GameRandom(seed));
    }

    private const string ExeName = "deep6.exe";

    /// <summary>The game's files.</summary>
    public IGameFiles Files { get; }

    /// <summary>The roster.</summary>
    public RosterFile Roster { get; }

    /// <summary>The game's generator.</summary>
    public GameRandom Random { get; }

    /// <summary>The town's view, which keeps its frame between visits.</summary>
    public TownView View { get; }

    /// <summary>The town's party (<c>_lpc</c>).</summary>
    public TownParty Party { get; } = new();

    /// <summary>The town the party is in (<c>gTownNumber</c>).</summary>
    public int Town { get; private set; }

    /// <summary>The inn, while it is open.</summary>
    public Inn? Inn => _inn;

    /// <summary>The creation running, or null.</summary>
    public PartyCreation? Creation => _creation;

    /// <summary>The hub, while the party is in it.</summary>
    public TownScreen? Hub => _hub;

    /// <summary>The gate the party left by, its level and entry (<c>gSpokeNumber</c>, <c>gSpokeEntryNum</c> after <c>SetSpokeEntry_</c>); null while it is in the town.</summary>
    public (int Spoke, int Entry)? Gate { get; private set; }

    /// <summary>The hub's exit chose to end the game.</summary>
    public bool Quit { get; private set; }

    /// <summary>What the town asked for that is not ported (a building, a level without a starting segment), by name.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>The level a gate leads to can be entered (its starting segment and outdoor map are in the game's folder); a gate to another level brings the party back to the hub.</summary>
    public Func<int, bool> CanEnter { get; set; }

    /// <summary>The hub of town <paramref name="town"/> opens (a game begins in the village's, the party comes back from a level to its town's).</summary>
    // orig: PlayDeep6_ (deep6.c); gGameState 2 runs Deep6Town_ (townhub.c); ReturnToTown_ (d6spoke.c) sets it
    public void OpenHub(int town)
    {
        Town = town;
        Gate = null;
        _inn = null;
        _hub = new TownScreen(_town, town, View, Party, sounds: Sounds) { Records = this, Requests = (q, yes) => Ask(q, true, a => yes(a != 0)) };
    }

    /// <inheritdoc/>
    // orig: PoolPCGold_ (townsmit.c) from Deep6Town_'s pool ball; C#: Inventory.PoolGold
    public void PoolGold(int member) => _content.Inventory(Random).PoolGold(Party.Records[member]!, Core.Items.Inventory.None, Party.Members);

    /// <inheritdoc/>
    // orig: PartyToInn_ (pccreate.c) from Deep6Town_'s exit; C#: Inn.PartyToInn
    public void PartyToInn() => Inn.PartyToInn(Roster, Party);

    /// <summary>The town's inn opens.</summary>
    // orig: PlayDeep6_ (deep6.c); gGameState 3 runs Deep6TownInn_ (pccreate.c)
    public void OpenInn()
    {
        _hub = null;
        _inn = NewInn();
    }

    /// <summary>One turn: the screen open reads the pointer (and the keys typed); the screen to draw.</summary>
    public ScreenFrame Turn(short x, short y, PointerButtons buttons, uint ms, IReadOnlyList<byte> typed)
    {
        _hub?.Widen(WideColumns);
        var pointer = new ScreenPointer(x, y, (ScreenButtons)(byte)buttons);
        var elapsed = (int)ms;
        if (_sheet is { Sheet.Closed: true } && _request is null && _nameRequest is null)
        {
            // a sheet closed from outside its turn (DeletePC_ answered): the screen under it reads this turn, as the original's loop goes on in the same pass
            CloseSheet();
        }
        if (_nameRequest is { } named)
        {
            named.Turn(pointer, elapsed, typed);
            if (named.Closed)
            {
                Named(named);
            }
        }
        else if (_request is { } request)
        {
            request.Turn(pointer, elapsed);
            if (request.Closed)
            {
                _request = null;
                _answered!(request.Answer);
            }
        }
        else if (_creation is { } creation)
        {
            creation.Turn(pointer, elapsed, typed);
            if (creation.Stage == CreationStage.Over)
            {
                EndCreation(creation);
            }
        }
        else if (_sheet is { Rising: { } rise } risingSheet)
        {
            RiseTurn(risingSheet, rise, pointer, elapsed);
        }
        else if (_sheet is { Sheet.Closed: false } sheet)
        {
            sheet.Sheet.Turn(pointer, elapsed);
            if (sheet.Sheet.Closed)
            {
                CloseSheet();
            }
        }
        else if (_building is { } building)
        {
            building.Turn(pointer, elapsed);
            if (building.Left)
            {
                LeaveBuilding();
            }
        }
        else if (_graveyard is { } graves)
        {
            GraveyardTurn(graves, pointer);
        }
        else if (_guide is { } guide && _hub is { } under)
        {
            GuideTurn(guide, under, pointer, elapsed, typed);
        }
        else if (_hub is { } hub)
        {
            HubTurn(hub, pointer, elapsed);
        }
        else if (_inn is { } inn)
        {
            InnTurn(inn, pointer, elapsed);
        }
        return Frame();
    }

    /// <summary>The game's strings (the town's screens' values).</summary>
    public Core.Text.StringTable Strings => _content.Strings;

    /// <summary>The item kinds (the town's screens' values).</summary>
    public IReadOnlyList<Core.Fight.ItemKind> ItemKinds => _content.ItemKinds;

    /// <summary>The game's content the town's screens read (the spell table's rows of the item boxes' spell lines, the dialog font of the message window).</summary>
    public CreationContent Content => _content;

    /// <summary>The town's party as the screens show it at the right (read only; valid until the next frame).</summary>
    public ScreenParty PartyFrame() => _party.Party(Party, Roster);

    private readonly TownPartyBuffer _party = new();

    /// <summary>The screen to draw: a request over the rest, else creation, the hub or the inn.</summary>
    public ScreenFrame Frame()
    {
        if ((_nameRequest?.Layout ?? _request?.Layout) is { } requested)
        {
            return _frame.Frame(ScreenKind.Request, _nameRequest is null ? 0 : ClassicRequestLayout.TextFrameSet, 0, requested.Elements);
        }
        if (_creation is { Request: TextRequest text })
        {
            return _frame.Frame(ScreenKind.Request, ClassicRequestLayout.TextFrameSet, 0, text.Layout.Elements);
        }
        if (_creation is { Request: ButtonRequest question })
        {
            return _frame.Frame(ScreenKind.Request, 0, 0, question.Layout.Elements);
        }
        if (_creation is { } creation)
        {
            return _frame.Frame(ScreenKind.Creation, (int)creation.Stage, creation.PressedPicture, CreationLayout(creation).Elements);
        }
        if (_sheet is { Rising: { } rise } risingSheet)
        {
            return RiseFrame(risingSheet, rise);
        }
        if (_sheet is { } sheet)
        {
            var book = sheet.Sheet.Current;
            return _frame.Frame(ScreenKind.MemberSheet, (int)book.Book, book.Member, book.Shown.Elements);
        }
        if (_building is { } shown)
        {
            return _frame.Frame(ScreenKind.Building, (int)shown.Rules.Screen, Party.Count > 0 ? Party.Steered : -1, shown.Layout.Elements.Concat(TownDialogLines.Of(shown, _content.DialogFont)));
        }
        if (_graveyard is { } graves)
        {
            return _frame.Frame(ScreenKind.Graveyard, 0, -1, graves.Layout.Elements);
        }
        if (_guide is { } guide && _hub is { } under)
        {
            return GuideFrame(guide, under);
        }
        if (_hub is { } hub)
        {
            return hub.Frame();
        }
        return _frame.Frame(ScreenKind.Inn, 0, Party.Count > 0 ? Party.Steered : -1, _inn?.Layout.Elements ?? []);
    }

    /// <summary>
    /// The party comes back from a level (<c>ReturnToTown_</c>): the world's records of the party, in its order, go to the roster and the town's party
    /// (<see cref="TownReturn.ReturnParty"/>), and the town's hub opens, its rules drawing from the world's generator.
    /// </summary>
    /// <param name="records">The world's whole records of the party (<c>pc</c>), in the party's order.</param>
    /// <param name="town">The town the level's event leads to.</param>
    /// <param name="state">The game state the level is left for: 14 by a town's gate (ENTERTOWN), 15 the game quit in the world (nothing recorded, no party).</param>
    /// <param name="seed">The world's generator as the level left it.</param>
    // orig: ReturnToTown_, ReturnParty_ (d6spoke.c); called with gGameState
    public void Return(IReadOnlyList<byte[]> records, int town, int state, uint seed)
    {
        var members = records.Select(Roster.Adopt).ToList();
        TownReturn.ReturnParty(Roster, Party, members, state, town, LocalPlayer);
        Random.Reseed(seed);
        OpenHub(town);
    }

    /// <summary>
    /// A saved game is loaded (<c>RestoreCurrentGame_</c>): the town's party goes back to the roster, then the roster is the save's archive's; the party is
    /// then the world's, out on an adventure.
    /// </summary>
    // orig: RestoreCurrentGame_ (segwrite.c): PartyToInn_ (pccreate.c), RestoreArchive_ (segwrite.c)
    public void Restore(GameArchive archive)
    {
        Inn.PartyToInn(Roster, Party);
        if (archive.Roster is { } roster)
        {
            Roster.Restore(roster);
        }
        _hub = null;
        _inn = null;
        _creation = null;
        _request = null;
        Gate = null;
        LoadAsked = false;
    }

    /// <summary>The hub's load option was chosen: the owner opens the load screen (<c>gGameState</c> 9), then the hub again or the loaded game.</summary>
    public bool LoadAsked { get; private set; }

    /// <summary>The load screen closed without a game: the hub again.</summary>
    public void LoadRefused()
    {
        LoadAsked = false;
        OpenHub(Town);
    }

    /// <summary>The party has entered the level of <see cref="Gate"/>: its members written to the roster out on an adventure, the town's party empty.</summary>
    // orig: PlayDeep6_ (deep6.c); its case 4: PlayLocalParty_, DoneTown_, PartyToInn_, SetSpokeEntry_, then Deep6Spoke_'s RecordPC_ with 1
    // then the folder's files with the roster become the adventure's archive (D6ARCHIV.DAT), which the inn's revert restores
    public void Leave()
    {
        TownReturn.LeaveTown(Roster, Party, LocalPlayer);
        Folder.AdventureBegins(Roster.Bytes());
        Gate = null;
    }

    // the town's inn over the roster and the town's party; the revert ball where the game folder has the archive (InitTInn_)
    private Inn NewInn() => new(Roster, Party, new ClassicInnLayout(), this, _content.InnTexts, _content.Inventory(Random), Town, LocalPlayer, AdventureArchived, Sounds);

    /// <summary>The game folder has the archive of the last adventure's start (<c>D6ARCHIV.DAT</c>): the inn offers the revert (<c>gInnRecallFlag</c>).</summary>
    /// <remarks>The working files' (<see cref="Folder"/>); a replay may set it as the original's folder had it.</remarks>
    public bool AdventureArchived
    {
        get => _adventureArchived ?? Folder.Adventure is not null;
        set => _adventureArchived = value;
    }

    private bool? _adventureArchived;

    /// <inheritdoc/>
    public void Create(int slot, Action done)
    {
        _created = done;
        _creation = _content.Begin(Random, new ClassicRequestLayout(), slot, Town, Sounds);
    }

    // orig: CreateChar_ (pccreate.c); its end: SavePC_(slot, tempPC, 0) when the member was named
    private void EndCreation(PartyCreation creation)
    {
        if (creation.Created)
        {
            Roster.Write(creation.Slot, creation.Member, Inn.AtTheInn);
        }
        _creation = null;
        _created!();
    }

    /// <inheritdoc/>
    // orig: InnPCReview_ (pccreate.c): pcDeleteFlag 1 around PCStatusSwitchBox_(&lpc[gConPC], gConPC, gConPC, 2): the inventory first; the portraits and
    // the backdrop loaded again (the host's), the roster counted again (the inn reads it each turn)
    public void Review(int slot, Action done) => OpenSheet(slot, fromInn: true, done);

    /// <inheritdoc/>
    // orig: Deep6Town_ (townhub.c); its portrait's right click and its sheet ball: PCStatusSwitchBox_ over the town's party
    public void MemberSheet(int member) => OpenSheet(member, fromInn: false, () => OpenHub(Town));

    private void CloseSheet()
    {
        _sheet = null;
        var then = _sheetClosed;
        _sheetClosed = null;
        then?.Invoke();
    }

    // the member's sheet over the town's party, at the inventory; the caller's continuation when it closes
    private void OpenSheet(int member, bool fromInn, Action closed)
    {
        if (Party.Records[member] is null)
        {
            closed();
            return;
        }
        var (equipment, inventory) = _content.Items(Random);
        var skills = new ItemSkills(_content.ItemKinds, new NoNotices());
        var items = new SheetItems(_content.ItemKinds, _content.Icons, inventory, equipment, ItemName, ItemUse(equipment, skills.Board), skills);
        var texts = new TownSheetTexts(_content.RenameTitle, _content.DeleteTexts.Bound, _content.DeleteTexts.Question, _content.DeleteTexts.GoldHandedOn) { FullPack = Strings.Text(5062) };
        _sheet = new TownSheet(Party, Roster, items, _content.SheetLayout!, (_content.Index, _content.SpellRows, _content.SpellName), texts, this, fromInn, member,
            SheetBook.Inventory, Sounds, JournalSource.Setup(Files, () => Folder, Strings, slot => Party.Records[slot]?.RosterSlot ?? -1))
        {
            Messages = _content.Messages,
            PanelFont = _content.PanelFont, OriginalLimits = OriginalLimits,
            Rise = (member, creature) => Rise(member, creature, equipment),
        };
        _sheetClosed = closed;
    }

    // an item's name as the record holds it (the instance's own name, InventoryItem +the name)
    private static string ItemName(PartyMember member, int slot) => System.Text.Encoding.Latin1.GetString(member.Items[slot].Name).Split('\0')[0];

    /// <summary>The request open over the town's screens (a <see cref="ButtonRequest"/> or the rename's <see cref="TextRequest"/>), or null.</summary>
    public object? Request => (object?)_nameRequest ?? _request;

    /// <summary>The member's sheet open in the town, or null.</summary>
    public TownSheet? Sheet => _sheet;

    private TownSheet? _sheet;
    private Action? _sheetClosed;
    private TextRequest? _nameRequest;
    private byte[]? _named;
    private Action? _nameDone;

    /// <inheritdoc/>
    // orig: GetPCName_ (pccreate.c); the name edited in the record (14 characters), asked again while empty, then raised (UpperCaseName_)
    public void EditName(PartyMember member, string title, Action done)
    {
        _nameBell = true;
        Sounds.Play(InterfaceSounds.Ready);
        EditText(member.Name, member.NameText, NameLength, title, done);
    }

    // the name window rings its bell each time it opens (the item's name window of the enchanter does not)
    private bool _nameBell;

    private const int NameLength = 14;

    // a name edited in its bytes (a member's, an enchanted item's): asked again while empty, then raised
    private void EditText(byte[] name, string first, int length, string title, Action done)
    {
        (_named, _nameLength, _nameDone) = (name, length, done);
        _nameRequest = new TextRequest(title, first, length, new ClassicRequestLayout(), name, Sounds, _nameBell ? TextRequestForm.Name : TextRequestForm.ItemName);
    }

    private int _nameLength;

    private void Named(TextRequest request)
    {
        var name = _named!;
        if (name[0] == 0)
        {
            if (_nameBell)
            {
                Sounds.Play(InterfaceSounds.Ready);
            }
            _nameRequest = new TextRequest(request.Prompt, "", _nameLength, new ClassicRequestLayout(), name, Sounds, _nameBell ? TextRequestForm.Name : TextRequestForm.ItemName);
            return;
        }
        _nameRequest = null;
        NpcReplyText.UpperCaseName(name);
        _nameDone?.Invoke();
    }


    // ---- the buildings ----

    private BuildingContent? _buildings;
    private TownBuilding? _building;
    private const int WorldStateBytes = 4096;

    /// <summary>The tavern's rules of the last visit, or null.</summary>
    public Tavern? Tavern { get; private set; }

    /// <summary>The building open, or null.</summary>
    public TownBuilding? Building => _building;

    /// <summary>The world states the guildmasters' scripts read and write: the walk's (the party came back from a level), else a new game's (all 0).</summary>
    // STAND-IN(-): a new game's world states before the world: 0 (NewGameWorld's)
    public Core.Events.WorldStates States { get; set; } = new(new byte[WorldStateBytes], 0);

    /// <summary>The buildings' content, read when a building first opens.</summary>
    private BuildingContent Buildings => _buildings ??= BuildingContent.Load(Files, ExeImage.Open(Files.Read(ExeName)), TextReaders.ReadStrings(Files.Read(TextReaders.StringFile)));

    /// <summary>
    /// A viewing aid for a host's pictures (no game logic): a game begins in the village's hub and the roster's first <paramref name="members"/> join the party.
    /// False without a member.
    /// </summary>
    // new: no original counterpart; the SDL host's --menu-pictures
    public bool HubWithMembers(int members)
    {
        RosterRules.ResetToInn(Roster);
        OpenHub(0);
        foreach (var slot in RosterRules.Listed(Roster).Take(members))
        {
            Party.Add(Roster.Read(slot));
        }
        return Party.Count > 0;
    }

    /// <summary>The steered member's sheet opens over the hub (a host's pictures).</summary>
    public void SteeredSheet() => MemberSheet(Party.Steered);

    /// <summary>A building of the town opens by its game state (the main program's state after the hub).</summary>
    public void OpenBuilding(int gameState) => OpenBuilding((GameStage)gameState);

    /// <summary>The shops' lists (<c>gSmitInfo</c>), kept while the game runs.</summary>
    public ShopStock Stock { get; } = new();

    /// <summary>The shipyard's rules of the last visit, or null.</summary>
    public Shipyard? Shipyard { get; private set; }

    /// <summary>
    /// A building of the town opens (the main program's state after the hub: 12 the tavern, 6 the shipyard, 5 the town hall); a building not ported brings the
    /// hub again.
    /// </summary>
    // orig: PlayDeep6_ (deep6.c); its switch over gGameState for the buildings
    public void OpenBuilding(GameStage stage)
    {
        var content = Buildings;
        Sounds.Play(Welcome(stage));
        switch (stage)
        {
            case GameStage.Tavern:
                // orig: Deep6Tavern_ (towntvrn.c); its guildmaster gTavernGM by town
                Tavern = new Tavern(content.TavernBalls, Random);
                Open(content.TavernGuildmasters[Town], Tavern);
                return;
            case GameStage.Shipyard:
                // orig: Deep6Yard_ (townyard.c); its guildmaster gYardGM by town, gYardNum the town; LoadYardInventory_ after GMInitGM_
                Shipyard = new Shipyard(Town, Stock, content.YardStock, ShopFiles, content.YardBalls, Trade(content).Buying);
                if (Open(content.YardGuildmasters[Town], Shipyard))
                {
                    Shipyard.Open();
                }
                return;
            case GameStage.TownHall:
                // orig: Deep6Hall_ (townhall.c); its guildmaster gHallGM by town
                Open(content.HallGuildmasters[Town], new TownHall(Stock, _content.ItemKinds, content.HallBalls));
                return;
            case GameStage.PawnShop or GameStage.Dojo:
                // orig: Deep6Pawn_ (townpawn.c), Deep6BushiDojo_ (towndojo.c); their guildmasters gPawnGM, gDojoGM by town, the stock
                // read after GMInitGM_
                var pawn = stage == GameStage.PawnShop;
                var kind = pawn
                    ? new GuildShopKind(BuildingScreen.PawnShop, BuildingScreen.PawnTrade, Guild(content, Training.Pawn), "D6PAWN", content.PawnStock, content.PawnBalls)
                    : new GuildShopKind(BuildingScreen.Dojo, BuildingScreen.DojoTrade, Guild(content, Training.Dojo), "D6DOJO", content.DojoStock, content.DojoBalls);
                var shop = new GuildShop(kind, Town, Stock, ShopFiles, Trade(content));
                if (Open(pawn ? content.PawnGuildmasters[Town] : content.DojoGuildmasters[Town], shop))
                {
                    shop.Open();
                }
                return;
            case GameStage.MagicShop or GameStage.Armory:
                // orig: Deep6Mage_ (townmage.c), Deep6Smit_ (townsmit.c); their guildmasters gMageGM, gSmitGM by town, the stock read after
                // GMInitGM_
                var mage = stage == GameStage.MagicShop;
                var modeKind = mage
                    ? new ModeShopKind(BuildingScreen.MagicShop, Guild(content, Training.Mage), "D6MAGE", content.MageStock, content.MageBalls.Main,
                        new ShopListKind(BuildingScreen.MageList, [3, 4, 61, 7], content.MageBalls.List, BuildingScreen.MageEnchant, content.MageBalls.Enchant,
                            content.ShopLines.MageTitle))
                    : new ModeShopKind(BuildingScreen.Armory, Guild(content, Training.Smith), ArmoryFile, content.SmitStock, content.SmitBalls.Main,
                        new ShopListKind(BuildingScreen.ArmoryList, [3, 4, 5, 7], content.SmitBalls.List, BuildingScreen.ArmoryList, [], ""));
                var modeShop = new ModeShop(modeKind, Town, Stock, ShopFiles, Trade(content));
                if (Open(mage ? content.MageGuildmasters[Town] : content.SmitGuildmasters[Town], modeShop))
                {
                    modeShop.Open();
                }
                return;
            case GameStage.Temple:
                // orig: Deep6Temple_ (towntmpl.c); its guildmaster gTempleGM by town; no stock file
                var balls = content.TempleBalls;
                var temple = new TempleKind(Guild(content, Training.Temple), balls.Main,
                    new ShopListKind(BuildingScreen.TempleList, [0, 54, 0, 73], balls.List, BuildingScreen.TempleBless, balls.Bless, content.ShopLines.TempleTitle),
                    BuildingScreen.TempleRites, balls.Rites, content.ShopLines.RiteLines, content.ShopLines.Abilities);
                Open(content.TempleGuildmasters[Town], new Temple(temple, Town, Stock, Trade(content), Roster, Random));
                return;
        }
        // the hub's other states (none is a building now): the hub again
        Asked.Add($"stage {stage}");
        OpenHub(Town);
    }

    // the welcome sound of a building by its game state; -1 for a state that is no building
    // orig: InitSmit_ (townsmit.c), InitMage_ (townmage.c), InitTemple_ (towntmpl.c), InitTavern_ (towntvrn.c)
    // orig: InitHall_ (townhall.c), InitDojo_ (towndojo.c), InitPawn_ (townpawn.c), InitYard_ (townyard.c)
    private static int Welcome(GameStage stage) => stage switch
    {
        GameStage.Armory => InterfaceSounds.Smithy,
        GameStage.MagicShop => InterfaceSounds.MagicShop,
        GameStage.Temple => InterfaceSounds.Temple,
        GameStage.Tavern => InterfaceSounds.Tavern,
        GameStage.TownHall => InterfaceSounds.TownHall,
        GameStage.Dojo => InterfaceSounds.Dojo,
        GameStage.PawnShop => InterfaceSounds.PawnShop,
        GameStage.Shipyard => InterfaceSounds.Shipyard,
        _ => -1,
    };

    // a guild's screens and texts by its number: the armory's (0), the magic shop's, the temple's, the pawn shop's, the dojo's (4)
    private static GuildKind Guild(BuildingContent content, int guild)
    {
        BuildingScreen[] screens = guild switch
        {
            Training.Smith => [BuildingScreen.ArmoryGuild, BuildingScreen.ArmorySpecials, BuildingScreen.ArmoryRoles, BuildingScreen.ArmoryTraining],
            Training.Mage => [BuildingScreen.MageGuild, BuildingScreen.MageSpecials, BuildingScreen.MageRoles, BuildingScreen.MageTraining],
            Training.Temple => [BuildingScreen.TempleGuild, BuildingScreen.TempleSpecials, BuildingScreen.TempleRoles, BuildingScreen.TempleTraining],
            Training.Pawn => [BuildingScreen.PawnGuild, BuildingScreen.PawnSpecials, BuildingScreen.PawnRoles, BuildingScreen.PawnTraining],
            _ => [BuildingScreen.DojoGuild, BuildingScreen.DojoSpecials, BuildingScreen.DojoRoles, BuildingScreen.DojoTraining],
        };
        return new GuildKind(guild, screens[0], screens[1], screens[2], screens[3], content.GuildBalls[guild]);
    }

    /// <summary>The open building's shop rules (its prices, use rules, guilds), null before a shop opens: its screens' lines read them.</summary>
    public ShopTrade? OpenTrade { get; private set; }

    // the shops' shared rules: the prices, the buying, the guilds' specials and their joining over the building's party (the guildmaster answers)
    private ShopTrade Trade(BuildingContent content)
    {
        var (equipment, _) = _content.Items(Random);
        var prices = new ShopPrices(_content.ItemKinds, content.ArmourShares);
        return OpenTrade = new ShopTrade(prices, new ShopBuying(prices, equipment, _content.ItemKinds), _content.ItemKinds, equipment, content.GuildSpecials,
            b => new Training(b.Party.Records, _content.Characters, b.Inventory, _content.Levels(Random), new GuildAnswers(b)))
        {
            Enchanting = new Enchanting(_content.ItemKinds, _content.Levels(Random), content.ArmourShares),
        };
    }

    // orig: PlayDeep6_ (deep6.c); SaveLocalParty_ after each building: C# TownReturn.SaveLocalParty; Deep6Yard_'s SaveYardInventory_
    // orig: DoneGM_, GMDoneGM_ (guild.c); leaving releases this visit's dialogue, queued replies, script and journal (Talk.Close)
    private void LeaveBuilding()
    {
        Asked.AddRange(_building!.Asked);
        // the stock files are written at the exit (SaveYardInventory_, SavePawnInventory_, SaveDojoInventory_)
        (_building.Rules as Shipyard)?.Close();
        (_building.Rules as GuildShop)?.Close();
        (_building.Rules as ModeShop)?.Close();
        _building.Talk.Close();
        _building = null;
        Journals.Close(Party);
        TownReturn.SaveLocalParty(Roster, Party);
        SaveGuild();
        OpenHub(Town);
    }

    /// <inheritdoc/>
    void ITownBuildingSeams.Review(int member, Action closed) => OpenSheet(member, fromInn: false, closed);

    /// <inheritdoc/>
    // orig: GetEnchantItemName_ (townmage.c): the item's name offered first (20 characters); asked again while empty; then raised
    void ITownBuildingSeams.NameItem(Core.Fight.InventoryItem item, string title, Action closed)
    {
        _nameBell = false;
        EditText(item.Name, System.Text.Encoding.Latin1.GetString(item.Name).Split('\0')[0], ItemNameLength, title, closed);
    }

    private const int ItemNameLength = 20;
    /// <inheritdoc/>
    public void Ask(string text, bool question, Action<int> answered)
    {
        _request = new ButtonRequest(text, new ClassicRequestLayout(), Sounds, warning: !question);
        _answered = answered;
    }

    /// <inheritdoc/>
    /// <remarks>The working files and the roster become the adventure's archive's (<see cref="WorkingFiles.Revert"/>); the inn then clears the roster's values.</remarks>
    // orig: Deep6TownInn_ (pccreate.c): RestoreArchive_ (segwrite.c) of D6ARCHIV.DAT
    public void Revert()
    {
        if (Folder.Revert() is { } roster)
        {
            Roster.Restore(roster);
            RestoreGuild();
        }
    }
}
