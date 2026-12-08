using WW.Content.Saves;
using WW.Content.Scenes;
using WW.Core;
using WW.Core.PartyMovement;
using WW.Core.Screens;
using WW.Core.Composition;
using WW.Core.Sound;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

/// <summary>
/// The game a host runs for the visible walk: a world started from a save, one movement-loop turn per frame. It takes the frame time and the held keys from <see cref="FrameInput"/> and leaves a
/// deterministic hash of the world's state in the output: the same input gives the same frames on any host. Not claimed to match the original: the project's design notes.
/// </summary>
// orig: MovementLoop_ (d6spoke.c); new: its shape, one loop body per frame, with the seams of the world frame listed in visible-walk.md
public sealed partial class WalkGame
{
    private const byte WalkCursor = 1;

    private WalkWorld _world;
    private HashSet<int> _deadAtStart;
    private WalkScene _scene;
    private StartingGame _start;
    private WalkStart _walkStart;
    private TownScreen? _town;
    private TownView? _townView;
    private const int SpellNames = 9000;                // LoadStrings_: string 9000 + id - 1 names a spell
    private uint _clockMs;
    // the segment the level was last loaded from, and the one written when the party left it for the town (null while none is waiting)
    private LevelSegment? _levelSegment;
    private LevelSegment? _written;

    /// <summary>A game over a loaded start.</summary>
    public WalkGame(WalkStart start)
    {
        _start = start.Game;
        _walkStart = start;
        UseWorld(Built(new WalkWorld(start.Game, start.Level), start), start);
        _levelSegment = start.Save?.Segment;
    }

    // the world just built is the one played and shown: the interface and the sheet made again over it, the creatures dead at its start, its scene
    [System.Diagnostics.CodeAnalysis.MemberNotNull(nameof(_world), nameof(_deadAtStart), nameof(_scene))]
    private void UseWorld(WalkWorld world, WalkStart start)
    {
        _world = world;
        _interface = null;
        _sheet = null;
        _deadAtStart = [.. Enumerable.Range(0, world.Creatures.Count).Where(s => world.Creatures[s].DeathState != 0)];
        _scene = new WalkScene(world, start);
    }

    /// <summary>
    /// A new game's walk, the party entering at a town gate's entry as from the town (<see cref="NewGameWorld"/>); a member without room is noted in
    /// <see cref="TownAsked"/>, as the walk's own entry from the town notes it.
    /// </summary>
    // orig: Deep6Spoke_ (d6spoke.c); its entry branch, as EnterWorld plays it
    public WalkGame(WalkStart start, EntryPlace entry, TownGame? home = null) : this(start)
    {
        _home = home;
        ShareTheTownsMessages();
        if (!_world.EnterFromTown(entry))
        {
            TownAsked.Add("no room for the party at the entry");
        }
        UseWorld(_world, start);
    }

    /// <summary>The model files by id, for a renderer.</summary>
    public IReadOnlyList<string> ModelNames => _scene.ModelNames;

    /// <summary>The buildings by id, for a renderer.</summary>
    public IReadOnlyList<string> BspNames => _scene.BspNames;

    /// <summary>The scene builder, for a host that reports where the walk ended.</summary>
    public WalkScene Scene => _scene;

    /// <summary>The level's switches that are on, by number: a host's report of what a walk did.</summary>
    public IReadOnlyList<int> SwitchesOn => _world.Events is { } events ? [.. Enumerable.Range(1, events.World.Switches.Length - 1).Where(n => events.World.Switches[n].On != 0)] : [];

    /// <summary>What the fight did, in one line: the fight's lines, each member's hit points, the creatures that died.</summary>
    public string FightSummary
    {
        get
        {
            var members = string.Join(",", _world.World.Party.Select(m => $"{m}:{_world.Creatures[m].HitPoints}"));
            var dead = Enumerable.Range(Core.Characters.Party.Size, Math.Max(0, _world.Creatures.Count - Core.Characters.Party.Size))
                .Where(s => _world.Creatures[s].DeathState != 0 && !_deadAtStart.Contains(s));
            var sent = _world.Messages?.Sent.Count ?? 0;
            return $"fight lines {_world.Log.Reports.Count}; message lines {sent}; members' hit points {members}; creatures fallen {string.Join(",", dead)}";
        }
    }

    /// <summary>STAND-IN(-): wear a bow and its arrows without the inventory screen. Returns false when the item kinds lack a pair.</summary>
    public bool ArmWithBow(int arrows) => _world.Inventory.ArmWithBow(_world.Steered, arrows).Bow > 0;

    /// <summary>
    /// The steered member readies a spell (the spells ready mode, gPCReadyMode 0x10, with the spell table's row as its data; STAND-IN(-): the spell book);
    /// a click on a creature then casts it. False for a row outside the table.
    /// </summary>
    public bool ReadySpell(int row)
    {
        if (row < 0 || row >= _start.Spells.Count)
        {
            return false;
        }
        _world.ReadyModes[_world.Steered] = WalkClicks.SpellReadyMode;
        _world.ReadyData[_world.Steered] = row;
        return true;
    }

    /// <summary>
    /// Effects the host starts at frames (<c>--effect KIND@FRAME[:SPELL]</c>): at each frame the steered member starts that kind at the nearest live creature
    /// (<see cref="WalkWorld.StartEffectAtNearest"/>; STAND-IN(-): a creature's cast of chain lightning, and for what makes bubbles and plasma).
    /// </summary>
    public IReadOnlyList<(uint Frame, int Kind, int Spell)> EffectsAt { get; init; } = [];

