using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The town hub's rules without the game's files: the rules take named commands from a layout and never a place,
/// so a layout that is not the original's drives them all the same. The expected values are read as Deep6Town_ behaves (townhub.c), the panorama code
/// (townavi.c), SetSpokeEntry_ (deep6.c) and GetEntryPosition_ (d6spoke.c); the original's recorded turns are compared by SessionReplayTests.
/// </summary>
public sealed class TownHubTests
{
    private static readonly TownHubTexts Texts = new(
        ["Valeia Town", "Ishad Town", "Brimloch Town"], ["VALEIA", "ISHAD", "BRIMLOCH"],
        [.. Enumerable.Range(0, 12).Select(i => $"gate line {i}")], [.. Enumerable.Range(0, 17).Select(i => $"shop {i}")],
        "Enter %s", "Quit?", "exit hint", "load hint", "options hint", "Go To %s", "assemble", "Start Adventure", "Select %s", "Pool to %s", "review", "need ship");

    // A layout of our own: a list of entries by number instead of a panorama. The pointer's column picks the entry, its row is not read.
    //   column 1, 2: the arrows; 10 + n: building n; 30 + n: gate n; 50 + n: member n; 60: exit, 61: options, 62: load; anything else: nothing
    private sealed class ListLayout : ITownHubLayout
    {
        public ScreenLayout Build(TownHub hub) => ScreenLayout.Empty;

        public IEnumerable<ScreenElement> Texts(TownHub hub) => [];

        public TownPick Pick(ScreenPointer p) => p.X switch
        {
            1 or 2 => new(TownCommand.Scroll, p.X - 1, p.X),
            >= 10 and < 50 => new(TownCommand.View, 0, 3),
            >= 50 and < 56 => new(TownCommand.Member, p.X - 50, p.X),
            60 => new(TownCommand.ExitGame, 0, 60),
            61 => new(TownCommand.GameOptions, 0, 61),
            62 => new(TownCommand.LoadGame, 0, 62),
            _ => new(TownCommand.None, 0, 0),
        };

        public bool InView(ScreenPointer p) => p.X is >= 1 and < 50;

        public TownSpot SpotAt(ScreenPointer p, int town, int mapFrame) => p.X switch
        {
            >= 10 and < 30 => new(TownSpotKind.Shop, p.X - 10, (ushort)p.X),
            >= 30 and < 50 => new(TownSpotKind.Gate, p.X - 30, (ushort)p.X),
            _ => new(TownSpotKind.Shop, 0, 0),
        };
    }

    private sealed class Party(int count, bool ship = false) : ITownParty
    {
        public int Count => count;

        public bool HasWarship => ship;

        public int Member(int place) => place;

        public string Name(int member) => $"member {member}";

        public bool CanLead(int member) => true;
    }

    private sealed class Seams : ITownHubSeams
    {
        public List<string> Calls { get; } = [];

        public bool Yes { get; init; }

        public void MemberSheet(int member) => Calls.Add($"sheet {member}");

        public void PoolGold(int member) => Calls.Add($"pool {member}");

        public void DragMember(int member) => Calls.Add($"drag {member}");

        public int StepMember(int member, bool next) => member + (next ? 1 : -1);

        public bool Confirm(string question)
        {
            Calls.Add(question);
            return Yes;
        }

        public void GameOptions(int member) => Calls.Add("options");

        public void PartyToInn() => Calls.Add("to inn");
    }

    private static TownHub Hub(int town = 0, int party = 6, Seams? seams = null, bool ship = false, TownView? view = null) =>
        new(town, view ?? new TownView(18), new Party(party, ship), seams ?? new Seams(), new ListLayout(), Texts);

    private static ScreenPointer At(int entry, ScreenButtons buttons = ScreenButtons.None) => new(entry, 0, buttons);

