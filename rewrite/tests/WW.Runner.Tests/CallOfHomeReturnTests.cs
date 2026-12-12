using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// Call of Home on the fixture save100-game00 (the party on level 0, an open land), played with its town: the spell takes the party to the caster's home town
/// in both presets (gGameState 14, as the events' ENTERTOWN), and in Fixed (76) the place it left is kept; Call of Home readied in town from a member's spell
/// book then takes the party back there, once, at the spell's mana. Classic keeps the one-way spell. The place survives the gate, a save and a load.
/// Without the game folder or the fixture the tests report NOT RUN.
/// </summary>
// new: tests WalkWorld.TakeCallOfHome, WalkGame.AskCallOfHome, TownGame.TakeReturnTrip and WalkGame.HomeFrame's return trip
public sealed class CallOfHomeReturnTests
{
    private const uint FrameMs = 45;
    private const int CallOfHomeId = 49;
    private const string OnLevel0 = "save100-game00.sav";
    // the party is set down around the place it comes back to: the leader within this many units of it (EnterFromTown's ring)
    private const float NearPlace = 1024f;

    private uint _frame = 1;

    [Fact]
    public void CallOfHomeTakesThePartyHomeAndFixedKeepsThePlace()
    {
        foreach (var rules in new[] { GameRules.Classic, GameRules.Fixed })
        {
            if (Loaded(rules) is not { } walk)
            {
                return;
            }
            var leader = walk.World.World.Party[0];
            var from = walk.World.Creatures[leader].Position;
            var town = walk.World.Inventory.Members[leader]!.HomeTown;
            CallHome(walk);
            Assert.Equal(town, walk.Home!.Town);
            if (rules == GameRules.Classic)
            {
                Assert.Null(walk.Folder.Extras.HomeReturn);
                continue;
            }
            var kept = walk.Folder.Extras.HomeReturn!;
            Assert.Equal(0, kept.Spoke);
            Assert.True(Flat(new Core.Vec3(kept.Place.X, kept.Place.Y, kept.Place.Z), from) < 2f, $"kept {kept.Place}, called from {from}");
        }
    }

    [Fact]
    public void CallOfHomeCastInTownTakesThePartyBackInFixedOnly()
    {
        foreach (var rules in new[] { GameRules.Classic, GameRules.Fixed })
        {
            if (Loaded(rules) is not { } walk)
            {
                return;
            }
            var from = walk.World.Creatures[walk.World.World.Party[0]].Position;
            CallHome(walk);
            if (rules == GameRules.Classic)
            {
                // the original's town leaves the spell readied: the party stays in the town
                Assert.False(CastInTown(walk, mana: 200).Trip);
                Assert.True(walk.AtHome);
                continue;
            }
            var (trip, spent) = CastInTown(walk, mana: 200);
            Assert.True(trip);
            Assert.True(spent > 0, "the trip costs the spell's mana");
            AssertBackAt(walk, 0, from);
            Assert.Null(walk.Folder.Extras.HomeReturn);
            Assert.All(walk.World.Portals.HomeReturn, flag => Assert.Equal(0, flag));

            // used up: back in the town by an event (no Call of Home between), a casting does nothing
            ToTownByEvent(walk, walk.Home!.Town);
            Assert.False(CastInTown(walk, mana: 200).Trip);
            Assert.True(walk.AtHome);
        }
    }

    [Fact]
    public void ACastingWithoutTheManaLeavesThePartyInTown()
    {
        if (Loaded(GameRules.Fixed) is not { } walk)
        {
            return;
        }
        CallHome(walk);
        Assert.False(CastInTown(walk, mana: 0).Trip);
        Assert.True(walk.AtHome);
        Assert.NotNull(walk.Folder.Extras.HomeReturn);
    }

    /// <summary>
    /// Fixed: called home, out by the town's gate, the game saved there and loaded into a new game object, back in the town by an event; Call of Home cast in
    /// town still takes the party to where the first call left.
    /// </summary>
    [Fact]
    public void ThePlaceIsKeptThroughTheGateASaveAndALoad()
    {
        if (Loaded(GameRules.Fixed) is not { } walk || WalkGameTests.GameFolder() is not { } folder)
        {
            return;
        }
        var from = walk.World.Creatures[walk.World.World.Party[0]].Position;
        CallHome(walk);
        var town = walk.Home!.Town;
        var kept = walk.Folder.Extras.HomeReturn;
        Assert.NotNull(kept);
        ThroughGate(walk, 0);
        Assert.Equal(kept, walk.Folder.Extras.HomeReturn);
        var bytes = walk.SaveFileNow("call", "");

        var files = new FolderGameFiles(folder);
        var loaded = new WalkGame(LevelLoader.LoadSave(bytes, files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
        Assert.True(loaded.Rules.IsOn(RuleSwitches.CallOfHomeReturns));
        // the save's extras record carries the place in its own section (format 4, tag 6: HomeReturnSection)
        Assert.Equal(kept, loaded.Folder.Extras.HomeReturn);
        ToTownByEvent(loaded, town);
        Assert.True(CastInTown(loaded, mana: 200).Trip);
        AssertBackAt(loaded, 0, from);
    }

    // the fixture loaded with its town under the rules, as the main menu's Load starts a game; null (NOT RUN) without it
    private static WalkGame? Loaded(GameRules rules)
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", OnLevel0));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: CallOfHomeReturnTests needs the game folder and fixtures/{OnLevel0}");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var bytes = File.ReadAllBytes(path);
        var start = LevelLoader.Load(SaveGameReader.Parse(bytes) with { GameRules = rules }, files) with { SaveBytes = bytes };
        return new WalkGame(start) { Home = TownGame.Open(files, null, _ => { }, 1) };
    }