    /// <summary>What happened to the items in the world, in one line: the items made and still there, the missiles launched, the traps opened, the steered pack.</summary>
    public string ItemSummary
    {
        get
        {
            var made = _world.ItemObjects.Made.ToArray();
            var open = _world.Items.Traps.Count(t => t.State == Core.Items.Trap.Open);
            var pack = _world.Inventory.Members[_world.Steered] is { } m ? string.Join(",", m.Items.Where(i => i.Id != 0).Select(i => $"{i.Id}x{i.Charges}")) : "";
            return $"items made and lying: {made.Length} ({string.Join(" ", made.Select(i => $"{i.Kind}@{i.Slot}/pick {_scene.MadeItemPick(i.Slot)}"))}); on the world list: {_world.Items.World.List.Count(s => s >= 0)}; " +
                $"traps open {open} of {_world.Items.Traps.Count}; steered pack {pack}\n" +
                $"spell effects made {_world.Effects.Made}, live {Enumerable.Range(0, WW.Core.SpellAnimation.EffectTable.Slots).Count(s => _world.Effects.Table[s] is not null)}; spells landed {_world.Effects.Seams.Landed}; " +
                $"bubble sets made {_world.Effects.Seams.BubbleSetsMade}, plasma bitmaps made {_world.Effects.Seams.PlasmasMade}, chain lightning started {_world.Effects.Seams.ChainsStarted}";
        }
    }

    /// <summary>What the NPCs did, in one line: the NPCs that run a script (slot:number), the lines they said, the answers waiting, the scripts stopped.</summary>
    public string NpcSummary
    {
        get
        {
            var npcs = _world.Npcs;
            var active = string.Join(",", npcs.Active.Select(s => $"{s}:{_world.Creatures[s].Species}"));
            return $"NPCs with a script {npcs.Active.Count} ({active}); NPC scripts read {_start.NpcScripts.Count(s => s.Code.Length > 0)}, guildmasters' {_start.GuildScripts.Count(s => s.Code.Length > 0)}; " +
                $"lines said {npcs.Said}; answers waiting {npcs.Replies?.Answers.Count ?? 0}; trades {npcs.Trades}; messages queued {npcs.Messages.Queue.Count}; scripts stopped {npcs.Faults.Count}{string.Concat(npcs.Faults.Select(f => $" [{f.Npc}: {f.Fault}]"))}";
        }
    }

    /// <summary>
    /// The replay's pick: the object under the cursor by frame number, as the original's picture had it, in place of the host's pick.
    /// A RECORDED SEAM: the product's own picture is not the original's; null in a game.
    /// </summary>
    public Func<uint, uint>? RecordedPick { get; init; }

    /// <summary>The world, for tests that read what a walk did.</summary>
    public WalkWorld World => _world;

    /// <summary>The game's start (its texts, item kinds and spells), read by the screens' values for the drawing.</summary>
    public StartingGame Start => _start;

    /// <summary>The save the walk started from (its members' whole records: the sheet's header reads what the walk's records leave out), or null.</summary>
    public Content.Saves.SaveGame? StartSave => _walkStart.Save;

    /// <summary>
    /// The original's options a host's settings chose (<see cref="RuleOptions"/>), set on the world now and on every world built after (a load, a level
    /// entered from a town); null keeps the world's own values, as a replay and a scripted run do.
    /// </summary>
    // new: the host's settings to the world; the rules read them as the original's options screen sets them
    public RuleOptions? Options
    {
        get => _options;
        set => UseOptions(value);
    }

    private RuleOptions? _options;

    // a world built with the chosen options set on it, and the host's mouse motion as its platform's (a replay hooks its own after)
    private WalkWorld Optioned(WalkWorld world)
    {
        world.MouseMotion = TakeHostMotion;
        if (_options is { } options)
        {
            world.UseOptions(options);
        }
        return world;
    }

    /// <summary>The game's main: runs until the host asks to close.</summary>
    public void Main(FrameInput first, IFrameExchange exchange)
    {
        var input = first;
        while (true)
        {
            if (((WalkButtons)input.PressedButtons).HasFlag(WalkButtons.CloseWindow))
            {
                return;
            }
            var output = Frame(input);
            input = exchange.Exchange(output);
        }
    }

    /// <summary>The town's hub while the party is in town, null in the world.</summary>
    public TownScreen? Town => _town;

    /// <summary>Called when the party enters the world again from the town: the world is a new object (a replay hooks it again); null in a game.</summary>
    // new: an observer, no work of the original's
    public Action<WalkWorld>? WorldEntered { get; set; }

    /// <summary>
    /// Leaves the town's hub without playing it: the world goes on as it stood. A replay's seam for a session without a screen trace (the screen is then a pause,
    /// ); a game never calls it.
    /// </summary>
    // new: a replay seam, no work of the original's
    public void SkipTown() => _town = null;

    /// <summary>What the town visits asked for that it does not have (a building's screen, another level), by name.</summary>
    public List<string> TownAsked { get; } = [];

    /// <summary>The sound cues of the world and of the screens the walk shows; taken into each frame's output.</summary>
    public SoundCues Sounds { get; } = new();

    private readonly SoundFrameBuffer _soundFrame = new();

    /// <summary>One frame, on the caller's stack: what a test uses without a thread. Its sound requests are the cues made during it (the home town's too).</summary>
    public FrameOutput Frame(FrameInput input)
    {
        FrameOutput output = default;
        WithMusic(input.ElapsedMilliseconds, () => output = FrameOf(input), outside: true);
        Array.ForEach(_world.SoundCues.Take(), Sounds.Add);
        Array.ForEach(_home?.Sounds.Take() ?? [], Sounds.Add);
        LastSounds = Sounds.Take();
        LastMusic = Music.Take();
        return output with { Sounds = _soundFrame.Frame(LastSounds), Music = LastMusic };
    }

