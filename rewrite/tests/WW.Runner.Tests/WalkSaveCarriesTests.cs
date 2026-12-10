using WW.Content.Saves;
using WW.Core.Events;
using WW.HostApi;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The walk's save carries what the original's <c>SaveCurrentGame_</c> writes (findings D1 and D2; fixed in both modes, register
/// note "D1, D2"): the members' quest flags are read at the load and written at the save, and a save after a segment change names the level the party is on.
/// </summary>
// new: tests FightData.FillRecord, OriginalColumns.LayMember and SaveGameWriter.Lay against SaveCurrentGame_ (segwrite.c)
public sealed class WalkSaveCarriesTests
{
    // the crypt's way out (trigger 1 of level 1): segment 0, BSP 0, switch 1 with status 0, bound area 1 (SegmentChangeTests)
    private static readonly SegmentRequest CryptExit = new(0, 0, 1, 0, 1);

    private const int Flag = 63, QuestsAt = 0x1CE6;

    [Fact]
    public void ASaveAfterASegmentChangeNamesTheNewLevel()
    {
        if (Crypt() is not { } crypt)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.LoadSave(crypt.Bytes, crypt.Files));
        Assert.Equal(1, SaveGameReader.Parse(crypt.Bytes).Spoke);
        game.World.Events!.DeedState.Segment = CryptExit;
        game.Frame(new FrameInput(1, 45, 0, 320, 200, 0));
        Assert.Equal(0, game.World.Events!.World.States.Spoke);
        var saved = game.SaveFileNow("level 0", "");
        Assert.Equal(0, SaveGameReader.Parse(saved).Spoke);
        Assert.Equal(0, new WalkGame(LevelLoader.LoadSave(saved, crypt.Files)).World.Events!.World.States.Spoke);
    }

    [Fact]
    public void AQuestFlagInTheRecordIsReadAtTheLoad()
    {
        if (Crypt() is not { } crypt)
        {
            return;
        }
        var parsed = SaveGameReader.Parse(crypt.Bytes);
        var members = parsed.Members.Select(m =>
        {
            var record = m.Record.ToArray();
            record[QuestsAt + Flag] = 3;
            return m with { Record = record };
        }).ToList();
        var flagged = SaveGameWriter.Write(crypt.Bytes, parsed with { Members = members });
        var game = new WalkGame(LevelLoader.LoadSave(flagged, crypt.Files));
        Assert.All(game.World.World.Party, m => Assert.Equal(3, game.World.Events!.QuestFlag(m, Flag)));
    }

    [Fact]
    public void AQuestFlagSetInTheWalkIsSavedAndLoadedAgain()
    {
        if (Crypt() is not { } crypt)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.LoadSave(crypt.Bytes, crypt.Files));
        var member = game.World.World.Party[0];
        Assert.Equal(0, game.World.Events!.QuestFlag(member, Flag));
        game.World.Events.SetQuestFlag(member, Flag, 2);
        var saved = game.SaveFileNow("flag", "");
        Assert.Equal(2, SaveGameReader.Parse(saved).Members.First(m => m.Slot == member).Record[QuestsAt + Flag]);
        var again = new WalkGame(LevelLoader.LoadSave(saved, crypt.Files));
        Assert.Equal(2, again.World.Events!.QuestFlag(member, Flag));
    }

    private static (byte[] Bytes, FolderGameFiles Files)? Crypt()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The walk's save needs WW_GAME_DIR.");
            return null;
        }
        var path = Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "crypt-game00.sav"));
        if (!File.Exists(path))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The walk's save needs crypt-game00.sav.");
            return null;
        }
        return (File.ReadAllBytes(path), new FolderGameFiles(folder));
    }
}
