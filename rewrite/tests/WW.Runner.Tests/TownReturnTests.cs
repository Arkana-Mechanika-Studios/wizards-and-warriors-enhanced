using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.Runner.Replay;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The return to town against the original. The user's session comes back through the village's gate at world frame 265 (the hub's visit 2): the
/// product plays the session to that frame through its own game, takes the party's records as the walk holds them, and writes them to the roster read from
/// the save's archive as <c>ReturnParty_</c> does (<see cref="TownReturn"/>). The roster file equals the one the original wrote at that moment
/// byte for byte.
/// </summary>
public sealed class TownReturnTests
{
    private const string ReturnFolder = "return-20261115";
    private const int ReturnFrame = 265, Village = 0;

    [Fact]
    public void TheSessionsReturnWritesTheOriginalsRoster()
    {
        if (SessionReplayTests.Load() is not { } loaded || SessionReplayTests.ScreenTurns() is not { } turns || SessionReplayTests.Mouse() is not { } mouse
            || Original() is not { } original)
        {
            return;
        }
        var replay = new SessionReplay(loaded.Session, loaded.Save, loaded.Start, null, turns) { Mouse = mouse };
        replay.Run(ReturnFrame, stopWhenAllDiffer: false);
        Assert.NotNull(replay.Game.Town);

        var save = File.ReadAllBytes(SaveFile()!);
        var before = GameArchive.OfSave(save).Roster!;
        // the return changes the roster: the members' values and records
        Assert.NotEqual(before, original);
        var roster = new RosterFile(before);
        var members = replay.Game.PartyRecords().Select(roster.Adopt).ToList();
        var party = new TownParty();
        TownReturn.ReturnParty(roster, party, members, TownReturn.EnterTownState, Village, members[0].Player);

        Assert.Equal(members.Count, party.Count);
        var product = roster.Bytes();
        Assert.Equal(original.Length, product.Length);
        var first = Enumerable.Range(0, product.Length).FirstOrDefault(i => product[i] != original[i], -1);
        Assert.True(first < 0, $"the roster differs first at byte {first} (slot {(first - RosterRules.HeaderBytes) / RosterRules.RecordBytes}, " +
            $"record offset 0x{(first - RosterRules.HeaderBytes) % RosterRules.RecordBytes:X})");
    }

    // the original's roster after the return, beside the session's recording
    private static byte[]? Original()
    {
        var game = WalkGameTests.GameFolder();
        var file = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", ReturnFolder, GameArchive.RosterFile));
        if (file is null || !File.Exists(file))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", $"NOT RUN: no {ReturnFolder} recording");
            Console.WriteLine($"NOT RUN: no {ReturnFolder} recording");
            return null;
        }
        return File.ReadAllBytes(file);
    }

    private static string? SaveFile() => Environment.GetEnvironmentVariable("WW_SAVE_FILE") is { Length: > 0 } named ? named
        : WalkGameTests.GameFolder() is { } game ? Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav")) : null;

    /// <summary>
    /// A game loaded from a save with its town (the SDL host's load): the roster is the save's archive's (RestoreCurrentGame_), handed to the roster's file;
    /// a level's event leads to the village and the party is the town's, written to the roster in the party.
    /// </summary>
    [Fact]
    public void ALoadedGameComesBackToItsTown()
    {
        if (SessionReplayTests.Load() is not { } loaded || SaveFile() is not { } path || WalkGameTests.GameFolder() is not { } folder)
        {
            return;
        }
        var save = File.ReadAllBytes(path);
        var written = new List<byte[]>();
        var files = new FolderGameFiles(folder);
        var town = Screens.TownGame.Open(files, null, written.Add, 1);
        var walk = new WalkGame(loaded.Start with { SaveBytes = save }) { Home = town };
        Assert.Equal(GameArchive.OfSave(save).Roster, town.Roster.Bytes());
        Assert.Equal(town.Roster.Bytes(), written[^1]);
        walk.Frame(new HostApi.FrameInput { FrameNumber = 1, ElapsedMilliseconds = 45 });
        var deed = walk.World.Events!.DeedState;
        deed.TownNumber = Village;
        deed.GameState = Core.Events.EventDeedState.LeaveLevelState;
        walk.Frame(new HostApi.FrameInput { FrameNumber = 2, ElapsedMilliseconds = 45 });
        Assert.True(walk.AtHome);
        Assert.Equal(6, town.Party.Count);
        Assert.All(RosterRules.Listed(town.Roster).Where(s => town.Party.Members.Any(m => m.RosterSlot == s)), s => Assert.Equal(Inn.InTheParty, town.Roster.Values[s]));
        Assert.Equal(HostApi.ScreenKind.TownHub, walk.Frame(new HostApi.FrameInput { FrameNumber = 3, ElapsedMilliseconds = 45 }).Screen.Kind);
    }

    /// <summary>
    /// The return to town ends every enchantment before the records go home (switch H-13, both modes, as the patched game's <c>ReturnToTown_</c> through
    /// <c>PCMonsterRemove_</c>): a member under Toughen (kind 5, +10) comes home with the hit points and the most it had before the spell, in Classic too.
    /// </summary>
    [Fact]
    public void TheReturnToTownEndsTheEnchantments()
    {
        if (SaveFile() is not { } path || !File.Exists(path) || WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the return needs the game folder and save100-game00");
            return;
        }
        var files = new FolderGameFiles(folder);
        var walk = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), files)) { Home = Screens.TownGame.Open(files, null, _ => { }, 1) };
        Assert.Same(Core.RuleSets.GameRules.Classic, walk.Rules);
        walk.Frame(new HostApi.FrameInput { FrameNumber = 1, ElapsedMilliseconds = 45 });
        var member = walk.World.World.Party[0];
        var c = walk.World.Creatures[member];
        var (hitPoints, most) = (c.HitPoints, c.MaxHitPoints);
        walk.World.Deeds.Enchantments.Add(member, ToughenKind, 10, 300000);
        Assert.Equal(hitPoints + 10, c.HitPoints);
        var deed = walk.World.Events!.DeedState;
        deed.TownNumber = Village;
        deed.GameState = Core.Events.EventDeedState.LeaveLevelState;
        walk.Frame(new HostApi.FrameInput { FrameNumber = 2, ElapsedMilliseconds = 45 });
        Assert.True(walk.AtHome);
        var home = walk.Home!.Party.Members.First();
        Assert.Equal(((int)hitPoints, (int)most), ((int)home.HitPoints, (int)home.MaxHitPoints));
    }

    private const int ToughenKind = 5;
}