    /// <summary>The sound cues of the last frame (a replay compares them with the original's sound trace).</summary>
    public SoundCue[] LastSounds { get; private set; } = [];

    // the frame of the screen or world in front
    private FrameOutput FrameOf(FrameInput input)
    {
        ScreenLoopKeys(input.Commands);
        // the save/load screen and a yes/no question are modal over the world and the hub
        if (_saveLoad is { } screen)
        {
            return SaveLoadFrame(screen, input);
        }
        if (_question is { } question)
        {
            return QuestionFrame(question, input);
        }
        if (_home is { } home && _atHome)
        {
            return HomeFrame(home, input);
        }
        if (_town is { } town)
        {
            return TownFrame(town, input);
        }
        if (_sheet is { } sheet)
        {
            return sheet.Rising is { } rise ? RisingFrame(sheet, rise, input) : SheetFrame(sheet, input);
        }
        AttachMap();
        var output = _loadWaits ? new FrameOutput(input.FrameNumber, 0, WalkCursor, _scene.Build(_clockMs)) : WorldFrame(input);
        // an event asked to leave the level for a town (ENTERTOWN): the next frame is the hub's first turn
        if (_world.Events?.DeedState is { GameState: Core.Events.EventDeedState.LeaveLevelState } deed)
        {
            if (_home is not null)
            {
                ReturnHome(deed.TownNumber, TownReturn.EnterTownState);
                deed.GameState = (int)GameStage.TownHub;
            }
            else if (_walkStart.Town is { } content)
            {
                PutMapAway();
                EnterTown(content, deed);
            }
        }
        return ChangeSegmentIfAsked(output);
    }

    // the town between adventures, for a walk that came from it (a new game's) or a game loaded with the town's records; null for a replay's walk
    // from a save (the hub's stand-in party, below)
    private readonly TownGame? _home;
    private bool _atHome;
    // the working files of a walk without its town (a replay's walk from a save): the loaded save's, made when first asked
    private WorkingFiles? _ownFolder;

    /// <summary>
    /// The game's working files (the levels the party left as their written segments, the world data, the adventure's archive): the town's,
    /// else the loaded save's.
    /// </summary>
    public WorkingFiles Folder => _home?.Folder ?? (_ownFolder ??= _walkStart.SaveBytes.Length > 0 ? WorkingFiles.FromSave(_walkStart.SaveBytes.ToArray()) : WorkingFiles.Empty);

    /// <summary>
    /// The town the walk goes back to: a new game's, or the town of a game loaded from a save (its roster the save's archive's, as
    /// <c>RestoreCurrentGame_</c> restores <c>ROSTER.DAT</c>); null for a replay's walk, whose hub has the walk's party as a stand-in.
    /// </summary>
    public TownGame? Home
    {
        get => _home;
        init
        {
            _home = value;
            ShareTheTownsMessages();
            if (value is not null && _walkStart.SaveBytes.Length > 0)
            {
                RestoreHome(value, _walkStart.SaveBytes.ToArray());
            }
        }
    }

    // the segment a level is entered from: the working files' (where the party left it, else the loaded save's), else none (the level's starting segment)
    private LevelSegment? SegmentOf(int spoke) => Folder.Segment(spoke) is { } bytes ? SegmentReader.Parse(bytes) : null;

    /// <summary>The party is in the town (<see cref="Home"/>) between adventures.</summary>
    public bool AtHome => _atHome;

    /// <summary>The party's whole records as the walk holds them now, in the party's order (what <c>ReturnParty_</c> writes to the roster).</summary>
    public IReadOnlyList<byte[]> PartyRecords() => WalkSave.PartyRecords(_world, _walkStart.Save!);

    // the level is left for a town: its segment written and kept for the way back in (the original's D6SEGnn.GAM in its folder), the party's records to the
    // roster and the town's party, the town's screens open
    // orig: ReturnToTown_ (d6spoke.c): PCMonsterRemove_ for the living members, SegWrite_Segment_, SaveWorldGameData_, ReturnParty_, UnloadSpokeSegment_
    // C#: LevelArchive and SegmentWriter for the segment (as EnterTown below); TownGame.Return for ReturnParty_
    private void ReturnHome(int town, int state)
    {
        PutAway(leaving: true);
        if (_levelSegment is { } loaded)
        {
            Folder.WriteSegment(_start.Spoke, SegmentWriter.Write(LevelArchive.Segment(_world, loaded)));
        }
        // SaveWorldGameData_: the clock, the NPCs' status and mind bits, the world states and the portals to D6WORLD.DAT
        Folder.WriteWorld(_world);
        var records = PartyRecords();
        _home!.Return(records, town, state, _world.RandomSeed);
        _atHome = true;
        _interface = null;
        _sheet = null;
    }

    // one turn of the town's screens; a gate into a level the walk can enter takes the party there
    // orig: PlayDeep6_ (deep6.c); its loop while gGameState is a town's, its case 4: PlayLocalParty_, SetSpokeEntry_, Deep6Spoke_
    // the world runs behind a screen: not while the party is in a town
    private bool InWorld => _town is null && !_atHome;

