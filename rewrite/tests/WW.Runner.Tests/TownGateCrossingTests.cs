using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The town's gates into another level, played as the product plays them: a game loaded with its town (the main menu's Load), a level's event that leads
/// to a town (ENTERTOWN), the hub's view turned until the gate shows, the gate clicked, then the world. Each gate leads where <c>SetSpokeEntry_</c> sends
/// it (<see cref="TownGates.Leads"/>), the party set down at the entry (<see cref="TownGates.Place"/>); a level never visited is built from its own files,
/// a level visited is read back from the segment written when the party left it; the game is saved and loaded after the crossing.
/// Without the game folder or the fixture saves the tests report NOT RUN.
/// </summary>
// orig: PlayDeep6_ (deep6.c); its case 4: PlayLocalParty_, SetSpokeEntry_, Deep6Spoke_ (d6spoke.c)
public sealed class TownGateCrossingTests
{
    private const uint FrameMs = 45;
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const int Valeia = 0, IshadNha = 1, Brimloch = 2;
    // fixtures beside the game copy: the party on level 0 (save100-game00) and on level 11 by the pier of Brimloch Roon (brimloch-game01)
    private const string OnLevel0 = "save100-game00.sav", OnLevel11 = "brimloch-game01.sav";
    // the party is set down around the entry: the leader within this many units of it (EnterFromTown's ring)
    private const float NearEntry = 1024f;

    private uint _frame = 1;

    /// <summary>
    /// Every gate of the three towns from a party on level 0: the gate's level and entry, the party at the entry's place, the world playing on. Level 3 and
    /// level 11 are not in the save's archive: built from their own files. Brimloch Roon's wharf gate opens only with a warship (the test gives one).
    /// </summary>
    [Theory]
    [InlineData(Valeia, 0, 0, 0)]
    [InlineData(Valeia, 1, 0, 1)]
    [InlineData(IshadNha, 0, 0, 2)]
    [InlineData(IshadNha, 1, 3, 1)]
    [InlineData(Brimloch, 0, 3, 0)]
    [InlineData(Brimloch, 1, 11, 1)]
    public void EachGateLeadsToItsLevelAndEntry(int town, int gate, int spoke, int entry)
    {
        if (Loaded(OnLevel0) is not { } walk)
        {
            return;
        }
        Assert.Equal((spoke, entry), TownGates.Leads(town, gate, 0));
        // levels 3 and 11 are in neither the save's archive nor the game folder: built from their own files
        Assert.True(spoke == 0 || walk.Folder.Segment(spoke) is null);
        ToTown(walk, town);
        walk.Home!.Party.HasWarship = true;
        ThroughGate(walk, gate);
        AssertAtEntry(walk, spoke, entry);
        Assert.Empty(walk.TownAsked);
        Play(walk, 20);
        Assert.Equal(spoke, walk.Start.Spoke);
    }

    /// <summary>
    /// A level visited is read back from its segment: a creature of level 3 wounded there is still wounded when the party comes back to level 3 by another
    /// town's gate (level 0 between), and the level's creature count is the one it was left with.
    /// </summary>
    [Fact]
    public void AVisitedLevelIsReadBackFromItsSegment()
    {
        if (Loaded(OnLevel0) is not { } walk)
        {
            return;
        }
        ToTown(walk, IshadNha);
        ThroughGate(walk, 1);
        AssertAtEntry(walk, 3, 1);
        Play(walk, 5);
        var creatures = walk.World.Creatures;
        var slot = Enumerable.Range(Core.Characters.Party.Size, creatures.Count - Core.Characters.Party.Size)
            .First(s => creatures[s].InUse != 0 && creatures[s].DeathState == 0 && creatures[s].HitPoints > 2);
        creatures[slot].HitPoints -= 1;
        var wounded = creatures[slot].HitPoints;
        var count = creatures.Count;

        // out to Ishad N'ha, through its other gate to level 0, back to the town, then Brimloch Roon's first gate to level 3 again
        ToTown(walk, IshadNha);
        Assert.NotNull(walk.Folder.Segment(3));
        ThroughGate(walk, 0);
        AssertAtEntry(walk, 0, 2);
        ToTown(walk, Brimloch);
        ThroughGate(walk, 0);
        AssertAtEntry(walk, 3, 0);
        Assert.Equal(count, walk.World.Creatures.Count);
        Assert.Equal(wounded, walk.World.Creatures[slot].HitPoints);
    }

