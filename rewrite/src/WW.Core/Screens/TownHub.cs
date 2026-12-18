using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>
/// The layout of the town's hub: where its elements are and what the pointer is on. The hub's rules ask it and never see a place themselves, so another
/// layout of the same commands can stand in for the original's.
/// </summary>
// new: the door between the hub's rules and its places; the original's places are ClassicTownHubLayout
public interface ITownHubLayout
{
    /// <summary>Builds the layout for the hub as it stands: the original registers its mouse fields again at every redraw.</summary>
    ScreenLayout Build(TownHub hub);

    /// <summary>The text elements for the hub's lines as they stand now: the text box's three lines and the info bar (nothing to click).</summary>
    IEnumerable<ScreenElement> Texts(TownHub hub);

    /// <summary>What the pointer is on, in the layout as last built.</summary>
    TownPick Pick(ScreenPointer pointer);

    /// <summary>The pointer is inside the town's view.</summary>
    bool InView(ScreenPointer pointer);

    /// <summary>What the town's view shows under the pointer, read against the map of a panorama frame.</summary>
    TownSpot SpotAt(ScreenPointer pointer, int town, int mapFrame);
}

/// <summary>
/// The town's hub: the screen between the world and the town's buildings. One <see cref="Turn"/> is one turn of the original's loop: it reads the pointer
/// through the layout, turns the view, shows what the cursor is on, and carries out a click as a named command. It ends when <see cref="Stage"/> leaves
/// <see cref="GameStage.TownHub"/>: a building, the world by a gate (<see cref="SpokeEntry"/>), the load screen or the main menu.
/// </summary>
// orig: Deep6Town_, TownBuild_, DrawTheTown_ (townhub.c)
// orig: UpdateOps_, AddOp_, PressOp_ (d6pc.c)
// orig: CheckPCNEXTFields_ (d6spoke.c); as the original behaves. Drawing, sound, the mouse pointer's picture and the tags are the host's.
// tests: SessionReplayTests (the recorded turns of the user's session), TownHubTests
public sealed class TownHub
{
    /// <summary>The towns.</summary>
    public const int Towns = 3;

    private const int PressMs = 200;                                 // 0xC8: how long an option or a step button shows pressed
    private const int Options = 3, StepButtons = 2;
    private const int Inn = 7, Port = 2, WharfGate = 1;
    private const int NoSpot = -1;
    // a building's number to the stage a click on it starts (the jump table at the click; 0 where a click does nothing)
    private static ReadOnlySpan<byte> ShopStage => [0, 0, 0, 7, 5, 6, 0, 3, 0, 0, 10, 0, 12, 8, 13, 11];

    private readonly ITownParty _party;
    private readonly ITownHubSeams _seams;
    private readonly SoundCues? _sounds;
    private readonly ITownHubLayout _layout;
    private readonly TownHubTexts _texts;
    private readonly int[] _optionPress = new int[Options];
    private readonly int[] _stepPress = new int[StepButtons];
    private readonly bool[] _arrowPressed = new bool[2];
    private readonly string[] _lines = ["", "", ""];
    private int _lastScrollCommand = NoSpot;
    private int _lastField;
    private int _lastSpot = NoSpot;
    private bool _overSpot, _restoreTitle, _clearInfo, _newOptions;

    /// <summary>
    /// A network game's hub (<c>gMultiPlayer</c>): the load option has no value and does nothing, and no ball goes to another town (each player's town is the
    /// one the session gave it).
    /// </summary>
    // orig: TownBuild_ (townhub.c): AddOp_(-1, 2, 0) in place of the load when gMultiPlayer; SetTOWNButtons_: the town balls only when
    // neither gMultiPlayer nor a party
    public bool MultiPlayer { get; init; }