    // the party enters a level from the town: the level from the segment it was left in (else its starting segment), the members from the town's records, the
    // world states and the clock carried, the generator the town's
    // orig: Deep6Spoke_, LoadSpokeSegment_ (d6spoke.c); D6SEGnn.GAM, written when the level was left or the game folder's; then EnterWorld's
    // set-up (WalkWorld.EnterFromTown)
    private void LeaveHome(TownGame home, int spoke, EntryPlace entry)
    {
        var before = _world;
        // the clock, the world states and the NPCs' mind bits and status as the working files' world data has them (Deep6Spoke_'s LoadWorldGameData_)
        var placed = NewGameWorld.Start(home.Files, home.Party, home.Roster, spoke, Folder.WorldClock, home.Random.Seed, SegmentOf(spoke), Folder.WorldStates,
            Folder.MindBits, Folder.Portals, Folder.NpcStatus);
        home.Leave();
        _atHome = false;
        _walkStart = placed;
        _start = placed.Game;
        _levelSegment = placed.Save?.Segment;
        var world = Built(NewWorld(placed.Game with { FollowsAnotherWorld = true }, placed.Level), placed);
        if (!world.EnterFromTown(entry))
        {
            TownAsked.Add("no room for the party at the entry");
        }
        world.KeepAcrossTheLoad(before);
        UseWorld(world, placed);
        WorldEntered?.Invoke(_world);
    }

    /// <summary>Puts the party in the hub of a town (0 to 2) as if it had come through the town's gate: a viewing aid for a host, not game logic. False without the town's files.</summary>
    // new: no original counterpart; the --town option of the SDL host
    public bool VisitTown(int town)
    {
        if (_walkStart.Town is not { } content || (uint)town >= TownHub.Towns)
        {
            return false;
        }
        _townView ??= new TownView(content.Tables.StartFrame);
        _town = Hub(content, town);
        return true;
    }

    // the level is left for the town's hub: its state is written as the level's segment, which the way back in reads
    // orig: ReturnToTown_ (d6spoke.c), SaveWorldGameData_ (segwrite.c)
    // orig: PlayDeep6_ (deep6.c): the world's loop ends and the main program runs Deep6Town_ (townhub.c)
    // C#: SegWrite_Segment_ through LevelArchive and SegmentWriter, read back by SegmentReader as the original reads its file; the world states and the clock are
    // carried as SaveWorldGameData_ writes them; the NPCs' status and memory bits are not in the walk's save: not carried
    // STAND-IN(ReturnParty_): the party is not moved to the town's roster (ReturnParty_): the hub reads the walk's party
    private void EnterTown(TownContent content, Core.Events.EventDeedState deed)
    {
        if (_levelSegment is { } loaded)
        {
            _written = SegmentReader.Parse(SegmentWriter.Write(LevelArchive.Segment(_world, loaded)));
        }
        deed.GameState = (int)GameStage.TownHub;
        _townView ??= new TownView(content.Tables.StartFrame);
        _homeTown = deed.TownNumber;
        _town = Hub(content, deed.TownNumber);
    }

    // one turn of the hub; when it ends, the stage it chose
    // orig: PlayDeep6_ (deep6.c); its loop by gGameState after Deep6Town_ (townhub.c) returns
    private FrameOutput TownFrame(TownScreen town, FrameInput input)
    {
        town.Turn(input);
        var hub = town.Hub;
        var h = new Fnv1a64();
        h.Add(input.FrameNumber);
        h.Add((uint)hub.Town);
        h.Add((uint)hub.View.Frame);
        h.Add((uint)hub.Stage);
        h.Add((uint)hub.Selected);
        h.Add((uint)hub.PointerKind);
        h.Add((uint)hub.Redraws);
        var output = new FrameOutput(input.FrameNumber, h.Value, WalkCursor, default) { Screen = town.Frame() };
        if (hub.Stage == GameStage.TownHub)
        {
            return output;
        }
        TownAsked.AddRange(town.Asked);
        var content = _walkStart.Town!;
        var (spoke, entry) = TownGates.Leads(hub.Town, hub.SpokeEntry, _start.Spoke);
        if (hub.Stage == GameStage.World && spoke == _start.Spoke)
        {
            _town = null;
            EnterWorld(TownGates.Place(spoke, entry, default));
            return output;
        }
        if (hub.Stage == GameStage.LoadGame)
        {
            // the load screen over the hub; a game resumed is loaded, else the hub again
            // orig: PlayDeep6_ (deep6.c); its case 9: SaveRestore_Display_ in the restore mode, then Deep6Spoke_(gSaveName) when it gave back 0
            OpenSaveLoad(restore: true, s =>
            {
                if (s.Result == 0 && s.Chosen >= 0 && SaveFolder?.Read(s.Chosen) is { } bytes)
                {
                    _town = null;
                    LoadSaved(bytes);
                    return;
                }
                _town = Hub(content, hub.Town);
            });
            return output;
        }
        // STAND-IN(-): a building's screen, the load screen, the main menu and another level are not ported: the main program comes back to the hub at once. Only a walk
        // without its town (a replay's, a debug host's --walk) has this hub; a game's crosses to any level by HomeFrame and LeaveHome (TownGateCrossingTests)
        TownAsked.Add(hub.Stage == GameStage.World ? $"level {spoke}, entry {entry}" : $"stage {hub.Stage}");
        _town = Hub(content, hub.Town);
        return output;
    }