    private FrameInput Input(short x, short y, PointerButtons buttons) =>
        new() { FrameNumber = _frame++, ElapsedMilliseconds = FrameMs, MouseX = x, MouseY = y, Pointer = buttons };

    // the leader casts Call of Home on itself (the spell's landing: SpellCollide's Call of Home); the frames after it take the party to the hub
    private void CallHome(WalkGame walk)
    {
        walk.Frame(Input(0, 0, PointerButtons.None));
        var leader = walk.World.World.Party[0];
        var row = walk.Start.Spells.ToList().FindIndex(s => s.Id == CallOfHomeId);
        Assert.True(row >= 0, "no Call of Home in the spell table");
        walk.World.Deeds.Collide.Hit(row, leader, leader, leader);
        walk.Frame(Input(0, 0, PointerButtons.None));
        Assert.True(walk.AtHome, "Call of Home left the party in the world");
        Assert.Equal(ScreenKind.TownHub, walk.Frame(Input(0, 0, PointerButtons.None)).Screen.Kind);
    }

    // a level's event leads to the town (ENTERTOWN, a seam of the test as TownGateCrossingTests sets it)
    private void ToTownByEvent(WalkGame walk, int town)
    {
        walk.Frame(Input(0, 0, PointerButtons.None));
        var deed = walk.World.Events!.DeedState;
        deed.TownNumber = town;
        deed.GameState = Core.Events.EventDeedState.LeaveLevelState;
        walk.Frame(Input(0, 0, PointerButtons.None));
        Assert.True(walk.AtHome);
        walk.Frame(Input(0, 0, PointerButtons.None));
    }

    // the steered member's sheet from the hub, given the mana, Call of Home readied in its spell book (what a click on the spell does) and the sheet closed;
    // the frames after it; whether the party left the town, and the mana spent
    private (bool Trip, int Spent) CastInTown(WalkGame walk, short mana)
    {
        var home = walk.Home!;
        var member = home.Party.Steered;
        var record = home.Party.Records[member]!;
        var rows = walk.Start.Spells.ToList();
        var row = rows.FindIndex(s => s.Id == CallOfHomeId);
        record.Mana[rows[row].School] = mana;
        home.MemberSheet(member);
        Assert.NotNull(home.Sheet);
        home.Sheet!.Creature(member).CurrentSpell = row;
        home.Sheet.Sheet.Close();
        for (var n = 0; n < 3 && walk.AtHome; n++)
        {
            walk.Frame(Input(0, 0, PointerButtons.None));
        }
        var left = !walk.AtHome;
        if (left)
        {
            walk.Frame(Input(0, 0, PointerButtons.None));     // the first frame in the world places the party's objects
        }
        return (left, mana - record.Mana[rows[row].School]);
    }

    // the gate clicked in the hub: the party leaves by it
    private void ThroughGate(WalkGame walk, int gate)
    {
        var (x, y) = TownGateCrossingTests.PointAt(walk.Home!, TownSpotKind.Gate, gate, (x, y, b) => walk.Frame(Input(x, y, b)).Screen);
        walk.Frame(Input(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld));
        Assert.False(walk.AtHome);
        walk.Frame(Input(x, y, PointerButtons.None));
    }

    // the walk is in the world on the level, its leader near the place
    private static void AssertBackAt(WalkGame walk, int spoke, Core.Vec3 place)
    {
        Assert.False(walk.AtHome);
        Assert.Equal(spoke, walk.Start.Spoke);
        var leader = walk.World.World.CreatureObjects[walk.World.World.Party[0]].Position;
        Assert.True(Flat(leader, place) < NearPlace, $"the leader is at {leader}, called home from {place}");
    }

    private static float Flat(Core.Vec3 a, Core.Vec3 b) => MathF.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));
}