    /// <summary>The hub of a town, as the main program enters it.</summary>
    /// <param name="town">The town, 0 to 2.</param>
    /// <param name="view">The town's view; it keeps its frame between visits, as the original's does.</param>
    /// <param name="party">The party in town.</param>
    /// <param name="seams">The screens and rules outside the hub.</param>
    /// <param name="layout">The layout.</param>
    /// <param name="texts">The fixed texts.</param>
    /// <param name="sounds">Where the interface sounds go; none for a hub without sound.</param>
    // orig: Deep6Town_ (townhub.c); its start, up to the loop
    public TownHub(int town, TownView view, ITownParty party, ITownHubSeams seams, ITownHubLayout layout, TownHubTexts texts, SoundCues? sounds = null)
    {
        Town = town;
        View = view;
        _party = party;
        _seams = seams;
        _layout = layout;
        _texts = texts;
        _sounds = sounds;
        Selected = party.Count > 0 ? party.Member(0) : 0;
        view.Enter();
        Build();
        ShowTitle();
        _restoreTitle = true;
        _clearInfo = true;
    }

    /// <summary>The town.</summary>
    public int Town { get; private set; }

    /// <summary>The town's view.</summary>
    public TownView View { get; }

    /// <summary>Where the game goes: the hub while the loop runs.</summary>
    public GameStage Stage { get; private set; } = GameStage.TownHub;

    /// <summary>The gate the party leaves by: the level's entry for the world.</summary>
    public int SpokeEntry { get; private set; }

    /// <summary>The selected member.</summary>
    public int Selected { get; private set; }

    /// <summary>The scroll command the turn left: 0 none, 1 left, 2 right.</summary>
    public int ScrollCommand { get; private set; }

    /// <summary>The pointer's kind: 0 plain, 1 on something to enter, 2 on something closed to the party.</summary>
    public int PointerKind { get; private set; }

    /// <summary>The field number the pointer was on in the last turn (the original's count, 1 the first).</summary>
    public int Field => _lastField;

    /// <summary>The text box's three lines: the town, then what the cursor points at.</summary>
    public IReadOnlyList<string> Lines => _lines;

    /// <summary>The info bar's line: what a click would do, or empty.</summary>
    public string Info { get; private set; } = "";

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>How many times the hub was drawn again (TownBuild_): a redraw is where the view turns.</summary>
    public int Redraws { get; private set; }

    /// <summary>The party in town.</summary>
    public ITownParty Party => _party;

    /// <summary>The held portrait.</summary>
    public PartyDrag PartyDrag { get; } = new();

    /// <summary>An arrow shows pressed (0 left, 1 right).</summary>
    public bool ArrowPressed(int arrow) => _arrowPressed[arrow];

    /// <summary>An option shows pressed (0 exit, 1 options, 2 load).</summary>
    public bool OptionPressed(int option) => _optionPress[option] > 0;

    /// <summary>A step button shows pressed (0 previous, 1 next).</summary>
    public bool StepPressed(int button) => _stepPress[button] > 0;

    // a name bar's click takes the portrait (DragLPC_)
    private void BeginDrag(ScreenPointer pointer, int place)
    {
        if (pointer.Clicked)
        {
            PartyDrag.Begin(place, pointer.Y);
            Build();
        }
    }

    // DragLPC_ is a loop of its own while the button is held: the dragged box follows, then the drop
    // orig: DragLPC_ (deep6.c)
    private bool HeldTurn(ScreenPointer pointer)
    {
        if (!PartyDrag.Active)
        {
            return false;
        }
        if (!PartyDrag.Move(pointer) && PartyDrag.Drop(_party.Count) is var to && to != PartyDrag.From)
        {
            _party.Move(PartyDrag.From, to);
        }
        Build();
        return true;
    }