    // the party enters the level by an entry
    // orig: PlayLocalParty_, SetSpokeEntry_ (deep6.c), Deep6Spoke_, InitSpoke_, GetEntryPosition_
    // Where the town was entered from this level (its segment written): the level is loaded again from that segment and the save's other files, as the original
    // reads D6SEGnn.GAM, and the party enters fresh at the entry (WalkWorld.EnterFromTown). Carried: the generator, the clock's seconds (its remainder starts at 0,
    // as SetWorldTime_ leaves it), the encounters' timer, the mana fractions and the body's inertia. InitSpoke_ sets every ready mode to 21 and clears the views' turns.
    // STAND-IN(-): where no segment was written (a host's --town): the level is started afresh from the walk's start with every member at the entry's place.
    private void EnterWorld(EntryPlace entry)
    {
        var before = _world;
        var placed = _written is { } segment && _walkStart.Save is { } save && _walkStart.Reload is { } reload
            ? FromTown(reload, save, segment, before)
            : LevelLoader.Placed(_walkStart, [entry.X, entry.Y, entry.Z, entry.Direction]);
        _levelSegment = placed.Save?.Segment ?? _levelSegment;
        var world = Built(NewWorld(placed.Game with { RandomSeed = before.RandomSeed, FollowsAnotherWorld = true }, placed.Level), placed);
        if (_written is not null && !world.EnterFromTown(entry))
        {
            // C: D6Err_ "Unable to assign party camera": the original stops; the walk goes on with the party where it was made
            TownAsked.Add("no room for the party at the entry");
        }
        _written = null;
        world.Simulation.Clock.SetSeconds(before.Simulation.Clock.Seconds);
        world.KeepAcrossTheLoad(before);
        UseWorld(world, placed);
        WorldEntered?.Invoke(_world);
    }

    // the level read back from its written segment, the party fresh (PCMonsterEntry_'s creatures, set down by WalkWorld.EnterFromTown)
    // orig: Deep6Spoke_ (d6spoke.c); InitSpoke_ (d6spoke.c): SetPCReadyMode_ (21) for each member, PCCamRotation cleared, gPCCamFlag 0;
    // gPCaop and gCamMan the first member (gPCidx)
    private static WalkStart FromTown(Func<SaveGame, WalkStart> reload, SaveGame save, LevelSegment segment, WalkWorld before)
    {
        const int TalkReadyMode = 21;
        var first = save.PartySlots[0];
        var again = reload(save with
        {
            Segment = segment,
            WorldStates = before.Events?.World.States.All ?? save.WorldStates,
            FountainTimers = before.Fountains.Count > 0 ? [.. before.Fountains.SelectMany(f => f.Timer)] : save.FountainTimers,
            WorldClockSeconds = before.Simulation.Clock.Seconds,
            Steered = first, CameraMan = first,
            CameraRotation = new Vec3[save.CameraRotation.Count],
            OwnCamera = false,
            ReadyModes = [.. Enumerable.Repeat(TalkReadyMode, save.ReadyModes.Count)],
            ReadyData = new int[save.ReadyData.Count],
        });
        return again with { Game = again.Game with { Members = [.. again.Game.Members.Select(m => m.FromTown())], RestoredFromSave = false } };
    }

    // the host's mouse motion of the frame, answered once: the platform's count is emptied by its read (GetMouseDelta_), so a second read in the same frame has none
    private (int X, int Y) _hostMotion;

    private (int X, int Y) TakeHostMotion()
    {
        var motion = _hostMotion;
        _hostMotion = default;
        return motion;
    }

    // one frame of the world
    private FrameOutput WorldFrame(FrameInput input)
    {
        _clockMs += input.ElapsedMilliseconds;
        _hostMotion = (input.MouseMoveX, input.MouseMoveY);
        var buttons = (WalkButtons)input.PressedButtons;
        // gTargetId: what the host's last picture had under the cursor; in a replay, what the original's picture had (a recorded seam)
        var target = RecordedPick is { } recorded ? recorded(input.FrameNumber) : _scene.TagOf(input.PickedObjectId);
        _pointerTarget = target;                   // the pointer's picture is chosen by it (drawing only)
        // the Ctrl keys' override, held: the message pump's key events set and clear it (Cmd_SafeModeOverride_, Cmd_NoSafeModeOverride_)
        _world.Controls.SafeModeOverride = input.SafeModeOverride;
        if (Interface.Screen.Arrows.Tilting is not null)
        {
            // the tilt slider's loop runs in place of the world loop's turn while its button is held (ScrollCamUD_)
            Interface.TiltTurn(PointerOf(input, buttons), (int)input.ElapsedMilliseconds);
        }
        else
        {
            WorldLoopTurn(input, buttons, target);
        }
        // the party's end: Deep6Spoke_ checks it after each pass of the world loop, a loop the pass entered after each of its own (CheckTerminateGameLoop_)
        if (_world.CheckPartyWipe((int)input.ElapsedMilliseconds))
        {
            WipedOut();
        }
        foreach (var (_, kind, spell) in EffectsAt.Where(e => e.Frame == input.FrameNumber))
        {
            _world.StartEffectAtNearest(kind, spell);
        }
        var overlay = Overlay();
        var hash = Hash(input, overlay);
        LastOverlay = overlay;
        return new FrameOutput(input.FrameNumber, hash, WalkCursor, _scene.Build(_clockMs));
    }

    // the name of the item the member readied (the use-item ready mode's slot), or empty; the kind's name, as the save's own item names are not read
    private string ReadiedItem(int slot)
    {
        if (_world.ReadyModes[slot] == WalkClicks.SpellReadyMode)
        {
            // the readied spell (gPCReadyData is its table row; its name is string 9000 + id - 1, as LoadStrings_ fills gSpellData)
            var row = _world.ReadyData[slot];
            return row >= 0 && row < _start.Spells.Count && _start.Texts is { } texts ? $"spell {texts.Strings.Text(SpellNames + _start.Spells[row].Id - 1)}" : $"spell row {row}";
        }
        if (_world.ReadyModes[slot] is not (ModeBalls.UseMode or ModeBalls.UseAllMode) || _world.Inventory.Members[slot] is not { } member
            || (uint)_world.ReadyData[slot] >= (uint)member.Items.Length)
        {
            return string.Empty;
        }
        var kind = member.Items[_world.ReadyData[slot]].Id;
        return _start.Texts?.KindNames is { } names && kind < names.Count ? names[kind] : $"item {kind}";
    }