    private const ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    /// <summary>A click on a gate leaves the hub for the world by that gate; the cursor alone names where it leads.</summary>
    [Fact]
    public void AGateLeadsToTheWorld()
    {
        var hub = Hub();
        hub.Turn(At(31), 45);
        Assert.Equal(GameStage.TownHub, hub.Stage);
        Assert.Equal(1, hub.PointerKind);
        Assert.Equal(["Valeia Town", "gate line 2", "gate line 3"], hub.Lines);
        Assert.Equal("Start Adventure", hub.Info);
        hub.Turn(At(31, Click), 45);
        Assert.Equal(GameStage.World, hub.Stage);
        Assert.Equal(1, hub.SpokeEntry);
    }

    /// <summary>The cursor leaving a gate puts the town's name back alone and clears the info bar.</summary>
    [Fact]
    public void LeavingASpotRestoresTheTitle()
    {
        var hub = Hub();
        hub.Turn(At(30), 45);
        hub.Turn(At(0), 45);
        Assert.Equal(["Valeia Town", "", ""], hub.Lines);
        Assert.Equal("", hub.Info);
        Assert.Equal(0, hub.PointerKind);
    }

    /// <summary>A building's number decides the stage a click starts; a building without a screen starts none.</summary>
    [Theory]
    [InlineData(3, GameStage.Armory)]
    [InlineData(4, GameStage.TownHall)]
    [InlineData(5, GameStage.Shipyard)]
    [InlineData(7, GameStage.Inn)]
    [InlineData(10, GameStage.MagicShop)]
    [InlineData(12, GameStage.Tavern)]
    [InlineData(13, GameStage.Temple)]
    [InlineData(14, GameStage.PawnShop)]
    [InlineData(15, GameStage.Dojo)]
    [InlineData(1, GameStage.TownHub)]
    [InlineData(16, GameStage.TownHub)]
    public void ABuildingStartsItsStage(int building, GameStage stage)
    {
        var hub = Hub();
        hub.Turn(At(10 + building, Click), 45);
        Assert.Equal(stage, hub.Stage);
    }

    /// <summary>Without a party only the inn opens: a gate or another building shows the closed pointer and says to assemble a party.</summary>
    [Fact]
    public void WithoutAPartyOnlyTheInnOpens()
    {
        var hub = Hub(party: 0);
        hub.Turn(At(30), 45);
        Assert.Equal(2, hub.PointerKind);
        Assert.Equal("assemble", hub.Info);
        hub.Turn(At(30, Click), 45);
        Assert.Equal(GameStage.TownHub, hub.Stage);
        hub.Turn(At(13, Click), 45);
        Assert.Equal(GameStage.TownHub, hub.Stage);
        hub.Turn(At(17, Click), 45);
        Assert.Equal(GameStage.Inn, hub.Stage);
    }

    /// <summary>The port's wharf gate is shut to a party without a ship.</summary>
    [Theory]
    [InlineData(false, GameStage.TownHub, 2, "need ship")]
    [InlineData(true, GameStage.World, 1, "Start Adventure")]
    public void TheWharfGateNeedsAShip(bool ship, GameStage stage, int pointer, string hint)
    {
        var hub = Hub(town: 2, ship: ship);
        hub.Turn(At(31), 45);
        Assert.Equal(pointer, hub.PointerKind);
        Assert.Equal(hint, hub.Info);
        hub.Turn(At(31, Click), 45);
        Assert.Equal(stage, hub.Stage);
    }

    /// <summary>
    /// An arrow held turns the view one frame a redraw, from the turn after the one that saw it held, and one frame more after it is let go; the view stops at
    /// its ends.
    /// </summary>
    [Fact]
    public void AnArrowHeldTurnsTheView()
    {
        var view = new TownView(2);
        var hub = Hub(view: view);
        hub.Turn(At(1, Click), 45);
        Assert.Equal((2, 1), (view.Frame, hub.ScrollCommand));
        hub.Turn(At(1, ScreenButtons.LeftHeld), 45);
        Assert.Equal((1, TownRegion.Left), (view.Frame, view.Region));
        hub.Turn(At(1, ScreenButtons.LeftHeld), 45);
        Assert.Equal(0, view.Frame);
        hub.Turn(At(1, ScreenButtons.LeftHeld), 45);
        Assert.Equal(0, view.Frame);
        hub.Turn(At(2, ScreenButtons.LeftHeld), 45);
        hub.Turn(At(2), 45);
        Assert.Equal((1, 0), (view.Frame, hub.ScrollCommand));
        hub.Turn(At(2), 45);
        Assert.Equal((1, TownRegion.Middle), (view.Frame, view.Region));
    }