    /// <summary>One turn of the hub's loop.</summary>
    /// <param name="pointer">The pointer as the turn reads it.</param>
    /// <param name="elapsedMs">The milliseconds since the last turn (the pump's frame time).</param>
    // orig: Deep6Town_ (townhub.c); one pass of its loop, in its order
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        if (HeldTurn(pointer))
        {
            return;
        }
        CountDown(_optionPress, elapsedMs, ref _newOptions);
        var stepDone = false;
        CountDown(_stepPress, elapsedMs, ref stepDone);
        var onSpot = false;                                          // the cursor is on a building or a gate (the text box keeps its lines)
        var hint = false;                                            // the info bar has a line for the turn
        if (!_overSpot)
        {
            _lastSpot = NoSpot;
        }
        _overSpot = false;
        PointerKind = 0;
        var pick = _layout.Pick(pointer);
        var before = _lastField;
        _lastField = pick.Field;
        var changed = ScrollCommand != _lastScrollCommand;
        _lastScrollCommand = ScrollCommand;
        changed |= View.Update(_layout.InView(pointer), ScrollCommand, _layout.SpotAt(pointer, Town, View.MapFrame), elapsedMs);
        if (_newOptions || changed)
        {
            Build();
            _newOptions = false;
            _restoreTitle = true;
            _clearInfo = true;
        }
        _arrowPressed[0] = _arrowPressed[1] = false;
        ScrollCommand = 0;
        var moved = before != pick.Field;
        switch (pick.Command)
        {
            case TownCommand.Scroll:
                if (pointer.Held && pick.Argument is 0 or 1)
                {
                    _arrowPressed[pick.Argument] = true;
                    ScrollCommand = pick.Argument + 1;
                }
                break;
            case TownCommand.Member:
                hint = true;
                Member(pointer, pick.Argument, moved);
                break;
            case TownCommand.StepMember:
                if (pointer.Clicked && _party.Count > 0)
                {
                    // orig: Deep6Town_ (townhub.c); sfxHandle[42] when a step button is clicked
                    _sounds?.Play(InterfaceSounds.NextMember);
                    _stepPress[pick.Argument & 1] = PressMs;
                    Selected = _seams.StepMember(Selected, pick.Argument != 0);
                    Build();
                    _clearInfo = true;
                }
                break;
            case TownCommand.DragMember:
                BeginDrag(pointer, pick.Argument);
                break;
            case TownCommand.MemberSheet:
            case TownCommand.PoolGold:
            case TownCommand.GoToTown:
                hint = Ball(pointer, pick, moved, ref onSpot);
                break;
            case TownCommand.ExitGame:
            case TownCommand.GameOptions:
            case TownCommand.LoadGame:
                hint = true;
                Option(pointer, pick.Command, moved);
                break;
            case TownCommand.View:
                Pointed(pointer, ref onSpot, ref hint);
                break;
            default:
                break;                                               // the skull, or nothing under the cursor
        }
        if (!onSpot && _restoreTitle)
        {
            ShowTitle();
            _restoreTitle = false;
        }
        if (!hint && _clearInfo)
        {
            Info = "";
            _clearInfo = false;
        }
    }

    // an option's or a step button's pressed time runs out by the frame's milliseconds; one that ends asks for a redraw
    // orig: UpdateOps_ (d6pc.c), CheckPCNEXTFields_ (d6spoke.c)
    private static void CountDown(int[] press, int elapsedMs, ref bool ended)
    {
        for (var i = 0; i < press.Length; i++)
        {
            if (press[i] == 0)
            {
                continue;
            }
            if (press[i] > elapsedMs)
            {
                press[i] -= elapsedMs;
            }
            else
            {
                press[i] = 0;
                ended = true;
            }
        }
    }

    // the hub is drawn again: the selected member is one that can lead, the view turns a frame, the fields are registered again
    // orig: TownBuild_, DrawTheTown_ (townhub.c)
    private void Build()
    {
        if (_party.Count > 0 && !Leads(Selected))
        {
            for (var place = 0; place < _party.Count; place++)
            {
                if (_party.CanLead(_party.Member(place)))
                {
                    Selected = _party.Member(place);
                    break;
                }
            }
        }
        View.Draw();
        Redraws++;
        Layout = _layout.Build(this);
    }

    /// <summary>The layout's places changed (the window's width): the fields are registered again, the view does not turn and nothing else changes.</summary>
    // new: no original counterpart; the original's screen has one size
    public void Relayout() => Layout = _layout.Build(this);

    // the selected member is in the party and can lead
    private bool Leads(int member)
    {
        for (var place = 0; place < _party.Count; place++)
        {
            if (_party.Member(place) == member)
            {
                return _party.CanLead(member);
            }
        }
        return false;
    }

    // the text box shows the town alone
    private void ShowTitle()
    {
        _lines[0] = (uint)Town < Towns ? _texts.TownCall[Town] : "";
        _lines[1] = "";
        _lines[2] = "";
    }

    // a portrait: a click selects its member, a right click opens the member's sheet; the info bar names the member when the cursor comes onto it
    private void Member(ScreenPointer pointer, int place, bool moved)
    {
        if (_party.Count <= 0)
        {
            return;
        }
        var member = _party.Member(place);
        if (pointer.Clicked)
        {
            // orig: Deep6Town_ (townhub.c); sfxHandle[43] when a portrait is clicked
            _sounds?.Play(InterfaceSounds.SelectMember);
            Selected = member;
            Build();
        }
        else if (pointer.RightClicked)
        {
            // orig: Deep6Town_ (townhub.c); sfxHandle[43] when the portrait right-clicked is another member
            if (member != Selected)
            {
                _sounds?.Play(InterfaceSounds.SelectMember);
            }
            Selected = member;
            Info = "";
            _seams.MemberSheet(Selected);
            Build();
        }
        if (moved)
        {
            Info = TownHubTexts.With(_texts.SelectFormat, _party.Name(member));
            _clearInfo = true;
        }
    }

    // a ball: the selected member's sheet, the party's gold, or another town; true while its hint stays in the info bar
    private bool Ball(ScreenPointer pointer, TownPick pick, bool moved, ref bool onSpot)
    {
        if (pointer.Clicked)
        {
            // orig: Deep6Town_ (townhub.c); sfxHandle[23] when a ball is pressed
            _sounds?.Play(InterfaceSounds.Click);
            switch (pick.Command)
            {
                case TownCommand.GoToTown when pick.Argument != Town:
                    Town = pick.Argument;
                    Build();
                    break;
                case TownCommand.MemberSheet when _party.Count > 0:
                    Info = "";
                    _seams.MemberSheet(Selected);
                    Build();
                    break;
                case TownCommand.PoolGold when _party.Count > 0:
                    _seams.PoolGold(Selected);
                    break;
                default:
                    break;
            }
            // C: a click drops the hint and the lines the turn had; the next turn shows them again
            onSpot = false;
            _clearInfo = true;
            _restoreTitle = true;
            return false;
        }
        if (moved)
        {
            Info = pick.Command switch
            {
                TownCommand.GoToTown => pick.Argument == Town ? _texts.TownCall[pick.Argument] : TownHubTexts.With(_texts.GoToFormat, _texts.TownCall[pick.Argument]),
                TownCommand.MemberSheet => _texts.ReviewHint,
                _ => TownHubTexts.With(_texts.PoolFormat, _party.Name(Selected)),
            };
            _clearInfo = true;
        }
        return true;
    }

    // the quit question's answer: a yes takes the party to the inn and the game to the main menu
    private void Quit(bool yes)
    {
        if (yes)
        {
            _seams.PartyToInn();
            Stage = GameStage.MainMenu;
        }
        Build();
    }

    // an option: leave the game (asked first), the game options, or the load screen; the info bar says which when the cursor comes onto it
    private void Option(ScreenPointer pointer, TownCommand command, bool moved)
    {
        var option = command switch { TownCommand.ExitGame => 0, TownCommand.GameOptions => 1, _ => 2 };
        if (pointer.Clicked)
        {
            // orig: Deep6Town_ (townhub.c); sfxHandle[23] when an option is pressed
            _sounds?.Play(InterfaceSounds.Click);
            _optionPress[option] = PressMs;
            _newOptions = true;
            switch (command)
            {
                case TownCommand.ExitGame:
                    _seams.Ask(_texts.QuitQuestion, Quit);
                    break;
                case TownCommand.LoadGame when !MultiPlayer:
                    Stage = GameStage.LoadGame;
                    break;
                case TownCommand.LoadGame:
                    break;
                default:
                    _seams.GameOptions(Selected);
                    break;
            }
            Build();
            return;
        }
        if (moved)
        {
            Info = command switch { TownCommand.ExitGame => _texts.ExitHint, TownCommand.LoadGame => MultiPlayer ? "" : _texts.LoadHint, _ => _texts.OptionsHint };
            _clearInfo = true;
        }
    }

    // the view: a click enters the building or leaves by the gate under the cursor; the cursor alone names it in the text box and the info bar
    private void Pointed(ScreenPointer pointer, ref bool onSpot, ref bool hint)
    {
        var spot = View.Spot;
        if (pointer.Clicked)
        {
            if (spot.Kind == TownSpotKind.Shop)
            {
                onSpot = hint = spot.Number != 0;
                if (spot.Number > 0)
                {
                    PointerKind = 1;
                }
                var stage = (uint)spot.Number < (uint)ShopStage.Length ? ShopStage[spot.Number] : (byte)0;
                if (stage != 0 && (spot.Number == Inn || _party.Count > 0))
                {
                    Stage = (GameStage)stage;
                }
            }
            else if (spot.Kind == TownSpotKind.Gate)
            {
                onSpot = hint = true;
                SpokeEntry = spot.Number;
                PointerKind = 1;
                if (Shut(spot))
                {
                    PointerKind = 2;
                }
                else if (_party.Count > 0)
                {
                    Stage = GameStage.World;
                }
            }
            return;
        }
        if (_party.Count <= 0 && spot.Number != Inn)
        {
            NoParty(spot, ref hint);
            return;
        }
        if (spot.Kind == TownSpotKind.Shop && spot.Number > 0)
        {
            onSpot = hint = _overSpot = true;
            PointerKind = 1;
            if (spot.Number != _lastSpot)
            {
                _lastSpot = spot.Number;
                var name = _texts.ShopNames[spot.Number];
                Info = TownHubTexts.With(_texts.EnterFormat, name);
                _lines[1] = name;
                _lines[2] = "";
            }
            _restoreTitle = _clearInfo = true;
        }
        else if (spot.Kind == TownSpotKind.Gate)
        {
            onSpot = hint = _overSpot = true;
            PointerKind = Shut(spot) ? 2 : 1;
            if (spot.Number != _lastSpot)
            {
                _lastSpot = spot.Number;
                Info = Shut(spot) ? _texts.NeedShip : _texts.StartHint;
                var line = 2 * (2 * Town + spot.Number);
                _lines[1] = _texts.GateLines[line];
                _lines[2] = _texts.GateLines[line + 1];
            }
            _restoreTitle = _clearInfo = true;
        }
    }

    // without a party only the inn opens: any other building or gate says so
    private void NoParty(TownSpot spot, ref bool hint)
    {
        if (spot.Kind != TownSpotKind.Gate && !(spot.Kind == TownSpotKind.Shop && spot.Number > 0))
        {
            return;
        }
        hint = _overSpot = true;
        PointerKind = 2;
        if (spot.Number != _lastSpot)
        {
            _lastSpot = spot.Number;
            Info = _texts.AssembleHint;
            _lines[1] = "";
            _lines[2] = "";
            _restoreTitle = false;
        }
        _clearInfo = true;
    }

    // the port's wharf gate without a ship
    private bool Shut(TownSpot gate) => Town == Port && gate.Number == WharfGate && !_party.HasWarship;
}