    /// <summary>The last frame's overlay: a host reads it after the frame, while the game waits for the next input.</summary>
    public WalkOverlay LastOverlay { get; private set; } = WalkOverlay.Empty;

    /// <summary>What the host draws over the scene: the dialog window's shown lines and each member's hit points, read from the C# state.</summary>
    // new: the values of the original's dialog window, portraits and interface, for the host's skin
    public WalkOverlay Overlay()
    {
        var names = _start.Texts?.MemberNames;
        var members = _world.World.Party.Select(slot =>
        {
            var c = _world.Creatures[slot];
            var name = names is not null && slot < names.Count && names[slot] is { } n ? n : $"member {slot}";
            var record = _world.Inventory.Members[slot];
            var panel = new MemberPanel(name, c.HitPoints, c.MaxHitPoints, _world.ReadyModes[slot] == WalkClicks.FightReadyMode, slot == _world.Steered, ReadiedItem(slot))
            {
                Portrait = record?.Portrait ?? -1, Mana = record is null ? 0 : Enumerable.Range(0, record.Mana.Length).Sum(s => (int)record.Mana[s]),
                MaxMana = record?.MaxMana.Sum(m => m) ?? 0,
            };
            return Values.Member(panel with { Slot = slot }, slot, _clockMs);         // the panel's values (drawing only, not hashed)
        }).ToArray();
        var (_, choices) = _world.Npcs.Choices();
        // the elements carry their command's name and argument and the selected ball, for the host's skin
        var (selected, steered, rows) = (Interface.Screen.SelectedBall, Interface.Screen.Steered, Interface.Screen.DialogSize switch { 2 => 6, 1 => 10, _ => 4 });
        return new WalkOverlay(_world.Messages?.Window(Interface.Screen.Drag.FirstLine, rows) ?? [], members, choices.Count > 0 ? choices : null) {
            LineParts = _world.Messages?.WindowParts(Interface.Screen.Drag.FirstLine, rows) ?? [],
            Messages = _world.Messages?.WindowMessages(Interface.Screen.Drag.FirstLine, rows) ?? [],
            Interface = [.. Interface.Screen.Layout.Elements.Select(e => new OverlayElement(e.Area.Left, e.Area.Top, e.Area.Right, e.Area.Bottom, e.Text, e.Pressed)
            {
                Command = e.Command == 0 ? "Text" : ((WorldCommand)e.Command).ToString(), Argument = e.Argument, Kind = e.Kind.ToString(),
                Selected = e.Command == (int)WorldCommand.Mode && e.Argument == selected,
                // the special ball shows the steered member's own operation (SetSpecOpIcon_: gSpecOpBall[gPCSpecOpMode])
                Variant = e.Command == (int)WorldCommand.Mode && e.Argument == SpecialBall ? Interface.Modes.SpecialOperation[steered] : e.Variant,
            })], Pointer = WorldPointer().ToString(), Values = Values.Parchment(steered, Interface.Screen.OffView ? 0 : _pointerTarget, Interface.Screen.Trap, RosterTag()),
            DialogWindow = Interface.Screen.DialogSize };
    }

    // the mode ball of the special operation; the values the panels show, kept for the damage numbers (a load makes the world anew: so are they)
    private const int SpecialBall = 6;
    private WorldValues? _values;
    private WalkWorld? _valuesWorld;

    private WorldValues Values
    {
        get
        {
            if (_values is null || _valuesWorld != _world)
            {
                (_values, _valuesWorld) = (new WorldValues(_world, _start, m => Interface.Modes.SpecialOperation[m]) { Map = (_walkStart.MapFile, _walkStart.MapPictures), Rising = m => _sheet?.Rising is { } r && r.Member == m ? r.Record : null }, _world);
            }
            return _values;
        }
    }

    // the frame's target, for the pointer's picture; the pointer as DrawTargetName_ chooses it (MovementLoop_ clears the target outside the view)
    private uint _pointerTarget;

    // the pointer of the turn: the cursor and the buttons the host reports; the use button is a left click
    private static ScreenPointer PointerOf(FrameInput input, WalkButtons buttons)
    {
        var pressed = (ScreenButtons)(byte)input.Pointer;
        if (buttons.HasFlag(WalkButtons.Use))
        {
            pressed |= ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;
        }
        return new ScreenPointer(input.MouseX, input.MouseY, pressed);
    }

    /// <summary>The world screen's interface: the party panel, the options bar, the mode balls and the dialog window's buttons.</summary>
    public WalkInterface Interface => _interface ??= Interfaced(new WalkInterface(_world, _start, new ClassicWorldLayout(_start.Texts?.PanelFont ?? WW.Core.Text.FontMetrics.None, _start.Texts?.NewWordFont))
    {
        SheetOpened = OpenSheet, Options = new GameOptions(this),
    });

    // the world's mouse look stops on the interface's fields (ProcessMouseIO_'s one field loop)
    private WalkInterface Interfaced(WalkInterface ui)
    {
        _world.InterfaceFieldAt = (x, y) => ui.Screen.Layout.FieldAt(x, y);
        ui.PointerFacts = new WalkPointerFacts(_world, _start.Spells, ui.Modes);
        return ui;
    }

    // ---- the save/load screen, the questions, the load of a save ----

    /// <summary>The player's saved games (the host's); null: the save screen's slots are empty and a save fails.</summary>
    public ISaveFolder? SaveFolder { get; set; }

    /// <summary>The save/load screen while it is open, else null.</summary>
    public SaveLoadScreen? SaveLoad => _saveLoad;

    /// <summary>The yes/no question while it is open over the world, else null.</summary>
    public ButtonRequest? Question => _question;

