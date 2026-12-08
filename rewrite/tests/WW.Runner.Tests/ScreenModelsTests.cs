using WW.TestSupport;
using WW.Content.Models;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The town's 3D pictures and details as values. The keepers' models are in the game folder with their animation
/// sets; a building gives its keeper (the town's, by the building) and the steered member's snapshot, animated, and creation the member being made, by its
/// race and sex; reading them never draws from the game's generator (a town played with them and one without end on the same seed: the replay and the
/// hashes cannot see them). The inn gives each roster picture its portrait, name, lines and ghost as the original's capture shows them.
/// </summary>
public sealed class ScreenModelsTests
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const uint TurnMs = 45;

    private static string? Game()
    {
        var game = WalkGameTests.GameFolder();
        if (game is null)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the 3D pictures need WW_GAME_DIR");
            Console.WriteLine("NOT RUN: the 3D pictures need WW_GAME_DIR");
        }
        return game;
    }

    // the creation tour's roster: four members (as in BuildingTests)
    private static TownGame? Town(string game)
    {
        var roster = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "creation-tour-20261115", GameArchive.RosterFile));
        if (!File.Exists(roster))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the creation tour's roster");
            return null;
        }
        var town = TownGame.Open(new FolderGameFiles(game), File.ReadAllBytes(roster), _ => { }, 1);
        Assert.True(town.HubWithMembers(4));
        return town;
    }

    /// <summary>Every keeper's model (ShopKeepMDL) is in the game folder, reads, and has its idle set.</summary>
    [Fact]
    public void EveryKeepersModelIsInTheGameFolderWithItsIdleSet()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var files = new FolderGameFiles(game);
        foreach (var name in ScreenModels.KeeperModels)
        {
            var path = "models/shopkeep/" + name;
            Assert.True(files.Exists(path), path);
            var model = ModelReader.Parse(files.Read(path));
            Assert.True(model.Animations[0].Last > model.Animations[0].First, $"{name}: no idle set");
        }
    }

    /// <summary>
    /// The town hall shows Sir Elgar's model (townhall01, the village's) and the steered member's snapshot, his frames moving within the model's sets; a town
    /// played the same turns without reading them ends on the same generator.
    /// </summary>
    [Fact]
    public void ABuildingShowsItsKeeperAndTheSnapshotWithoutTouchingTheGamesGenerator()
    {
        if (Game() is not { } game || Town(game) is not { } town || Town(game) is not { } twin)
        {
            return;
        }
        town.OpenBuilding(GameStage.TownHall);
        twin.OpenBuilding(GameStage.TownHall);
        var models = new ScreenModels(town.Files);
        var model = ModelReader.Parse(town.Files.Read("models/shopkeep/townhall01.mdl"));
        var frames = new HashSet<int>();
        for (var turn = 0; turn < 400; turn++)
        {
            town.Turn(0, 0, PointerButtons.None, TurnMs, []);
            twin.Turn(0, 0, PointerButtons.None, TurnMs, []);
            var shown = models.Of(town, TurnMs);
            var keeper = shown[ScreenModels.Keeper];
            Assert.Equal("models/shopkeep/townhall01.mdl", keeper.Model);
            Assert.True(keeper.Frame >= 0 && keeper.Frame < model.FrameCount);
            Assert.StartsWith("models/pc/", shown[ScreenModels.Body].Model, StringComparison.Ordinal);
            frames.Add(keeper.Frame);
        }
        Assert.True(frames.Count > 10, "the keeper does not move");
        Assert.Equal(twin.Random.Seed, town.Random.Seed);
    }

    /// <summary>
    /// The snapshot stands as its frame puts it: the idle set's first frame's move and turn (the model's frame records) applied after the half turn, as
    /// PCMMakeMaskSnap_ calls GraphObj_ApplyFrameTransforms_; the human male's frame 276 moves him toward the camera's side and down, so he no longer stands
    /// turned from the original's PCSNAP picture (Tools 2).
    /// </summary>
    [Fact]
    public void TheSnapshotTakesItsFramesMoveAndTurn()
    {
        if (Game() is not { } game)
        {
            return;
        }
        const string Human = "models/pc/HM.mdl";
        var model = ModelReader.Parse(new FolderGameFiles(game).Read(Human));
        var body = MemberAnimation.Picture(Human, model, MemberAnimation.FirstOf(model, MemberAnimation.IdleSet), (430f, 798f, -4392f, -10), MemberAnimation.SnapLight);
        Assert.Equal(276, body.Frame);
        var trig = WW.Core.TrigTables.Game;
        var half = trig.TurnY(WW.Core.Mat3.Identity, 512);
        var (move, turned) = WW.Runner.Walk.BodyModel.Motion(model)!.Applied(body.Frame, half, 0, trig);
        Assert.True(Math.Abs(move.X) > 20f && Math.Abs(move.Y) > 20f, $"the frame's move {move}");      // about (-28, -48, 0): to the camera's side, lower
        Assert.Equal(new SceneVec3(512f + move.X, 256f + move.Y, 1792f + move.Z), body.Position);
        Assert.Equal(new SceneMatrix(turned.M00, turned.M01, turned.M02, turned.M10, turned.M11, turned.M12, turned.M20, turned.M21, turned.M22), body.Orientation);
    }

    /// <summary>Creation shows the member being made (a human male: HM.mdl) animated, and draws nothing from the game's generator (the replay's N.6 seam stays).</summary>
    [Fact]
    public void CreationShowsTheMemberByRaceAndSex()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var files = new FolderGameFiles(game);
        var made = NewGame.Begin(files, null, _ => { }, 1);
        var twin = NewGame.Begin(files, null, _ => { }, 1);
        var models = new ScreenModels(files);
        // the creation tour's clicks: race human, sex male, the first likeness, role 0
        foreach (var (x, y) in new (short X, short Y)[] { (161, 192), (280, 244), (161, 192), (201, 244) })
        {
            made.Turn(x, y, Click, TurnMs, []);
            twin.Turn(x, y, Click, TurnMs, []);
            for (var turn = 0; turn < 45; turn++)
            {
                made.Turn(x, y, PointerButtons.None, TurnMs, []);
                twin.Turn(x, y, PointerButtons.None, TurnMs, []);
                models.Of(made.Town, TurnMs);
            }
        }
        // the model dressed as PCMSetCostume_ dresses it (its overlays after the file's name: ModelCostume)
        Assert.Equal("models/pc/HM.mdl", WW.Runner.Assets.ModelCostume.Split(models.Of(made.Town, TurnMs)[ScreenModels.Creation].Model).File, ignoreCase: true);
        Assert.Equal(twin.Town.Random.Seed, made.Town.Random.Seed);
    }

    /// <summary>
    /// The inn after the four members joined the party by their pictures (the town tour's clicks): each roster picture names its member in capitals, says
    /// "OUT ON" / "ADVENTURE" (pccrstr 81, 82) and is ghosted, and its info bar line says the member is out (pccrstr 27), as the original's capture of the
    /// town tour shows them; before, a member at the inn says its race and role, and the line offers it to the party (pccrstr 59).
    /// </summary>
    [Fact]
    public void TheInnsRosterPicturesAreTheOriginals()
    {
        if (Game() is not { } game)
        {
            return;
        }
        var roster = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "creation-tour-20261115", GameArchive.RosterFile));
        if (!File.Exists(roster))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the creation tour's roster");
            return;
        }
        var town = TownGame.Open(new FolderGameFiles(game), File.ReadAllBytes(roster), _ => { }, 1);
        RosterRules.ResetToInn(town.Roster);          // the tour's roster ends with its members in the party: back at the inn first
        town.OpenInn();
        town.Turn(0, 0, PointerButtons.None, TurnMs, []);
        var inn = town.Inn!;
        var pictures = inn.Layout.Elements.Where(e => e.Command == (int)InnCommand.Roster).ToList();
        Assert.Equal(4, pictures.Count);
        var first = pictures[0];
        var atInn = InnValues.Of(inn, town.Roster, town.Strings);
        var firstKey = $"Roster@{first.Area.Left},{first.Area.Top}";
        var member = town.Roster.Read(first.Argument);
        Assert.Equal(town.Strings.Text(1300 + member.Race).ToUpperInvariant(), atInn.Text(firstKey + ".line1"));
        Assert.Equal(town.Strings.Text(2759).Replace("%s", member.NameText, StringComparison.Ordinal), atInn.Text(firstKey + ".hover"));
        Assert.False(atInn.Images.ContainsKey($"Roster:{first.Argument}.ghost"));
        foreach (var e in pictures)
        {
            var (x, y) = ((short)((e.Area.Left + e.Area.Right) / 2), (short)((e.Area.Top + e.Area.Bottom) / 2));
            town.Turn(x, y, Click, TurnMs, []);
            for (var turn = 0; turn < 30; turn++)
            {
                town.Turn(x, y, PointerButtons.None, TurnMs, []);
            }
        }
        var values = InnValues.Of(inn, town.Roster, town.Strings);
        foreach (var e in inn.Layout.Elements.Where(e => e.Command == (int)InnCommand.Roster))
        {
            var key = $"Roster@{e.Area.Left},{e.Area.Top}";
            var name = town.Roster.Read(e.Argument).NameText;
            Assert.Equal(name.ToUpperInvariant(), values.Text(key + ".name"));
            Assert.Equal(town.Strings.Text(2781).ToUpperInvariant(), values.Text(key + ".line1"));
            Assert.Equal(town.Strings.Text(2782).ToUpperInvariant(), values.Text(key + ".line2"));
            Assert.Equal(town.Strings.Text(2727).Replace("%s", name, StringComparison.Ordinal), values.Text(key + ".hover"));
            Assert.True(values.Images.ContainsKey($"Roster:{e.Argument}.ghost"));
            Assert.Equal("portrait", values.PicturesOf(key + ".portrait").Single().Set);
        }
    }
}
