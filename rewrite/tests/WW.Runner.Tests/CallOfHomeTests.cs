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
/// in both presets (gGameState 14, as the events' ENTERTOWN). Without the game folder or the fixture the test reports NOT RUN.
/// </summary>
// new: tests WalkWorld.TakeCallOfHome and WalkGame.LeaveAsked
public sealed class CallOfHomeTests
{
    private const uint FrameMs = 45;
    private const int CallOfHomeId = 49;
    private const string OnLevel0 = "save100-game00.sav";

    private uint _frame = 1;

    [Fact]
    public void CallOfHomeTakesThePartyToTheCastersHomeTown()
    {
        foreach (var rules in new[] { GameRules.Classic, GameRules.Fixed })
        {
            if (Loaded(rules) is not { } walk)
            {
                return;
            }
            var leader = walk.World.World.Party[0];
            var town = walk.World.Inventory.Members[leader]!.HomeTown;
            walk.Frame(Input());
            var row = walk.Start.Spells.ToList().FindIndex(s => s.Id == CallOfHomeId);
            Assert.True(row >= 0, "no Call of Home in the spell table");
            // the leader casts Call of Home on itself (the spell's landing: SpellCollide's Call of Home)
            walk.World.Deeds.Collide.Hit(row, leader, leader, leader);
            walk.Frame(Input());
            Assert.True(walk.AtHome, $"Call of Home left the party in the world ({(rules == GameRules.Classic ? "Classic" : "Fixed")})");
            Assert.Equal(ScreenKind.TownHub, walk.Frame(Input()).Screen.Kind);
            Assert.Equal(town, walk.Home!.Town);
        }
    }

    private static WalkGame? Loaded(GameRules rules)
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", OnLevel0));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: CallOfHomeTests needs the game folder and fixtures/{OnLevel0}");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var bytes = File.ReadAllBytes(path);
        var start = LevelLoader.Load(SaveGameReader.Parse(bytes) with { GameRules = rules }, files) with { SaveBytes = bytes };
        return new WalkGame(start) { Home = TownGame.Open(files, null, _ => { }, 1) };
    }

    private FrameInput Input() => new() { FrameNumber = _frame++, ElapsedMilliseconds = FrameMs };
}
