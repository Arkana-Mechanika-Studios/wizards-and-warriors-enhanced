using WW.Content.Saves;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests.SaveMaking;

/// <summary>
/// The save maker: its recipes read, a made save loaded again with the party where it was put; and the
/// tool's two entry points, run by hand: WW_SAVE_RECIPE (make a recipe file's saves) and WW_SAVE_COMPARE (a made save against the original's save of it).
/// </summary>
public sealed class SaveMakerTests
{
    // level 0's open ground beside the village's Giant Tree Spider
    private const string Village = """
        save village   # a test
        from save100-game00
        state 0,200=1
        quest *,63=1
        place 91970,2200,38300
        frames 40
        """;

    // quest flag 63 in a member's record (+0x1CE6, MemberRecordBytes)
    private const int QuestFlag63 = 0x1CE6 + 63;

    [Fact]
    public void ARecipeIsRead()
    {
        var recipes = SaveRecipe.Parse(Village + "\nsave crypt\nfrom crypt-game00\nsegment 1,1,21,1,4\ngate 1,1\nnpc 14,2=3\nbefore 30\nhp 72=40\n");
        Assert.Equal(2, recipes.Count);
        var village = recipes[0];
        Assert.Equal(("village", "save100-game00"), (village.Name, village.From));
        Assert.Equal((new Core.Vec3(91970, 2200, 38300), (int?)null), village.Place);
        Assert.Equal([(0, 200, (byte)1)], village.States);
        Assert.Equal([(-1, 63, (byte)1)], village.Quests);
        Assert.Equal(40, village.Frames);
        Assert.Equal([(new Core.Events.SegmentRequest(1, 1, 21, 1, 4), 0, 0), (null, 1, 1)], recipes[1].Moves);
        Assert.Equal([(14, 2, (short)3)], recipes[1].NpcFlags);
        Assert.Equal(30, recipes[1].Before);
        Assert.Equal([(72, 40)], recipes[1].NpcHitPoints);
    }

    /// <summary>
    /// A save made on level 0's open ground loads again in the rewrite with the party on level 0 near the place (on the floor: the teleport put it there),
    /// the state and the quest flags set.
    /// </summary>
    [Fact]
    public void AMadeSaveLoadsWithThePartyWhereItWasPut()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } fixture)
        {
            TestSettings.NotRun("NOT RUN: the save maker needs WW_GAME_DIR and the fixture save");
            return;
        }
        var made = SaveMaker.Make(SaveRecipe.Parse(Village)[0], Path.GetDirectoryName(fixture)!, game);
        var save = SaveGameReader.Parse(made.Save);
        Assert.Equal(0, save.Spoke);
        Assert.All(save.Members, m => Assert.True(MathF.Abs(m.Position.X - 91970) < 1500 && MathF.Abs(m.Position.Z - 38300) < 1500, $"member {m.Slot} at {m.Position}"));
        Assert.Equal(1, save.WorldStates[200]);
        Assert.All(save.Members, m => Assert.Equal(1, m.Record[QuestFlag63]));
        var again = new WalkGame(LevelLoader.LoadSave(made.Save, new FolderGameFiles(game)));
        Assert.Equal(0, again.World.Events!.World.States.Spoke);
    }

    /// <summary>The tool: WW_SAVE_RECIPE=FILE makes its saves into WW_SAVE_OUT (default: the recipe's folder). Without it, nothing is done.</summary>
    [Fact]
    public void MakesTheSavesOfARecipe()
    {
        if (Environment.GetEnvironmentVariable("WW_SAVE_RECIPE") is not { Length: > 0 } recipe || WalkGameTests.GameFolder() is not { } game)
        {
            return;
        }
        var fixtures = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures"));
        SaveMaker.MakeAll(recipe, fixtures, game, Environment.GetEnvironmentVariable("WW_SAVE_OUT") ?? Path.GetDirectoryName(Path.GetFullPath(recipe))!);
    }

    /// <summary>
    /// The tool: WW_SAVE_COMPARE=MADE;ORIGINAL compares a made save with the save the original wrote after loading it and running, then the rewrite's
    /// save of the made save played on to the original's clock with it; the lines go to ORIGINAL.cmp.txt, the rewrite's save to ORIGINAL.rewrite.sav
    /// (WW_SAVE_FRAME_MS: the rewrite's frame length, as the original's --frame-step; 45 by default;
    /// WW_SAVE_EXTRA_SECONDS: game-clock seconds to play on past the original's clock, 0 by default).
    /// Without it, nothing is done.
    /// </summary>
    [Fact]
    public void ComparesAMadeSaveWithTheOriginals()
    {
        if (Environment.GetEnvironmentVariable("WW_SAVE_COMPARE") is not { Length: > 0 } pair)
        {
            return;
        }
        var files = pair.Split(';');
        var made = File.ReadAllBytes(files[0]);
        var original = SaveGameReader.Parse(File.ReadAllBytes(files[1]));
        var lines = SaveMaker.Compare(SaveGameReader.Parse(made), original).ToList();
        // the rewrite played on from the made save to the original's clock, compared with the original's save
        if (WalkGameTests.GameFolder() is { } game)
        {
            lines.Add("-- the rewrite played on to the original's clock:");
            var frameMs = uint.TryParse(Environment.GetEnvironmentVariable("WW_SAVE_FRAME_MS"), out var ms) ? ms : 45u;
            var extra = uint.TryParse(Environment.GetEnvironmentVariable("WW_SAVE_EXTRA_SECONDS"), out var more) ? more : 0u;
            var playedOn = SaveMaker.PlayedOn(made, game, original.WorldClockSeconds + extra, frameMs: frameMs);
            File.WriteAllBytes(files[1] + ".rewrite.sav", playedOn);       // the rewrite's save at that clock, for the states and flags a run looks at
            lines.AddRange(SaveMaker.Compare(SaveGameReader.Parse(playedOn), original));
        }
        File.WriteAllLines(files[1] + ".cmp.txt", lines);
    }
}