    /// <summary>
    /// The view turns by time, not by redraw: an arrow held for the same wall time, with turns at a 60 Hz display's pace and at a 144 Hz one's, leaves the same
    /// frame, one frame each 45 ms from the first turning turn (original-register.md 8.20). The held times lie between two steps: at a step's edge the two
    /// paces can differ by the first turn's milliseconds, at most one frame.
    /// </summary>
    [Theory]
    [InlineData(500)]
    [InlineData(1020)]
    [InlineData(2000)]
    public void TheViewTurnsAtTheSameRateAt60And144Hertz(int heldMs)
    {
        int FrameAfter(double hertz)
        {
            var view = new TownView(5);
            var hub = Hub(view: view);
            hub.Turn(At(2, Click), 45);
            for (var turn = 0; ; turn++)
            {
                // a turn's whole milliseconds as the host's clock gives them: this turn's reading less the last one's
                var (from, to) = ((int)(turn * 1000 / hertz), (int)((turn + 1) * 1000 / hertz));
                if (to > heldMs)
                {
                    return view.Frame;
                }
                hub.Turn(At(2, ScreenButtons.LeftHeld), to - from);
            }
        }
        var (at60, at144) = (FrameAfter(60), FrameAfter(144));
        Assert.Equal(at60, at144);
        Assert.InRange(at60, Math.Min(TownView.LastFrame, 5 + (heldMs / RedrawPace.RedrawMs) - 1), Math.Min(TownView.LastFrame, 5 + (heldMs / RedrawPace.RedrawMs) + 1));
    }

    /// <summary>While the view turns, the cursor is read against the map of the frame it stood at; a redraw that leaves the frame takes the new frame's map.</summary>
    [Fact]
    public void TheMapFollowsTheViewOnlyWhenItStands()
    {
        var view = new TownView(5);
        var hub = Hub(view: view);
        hub.Turn(At(2, Click), 45);
        hub.Turn(At(2, ScreenButtons.LeftHeld), 45);
        hub.Turn(At(2, ScreenButtons.LeftHeld), 45);
        Assert.Equal((7, 5), (view.Frame, view.MapFrame));
        hub.Turn(At(2), 45);
        hub.Turn(At(2), 45);
        Assert.Equal((8, 8), (view.Frame, view.MapFrame));
    }

    /// <summary>The options: load leaves for the load screen; exit asks first and stays on a no.</summary>
    [Fact]
    public void TheOptionsLeaveTheHub()
    {
        var load = Hub();
        load.Turn(At(62, Click), 45);
        Assert.Equal(GameStage.LoadGame, load.Stage);
        var no = new Seams();
        var stay = Hub(seams: no);
        stay.Turn(At(60, Click), 45);
        Assert.Equal(GameStage.TownHub, stay.Stage);
        Assert.Equal(["Quit?"], no.Calls);
        var yes = new Seams { Yes = true };
        var leave = Hub(seams: yes);
        leave.Turn(At(60, Click), 45);
        Assert.Equal(GameStage.MainMenu, leave.Stage);
        Assert.Equal(["Quit?", "to inn"], yes.Calls);
    }