    /// <summary>A party on level 11 leaves for Brimloch Roon and comes back by the wharf gate: level 11 from the segment it was left in.</summary>
    [Fact]
    public void ThePartyOnLevel11ComesBackByTheWharf()
    {
        if (Loaded(OnLevel11) is not { } walk)
        {
            return;
        }
        Assert.Equal(11, walk.Start.Spoke);
        Play(walk, 3);
        ToTown(walk, Brimloch);
        Assert.NotNull(walk.Folder.Segment(11));
        walk.Home!.Party.HasWarship = true;
        ThroughGate(walk, 1);
        AssertAtEntry(walk, 11, 1);
        Assert.Empty(walk.TownAsked);
    }

    /// <summary>
    /// A shop's stock is the game's, saved and loaded with it as the original's folder files are (SaveArchive_ packs them, RestoreArchive_ puts the save's
    /// back): an item bought in Ishad Nha's pawn shop, the party back in the world by a gate, the game saved and loaded into a new game object (a new run of
    /// the program), the shop again: the stock as it was left. A new game's town holds the game folder's shipped stock files only.
    /// </summary>
    [Fact]
    public void AShopsStockIsSavedAndLoaded()
    {
        if (Loaded(OnLevel0) is not { } walk || WalkGameTests.GameFolder() is not { } folder)
        {
            return;
        }
        var files = new FolderGameFiles(folder);
        const string PawnFile = "D6PAWN01.DAT";
        Assert.Equal(files.Exists(PawnFile) ? files.Read(PawnFile) : null, TownGame.Open(files, null, _ => { }, 1).Folder.Files.File(PawnFile));

        ToTown(walk, IshadNha);
        var (_, kind, count) = BuyInThePawnShop(walk.Home!);
        Assert.NotNull(walk.Folder.Files.File(PawnFile));
        ThroughGate(walk, 1);
        var bytes = walk.SaveFileNow("shop", "");
        Assert.NotNull(GameArchive.OfSave(bytes).File(PawnFile));

        var loaded = new WalkGame(LevelLoader.LoadSave(bytes, files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
        ToTown(loaded, IshadNha);
        var home = loaded.Home!;
        home.SpeechOff = true;
        home.OpenBuilding(GameStage.PawnShop);
        BuildingTests.Quiet(home, BuildingTests.Turn(home));
        var shop = (GuildShop)home.Building!.Rules;
        // by kind: an entry sold out leaves the list, which closes up
        Assert.Equal(count - 1, Enumerable.Range(0, shop.Stock.Ids.Length).Where(i => shop.Stock.Ids[i] == kind).Sum(i => shop.Stock.Counts[i]));
    }

    // an entry of the pawn shop bought by the steered member (given gold), the shop left (its stock written at the exit); the entry, its kind and its count
    // before
    private static (int Entry, short Kind, int Count) BuyInThePawnShop(TownGame home)
    {
        var steered = home.Party.Records[home.Party.Steered]!;
        BuildingTests.SetGold(steered, 5000);
        home.SpeechOff = true;
        home.OpenBuilding(GameStage.PawnShop);
        var frame = BuildingTests.Quiet(home, BuildingTests.Turn(home));
        var shop = (GuildShop)home.Building!.Rules;
        frame = BuildingTests.Press(home, frame, "Ball", 0);
        // the entries listed, tried in order until one sells (one the member cannot use or afford stays)
        var listed = frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Item").Select(e => e.Argument).ToList();
        foreach (var entry in listed.Where(i => shop.Stock.Counts[i] > 0))
        {
            var (kind, count) = (shop.Stock.Ids[entry], shop.Stock.Counts[entry]);
            frame = BuildingTests.Press(home, frame, "Item", entry);
            if (shop.Stock.Counts[entry] == count - 1)
            {
                Leave(home, frame);
                return (entry, kind, count);
            }
        }
        Assert.Fail($"the pawn shop sold none of entries {string.Join(", ", listed)}");
        return default;
    }

    // the trade screen left, then the building (its stock written at the exit)
    private static void Leave(TownGame home, ScreenFrame frame)
    {
        frame = BuildingTests.Press(home, frame, "Ball", 5);
        frame = BuildingTests.Press(home, frame, "Ball", 5);
        for (var n = 0; n < 2000 && frame.Kind == ScreenKind.Building; n++)
        {
            frame = BuildingTests.Turn(home);
        }
        Assert.Null(home.Building);
    }

    /// <summary>After the crossing to a level never visited, the game is saved and loaded: the level, the party's place and both levels' segments are kept.</summary>
    [Fact]
    public void ACrossingIsSavedAndLoaded()
    {
        if (Loaded(OnLevel0) is not { } walk || WalkGameTests.GameFolder() is not { } folder)
        {
            return;
        }
        ToTown(walk, IshadNha);
        ThroughGate(walk, 1);
        AssertAtEntry(walk, 3, 1);
        Play(walk, 10);
        var leader = walk.World.World.Party[0];
        var place = walk.World.Creatures[leader].Position;
        var bytes = walk.SaveFileNow("cross", "");
        var save = SaveGameReader.Parse(bytes);
        Assert.Equal(3, save.Spoke);
        Assert.NotNull(GameArchive.OfSave(bytes).File(GameArchive.SegmentFile(0)));

        var files = new FolderGameFiles(folder);
        var loaded = new WalkGame(LevelLoader.LoadSave(bytes, files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
        loaded.Frame(new FrameInput { FrameNumber = 1, ElapsedMilliseconds = FrameMs });
        Assert.Equal(3, loaded.Start.Spoke);
        var again = loaded.World.Creatures[loaded.World.World.Party[0]].Position;
        Assert.True(Vector(again, place) < 64f, $"the leader is at {again}, saved at {place}");
        Assert.Equal(walk.World.World.Party.Count, loaded.World.World.Party.Count);
    }

    /// <summary>
    /// The town balls (shown while no party is assembled) move the game to another town as <c>Deep6Town_</c>'s balls set <c>gTownNumber</c>: the hub is
    /// the new town's, and so are its inn and the hub the inn goes back to. The party's level does not change there: the gate the party later leaves by
    /// chooses it (<see cref="TownGates.Leads"/> of the town).
    /// </summary>
    [Fact]
    public void ATownBallTakesTheGameToThatTownsInn()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: TownGateCrossingTests needs the game folder");
            return;
        }
        var town = TownGame.Open(new FolderGameFiles(folder), null, _ => { }, 1);
        town.OpenHub(Valeia);
        ScreenFrame Turn(short x, short y, PointerButtons b) => town.Turn(x, y, b, FrameMs, []);
        var frame = Turn(0, 0, PointerButtons.None);
        Assert.Equal(0, town.Party.Count);
        var ball = frame.ElementSpan.ToArray().First(e => e.Command == (int)TownCommand.GoToTown && e.Argument == IshadNha);
        var (bx, by) = ((short)((ball.Left + ball.Right) / 2), (short)((ball.Top + ball.Bottom) / 2));
        Turn(bx, by, Click);
        Turn(bx, by, PointerButtons.None);
        Assert.Equal((IshadNha, IshadNha), (town.Hub!.Hub.Town, town.Town));

        // the inn (building 7) of Ishad N'ha opens, and its exit goes back to Ishad N'ha's hub
        const int InnBuilding = 7;
        var (x, y) = PointAt(town, TownSpotKind.Shop, InnBuilding, Turn);
        Turn(x, y, Click);
        Assert.NotNull(town.Inn);
        frame = Turn(0, 0, PointerButtons.None);
        var exit = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Ball" && e.Argument == (int)InnBall.Exit);
        var (ex, ey) = ((short)((exit.Left + exit.Right) / 2), (short)((exit.Top + exit.Bottom) / 2));
        Turn(ex, ey, Click);
        for (var n = 0; n < 10 && town.Hub is null; n++)
        {
            Turn(ex, ey, PointerButtons.None);
        }
        Assert.Equal((IshadNha, IshadNha), (town.Hub!.Hub.Town, town.Town));
    }

    // the fixture save loaded with its town, as the main menu's Load starts a game; null (NOT RUN) without it
    private static WalkGame? Loaded(string fixture)
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", fixture));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: TownGateCrossingTests needs the game folder and fixtures/{fixture}");
            return null;
        }
        var files = new FolderGameFiles(folder);
        return new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
    }

    private void Play(WalkGame walk, int frames)
    {
        for (var n = 0; n < frames; n++)
        {
            walk.Frame(Input(0, 0, PointerButtons.None));
        }
    }

    private FrameInput Input(short x, short y, PointerButtons buttons) =>
        new() { FrameNumber = _frame++, ElapsedMilliseconds = FrameMs, MouseX = x, MouseY = y, Pointer = buttons };

    // a level's event leads to the town (ENTERTOWN; a seam of the test, as NewGameTests sets it): the hub opens with the party
    private void ToTown(WalkGame walk, int town)
    {
        walk.Frame(Input(0, 0, PointerButtons.None));
        var deed = walk.World.Events!.DeedState;
        deed.TownNumber = town;
        deed.GameState = Core.Events.EventDeedState.LeaveLevelState;
        walk.Frame(Input(0, 0, PointerButtons.None));
        Assert.True(walk.AtHome);
        Assert.Equal(ScreenKind.TownHub, walk.Frame(Input(0, 0, PointerButtons.None)).Screen.Kind);
        Assert.Equal(town, walk.Home!.Hub!.Hub.Town);
    }

    // the gate clicked in the hub (PointAt): the party leaves by it
    private void ThroughGate(WalkGame walk, int gate)
    {
        var (x, y) = PointAt(walk.Home!, TownSpotKind.Gate, gate, (x, y, b) => walk.Frame(Input(x, y, b)).Screen);
        walk.Frame(Input(x, y, Click));
        Assert.False(walk.AtHome, $"the gate {gate} left the party in the town; asked: {string.Join("; ", walk.Home!.Asked)}");
        walk.Frame(Input(x, y, PointerButtons.None));
    }

    // the hub's view turned (an arrow pressed a turn at a time) until it stands on a frame that shows the spot, then the pointer onto it; its place
    internal static (short X, short Y) PointAt(TownGame home, TownSpotKind kind, int number, Func<short, short, PointerButtons, ScreenFrame> turn)
    {
        var hub = home.Hub!.Hub;
        var showing = Enumerable.Range(0, TownView.LastFrame + 1).Where(f => SpotPoint(home, kind, number, f) is not null).ToList();
        Assert.True(showing.Count > 0, $"no {kind} {number} in any view of town {hub.Town}");
        var screen = turn(0, 0, PointerButtons.None);
        for (var turns = 0; !showing.Contains(hub.View.Frame); turns++)
        {
            Assert.True(turns < 200, $"the view of town {hub.Town} did not turn to {kind} {number}");
            var right = showing.Min(f => Math.Abs(f - hub.View.Frame)) is var d && showing.Contains(hub.View.Frame + d);
            var arrow = screen.ElementSpan.ToArray().First(e => e.Command == (int)TownCommand.Scroll && e.Argument == (right ? 1 : 0));
            screen = turn((short)((arrow.Left + arrow.Right) / 2), (short)((arrow.Top + arrow.Bottom) / 2), Click);
        }
        // the pointer off the arrows: the view stands and its map is fetched
        for (var n = 0; n < 3; n++)
        {
            turn(0, 0, PointerButtons.None);
        }
        var (x, y) = SpotPoint(home, kind, number, hub.View.MapFrame)!.Value;
        turn(x, y, PointerButtons.None);
        turn(x, y, PointerButtons.None);
        Assert.Equal((kind, number), (hub.View.Spot.Kind, hub.View.Spot.Number));
        return (x, y);
    }

    // where the spot shows in a frame of the hub's view (the point of its points nearest their middle), or null
    private static (short X, short Y)? SpotPoint(TownGame home, TownSpotKind kind, int number, int frame)
    {
        const int Step = 6;
        var town = home.Hub!.Hub.Town;
        var content = home.HubContent;
        var points = new List<(int X, int Y)>();
        for (var y = Step; y < ClassicTownHubLayout.ViewHeight - Step; y += Step)
        {
            for (var x = Step; x < ClassicTownHubLayout.ViewWidth - Step; x += Step)
            {
                if (content.Tables.Spot(town, content.Map.ValueAt(town, frame, x, y)) is var s && s.Kind == kind && s.Number == number)
                {
                    points.Add((x, y));
                }
            }
        }
        if (points.Count == 0)
        {
            return null;
        }
        var (mx, my) = (points.Average(p => p.X), points.Average(p => p.Y));
        var best = points.MinBy(p => ((p.X - mx) * (p.X - mx)) + ((p.Y - my) * (p.Y - my)));
        return ((short)(best.X + ClassicTownHubLayout.ViewLeft), (short)best.Y);
    }

    // the walk is in the world on the level, its leader at the entry's place
    private static void AssertAtEntry(WalkGame walk, int spoke, int entry)
    {
        Assert.False(walk.AtHome);
        Assert.Null(walk.Town);
        Assert.Equal(spoke, walk.Start.Spoke);
        var place = TownGates.Place(spoke, entry, default);
        var leader = walk.World.World.CreatureObjects[walk.World.World.Party[0]].Position;
        var target = new Core.Vec3(place.X, place.Y, place.Z);
        Assert.True(Flat(leader, target) < NearEntry, $"level {spoke} entry {entry}: the leader is at {leader}, the entry at {target}");
    }

    private static float Flat(Core.Vec3 a, Core.Vec3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));

    private static float Vector(Core.Vec3 a, Core.Vec3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Y - b.Y) * (a.Y - b.Y)) + ((a.Z - b.Z) * (a.Z - b.Z)));
}