    /// <summary>Called when a save's game is loaded through the load screen: the world is a new object (a replay hooks it again); null in a game.</summary>
    // new: an observer, no work of the original's
    public Action<WalkWorld>? GameLoaded { get; set; }

    // the town a walk without its town leaves to when it ends in the world (gTownNumber): the last town entered, the first at the start; a game's is its town's
    private int _homeTown;
    private SaveLoadScreen? _saveLoad;
    private Action<SaveLoadScreen>? _saveLoadClosed;
    private ButtonRequest? _question;
    private Action<int>? _answered;
    private readonly SaveLoadState _saveState = new();
    private readonly ScreenFrameBuffer _requestFrame = new();

    private SaveLoadTexts Texts => _start.Texts is { } t ? SaveLoadTexts.From(t.Strings) : new SaveLoadTexts("", "", "", ["", "", "", ""], [.. Enumerable.Repeat("", 12)]);

    // the screen opens; the next frames are its turns (and its requests') until it closes, then what the opener does after it
    // orig: SaveRestore_Display_ (sr_game.c); modal in the original, inside the turn that opened it
    private void OpenSaveLoad(bool restore, Action<SaveLoadScreen> closed)
    {
        var save = new WalkSave(SaveFolder, Texts, SaveFileNow);
        _saveLoad = new SaveLoadScreen(restore, _saveState, save, new ClassicSaveLoadLayout(), new ClassicRequestLayout(), Texts, Sounds);
        _saveLoadClosed = closed;
    }

    /// <summary>
    /// The host's in-game menu opens the save screen or load screen over the game: the next frames are its turns, as the options ball's save
    /// (<see cref="SystemOptions"/>) and the hub's load option open them; a slot resumed in the load screen becomes the game. False when a screen is already open.
    /// </summary>
    // new: the host's menu into the game's own save/load screen (SaveRestore_Display_, sr_game.c)
    public bool OpenSaveLoadScreen(bool restore)
    {
        if (_saveLoad is not null || _question is not null || _sheet is not null || (!restore && !CanSave))
        {
            return false;
        }
        OpenSaveLoad(restore, s =>
        {
            if (restore && s.Result == 0 && s.Chosen >= 0 && SaveFolder?.Read(s.Chosen) is { } bytes)
            {
                _town = null;
                LoadSaved(bytes);
            }
        });
        return true;
    }

    // one turn of the save/load screen or of the request open in it; the save mode's first turn runs the world's status frame before it (ShowWorldView_)
    private FrameOutput SaveLoadFrame(SaveLoadScreen screen, FrameInput input)
    {
        var ms = (int)input.ElapsedMilliseconds;
        if (screen.WorldFrameDue && InWorld)
        {
            _clockMs += input.ElapsedMilliseconds;
            _world.StatusTurn(ms, Interface.Screen.Steered);
        }
        else if (InWorld)
        {
            // every turn of the screen and of its requests pumps (CheckW95Msg_): the world's clock runs on while the world stands still
            _world.Pump(ms);
        }
        screen.Turn(PointerOf(input, (WalkButtons)input.PressedButtons), ms, Typed(input));
        if (screen.Closed)
        {
            _saveLoad = null;
            var then = _saveLoadClosed;
            _saveLoadClosed = null;
            then?.Invoke(screen);
        }
        var (kind, set, layout) = screen.Question is { } q ? (ScreenKind.Request, 0, q.Layout) : screen.Description is { } d
            ? (ScreenKind.Request, ClassicRequestLayout.TextFrameSet, d.Layout) : (ScreenKind.SaveLoad, screen.Restore ? 1 : 0, screen.Layout);
        return new FrameOutput(input.FrameNumber, 0, WalkCursor, InWorld ? _scene.Build(_clockMs) : default)
        {
            Screen = _requestFrame.Frame(kind, set, screen.State.Slot, layout.Elements),
        };
    }

    // one turn of the question over the world (the world stands still behind it)
    private FrameOutput QuestionFrame(ButtonRequest question, FrameInput input)
    {
        // its turn pumps (CheckW95Msg_): the world's clock runs on while the world stands still
        _world.Pump((int)input.ElapsedMilliseconds);
        question.Turn(PointerOf(input, (WalkButtons)input.PressedButtons), (int)input.ElapsedMilliseconds);
        if (question.Closed)
        {
            _question = null;
            var then = _answered;
            _answered = null;
            then?.Invoke(question.Answer);
        }
        return new FrameOutput(input.FrameNumber, 0, WalkCursor, _scene.Build(_clockMs)) { Screen = _requestFrame.Frame(ScreenKind.Request, 0, 0, question.Layout.Elements) };
    }

    // a save's bytes become the game: the walk started again from them, as the original's Deep6Spoke_ loads gSaveName (RestoreCurrentGame_ and the level's load)
    // orig: Deep6Spoke_ (d6spoke.c) with a save's name; RestoreCurrentGame_ (segwrite.c). The generator goes on from the game's
    private void LoadSaved(byte[] bytes)
    {
        if (_walkStart.Reload is not { } reload)
        {
            TownAsked.Add("load without the game's files");
            return;
        }
        var save = SaveGameReader.Parse(bytes);
        var before = _world;
        var seed = before.RandomSeed;
        var loaded = reload(save);
        _walkStart = loaded with { SaveBytes = bytes };
        _ownFolder = null;
        _start = loaded.Game with { RandomSeed = seed, FollowsAnotherWorld = true };
        var world = Built(NewWorld(_start, loaded.Level), _walkStart);
        _levelSegment = loaded.Save?.Segment ?? save.Segment;
        _written = null;
        _atHome = false;
        if (_home is not null)
        {
            RestoreHome(_home, bytes);
        }
        // the globals a load does not set, which the world built again would start afresh (WalkWorld.KeepAcrossTheLoad; the replay's "reload")
        world.KeepAcrossTheLoad(before);
        UseWorld(world, _walkStart);
        GameLoaded?.Invoke(_world);
    }