    /// <summary>A portrait: a click selects the member, a right click opens its sheet; the info bar names the member the cursor comes onto.</summary>
    [Fact]
    public void APortraitSelectsItsMember()
    {
        var seams = new Seams();
        var hub = Hub(seams: seams);
        hub.Turn(At(52), 45);
        Assert.Equal("Select member 2", hub.Info);
        hub.Turn(At(52, Click), 45);
        Assert.Equal(2, hub.Selected);
        hub.Turn(At(54, ScreenButtons.RightPressed | ScreenButtons.RightHeld), 45);
        Assert.Equal(4, hub.Selected);
        Assert.Equal(["sheet 4"], seams.Calls);
    }

    /// <summary>A mask value stands for the first building that has it, else the first gate, else nothing; 0 is building 0, the open ground.</summary>
    [Fact]
    public void AMaskValueNamesItsSpot()
    {
        var tables = new TownMapTables([[0, 0, 0, 0x5000, 0xFD40], [0, 0x30C6]], [[0x07DF, 0xF81A], [0x649F]], 18);
        Assert.Equal(new TownSpot(TownSpotKind.Shop, 0, 0), tables.Spot(0, 0));
        Assert.Equal(new TownSpot(TownSpotKind.Shop, 4, 0xFD40), tables.Spot(0, 0xFD40));
        Assert.Equal(new TownSpot(TownSpotKind.Gate, 1, 0xF81A), tables.Spot(0, 0xF81A));
        Assert.Equal(TownSpot.Nothing, tables.Spot(0, 0xFBCF));
        Assert.Equal(new TownSpot(TownSpotKind.Gate, 0, 0x649F), tables.Spot(1, 0x649F));
        Assert.Equal(TownSpot.Nothing, tables.Spot(3, 0));
    }

    /// <summary>A town's gate leads to a level and an entry, and the entry has its place: the session's gate (Valeia's first) is level 0's entry 0.</summary>
    [Fact]
    public void AGateHasItsLevelAndPlace()
    {
        Assert.Equal((0, 0), TownGates.Leads(0, 0, 7));
        Assert.Equal((0, 1), TownGates.Leads(0, 1, 7));
        Assert.Equal((0, 2), TownGates.Leads(1, 0, 7));
        Assert.Equal((3, 1), TownGates.Leads(1, 5, 7));
        Assert.Equal((3, 0), TownGates.Leads(2, 0, 7));
        Assert.Equal((11, 1), TownGates.Leads(2, 1, 7));
        Assert.Equal((7, 4), TownGates.Leads(3, 4, 7));
        var before = new EntryPlace(1, 2, 3, 4);
        Assert.Equal(new EntryPlace(0x35200, 0, 0x14600, 0x100), TownGates.Place(0, 0, before));
        Assert.Equal(new EntryPlace(0x45600, 0x442, 0x2A00, 0x300), TownGates.Place(3, 1, before));
        Assert.Equal(new EntryPlace(0x20000, -0xB00, 0x1F400, 0x100), TownGates.Place(5, 9, before));
        Assert.Equal(before, TownGates.Place(0, 3, before));
        Assert.Equal(before, TownGates.Place(13, 0, before));
    }

    /// <summary>The mouse fields: the first field the cursor is on wins, and a field's last column and row belong to it.</summary>
    [Fact]
    public void TheFirstFieldUnderTheCursorWins()
    {
        var layout = new ScreenLayout(
        [
            new ScreenElement(1, 0, new ScreenArea(108, 332, 142, 366), ScreenElementKind.Button),
            new ScreenElement(0, 0, new ScreenArea(0, 0, 639, 479), ScreenElementKind.Text),
            new ScreenElement(2, 0, new ScreenArea(100, 0, 540, 374), ScreenElementKind.View),
        ]);
        Assert.Equal(1, layout.FieldAt(142, 366));
        Assert.Equal(2, layout.FieldAt(143, 366));
        Assert.Equal(2, layout.FieldAt(540, 374));
        Assert.Equal(0, layout.FieldAt(541, 374));
        Assert.Equal(2, layout.Field(2)!.Command);
        Assert.Null(layout.Field(0));
    }
}
