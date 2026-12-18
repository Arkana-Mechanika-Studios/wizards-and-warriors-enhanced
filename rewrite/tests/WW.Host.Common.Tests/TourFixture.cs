using WW.TestSupport;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Host.Common.Tests;

/// <summary>The tour's stops over the game folder and the fixtures (the screens' check and the HD text's checks walk the same screens).</summary>
// new: no original counterpart; a check of the drawing
internal static class TourFixture
{
    /// <summary>The game folder and the fixtures folder beside it, or null (and why) when either is missing.</summary>
    public static (DirectoryGameFiles Files, string Fixtures)? Folders(out string why)
    {
        why = "";
        var game = TestSettings.GameFolder();
        if (game is null || !Directory.Exists(game))
        {
            why = "WW_GAME_DIR";
            return null;
        }
        var fixtures = Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures"));
        if (!File.Exists(Path.Combine(fixtures, "creation-roster.dat")) || !File.Exists(Path.Combine(fixtures, "save100-game00.sav")))
        {
            why = $"the fixtures creation-roster and save100-game00 in {fixtures}";
            return null;
        }
        return (new DirectoryGameFiles(game), fixtures);
    }

    /// <summary>
    /// Every stop of the tour: our menus, the front end and options, creation, the multiplayer's screens, the towns, the load screen, the world, its fight, trap and talk, reading,
    /// level-up; our own words in the given words (a language pack's, as the host gives them; none: English), the journal's pages laid out in
    /// <paramref name="journal"/> (a language pack's words, as the host gives them; none: the English), the options book's page of ours laid out by
    /// <paramref name="bookWidth"/> (a pack's painter's measure, as the host gives it; none: the original-style places).
    /// </summary>
    public static IEnumerable<TourStop> Stops(DirectoryGameFiles files, string fixtures, MenuTexts? texts = null, Func<string, bool, int, IReadOnlyList<string>>? journal = null,
        Func<string, int>? bookWidth = null)
    {
        var (roster, save) = (Path.Combine(fixtures, "creation-roster.dat"), Path.Combine(fixtures, "save100-game00.sav"));
        return ScreenTour.Menus(new GameSettings(), new MenuLayout(), texts)
            .Concat(ScreenTour.Front(files)).Concat(ScreenTour.Options(files, texts, bookWidth))
            .Concat(ScreenTour.Creation(files))
            .Concat(ScreenTour.Multiplayer(MultiplayerWords.OfFiles(files, texts ?? MenuTexts.English), new MenuLayout()))
            .Concat(ScreenTour.Town(() => TownGame.Open(files, File.ReadAllBytes(roster), _ => { }, 1)))
            .Concat(ScreenTour.Brimloch(() => TownGame.Open(files, File.ReadAllBytes(roster), _ => { }, 1)))
            .Concat(ScreenTour.Load(files, new MemorySaveFolder(new Dictionary<int, byte[]> { [0] = File.ReadAllBytes(save) }, new DateTime(2026, 11, 17))))
            .Concat(ScreenTour.World(() => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(save), files)) { JournalWords = journal }))
            .Concat(ScreenTour.Fight(() => new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(File.ReadAllBytes(save), files), ScreenTour.BesideTheSpider))))
            .Concat(ScreenTour.Trap(place => new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(File.ReadAllBytes(save), files), place))))
            .Concat(ScreenTour.Talk(place => new WalkGame(LevelLoader.Placed(LevelLoader.LoadSave(File.ReadAllBytes(save), files), place))))
            .Concat(ScreenTour.Reading(() => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(fixtures, ScreenTour.ReadFixture)), files))))
            .Concat(ScreenTour.LevelUp(() => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(fixtures, ScreenTour.LevelUpFixture)), files)),
                () => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(fixtures, ScreenTour.CasterLevelUpFixture)), files))))
            .Concat(ScreenTour.Scrolled(() => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(save), files)),
                () => new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(Path.Combine(fixtures, ScreenTour.LevelUpFixture)), files))));
    }
}

/// <summary>
/// The tours that walk the whole screen tour beside the HD text's (each loads the towns and a level many times, about 2 GB at its peak): they run one
/// after the other, so the test host holds one tour besides the HD text's at a time instead of four (a full run's peak was 7.9 GB).
/// </summary>
[CollectionDefinition("tours")]
public sealed class ToursCollection;