    // the keys the host typed, as the game's key codes
    private static byte[] Typed(FrameInput input) => input.Typed.ToArray();

    // the hub of a town in the walk; its yes/no request (the quit) is modal over it, as the world's questions are
    private TownScreen Hub(TownContent content, int town) =>
        new(content, town, _townView!, new WalkTownParty(_world, _start, Folder.Files.Warship != 0), sounds: Sounds) { Requests = (q, yes) => new GameOptions(this).Ask(q, a => yes(a != 0)) };

    private WalkInterface? _interface;
    private WalkSheet? _sheet;
    private readonly ScreenFrameBuffer _sheetFrame = new();
    private Action? _sheetClosed;

    /// <summary>The member's sheet while it is open, null in the world.</summary>
    public WalkSheet? Sheet => _sheet;

    /// <summary>Closes the sheet without playing it: a replay's seam where the session's status frames end in a book not ported; a game never calls it.</summary>
    // new: a replay seam, no work of the original's
    public void CloseSheet()
    {
        if (_sheet is not null)
        {
            _sheet = null;
            var closed = _sheetClosed;
            _sheetClosed = null;
            closed?.Invoke();
        }
    }

    /// <summary>
    /// Opens a member's sheet at a book from outside the game's own rules: a replay's seam where the session's sheet was opened by a path the product does not
    /// have (a game never calls it).
    /// </summary>
    // new: a replay seam, no work of the original's
    public void OpenSheet(int member, SheetBook book) => OpenSheet(member, (int)book, null);

    /// <summary>
    /// One world frame behind a screen the product does not have (the save screen, the options: they run the status frame once): a replay's seam; a game never
    /// calls it.
    /// </summary>
    // new: a replay seam
    // orig: D6PCStatusProcessSpoke_ (d6spoke.c); as those screens call it
    public FrameOutput ScreenWorldFrame(FrameInput input)
    {
        _clockMs += input.ElapsedMilliseconds;
        WithMusic(input.ElapsedMilliseconds, () => _world.StatusTurn((int)input.ElapsedMilliseconds, Interface.Screen.Steered));
        return new FrameOutput(input.FrameNumber, 0, WalkCursor, _scene.Build(_clockMs));
    }

    /// <summary>
    /// The turns of a screen the product does not have (the options: the host's own settings) over the world: each pumps the world's
    /// clock (CheckW95Msg_) while the world stands still. A replay's seam; a game never calls it.
    /// </summary>
    // new: a replay seam
    // orig: CheckW95Msg_ (d6win95.c); as the options' loop (ConFig_Display_, config.c) calls it once a turn
    public void ScreenTurns(int turns, uint ms)
    {
        for (var t = 0; t < turns; t++)
        {
            WithMusic(ms, () => _world.Pump((int)ms));
        }
    }

    // the interface opens a member's sheet: the next frames are its turns until it closes, then what the opener does after it
    // orig: PCStatusSwitchBox_ (pcstatus.c); modal in the original, inside MovementLoop_'s turn
    private void OpenSheet(int member, int book, Action? closed)
    {
        _sheet = new WalkSheet(_world, _start, new ClassicSheetLayout(_start.Texts?.SpellMask, _start.Texts?.PanelFont ?? WW.Core.Text.FontMetrics.None), member, (SheetBook)book, JournalSetupOf(), LevelUpRulesOf) { Warning = text => new GameOptions(this).Ask(text, _ => { }) };
        _sheetClosed = closed;
    }

    // one turn of the open book: the world frame behind the sheet, then the book's turn
    // orig: PCInventory_ (pcinvent.c) and the other books: ShowWorldView_ (D6PCStatusProcessSpoke_) before ProcessMouseIO_
    private FrameOutput SheetFrame(WalkSheet sheet, FrameInput input)
    {
        _clockMs += input.ElapsedMilliseconds;
        _world.StatusTurn((int)input.ElapsedMilliseconds, sheet.Sheet.Current.Member);
        GiveMapKeys(sheet, input);
        sheet.Sheet.Turn(PointerOf(input, (WalkButtons)input.PressedButtons), (int)input.ElapsedMilliseconds);
        if (sheet.Sheet.Closed)
        {
            CloseSheet();
        }
        var h = new Fnv1a64();
        h.Add(input.FrameNumber);
        var book = sheet.Sheet.Current;
        h.Add((uint)book.Book);
        h.Add((uint)book.Member);
        foreach (var e in book.Layout.Fields)
        {
            h.Add((uint)e.Argument);
        }
        // the sheet as a 2D screen; ShowWorldView_'s window: the scene is the sheet's camera's world frame, the host draws it in the box of the page's top right
        return new FrameOutput(input.FrameNumber, h.Value, WalkCursor, _scene.Build(_clockMs))
        {
            Screen = _sheetFrame.Frame(ScreenKind.MemberSheet, (int)book.Book, book.Member, book.Shown.Elements),
        };
    }

    private static MovementKeys Keys(WalkButtons b) => new(
        b.HasFlag(WalkButtons.Forward), b.HasFlag(WalkButtons.Back), b.HasFlag(WalkButtons.StepRight), b.HasFlag(WalkButtons.StepLeft), false, false, b.HasFlag(WalkButtons.Jump),
        b.HasFlag(WalkButtons.LookUp), b.HasFlag(WalkButtons.LookDown), b.HasFlag(WalkButtons.TurnRight), b.HasFlag(WalkButtons.TurnLeft), b.HasFlag(WalkButtons.Run));
}
