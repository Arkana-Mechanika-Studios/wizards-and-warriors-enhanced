using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>The game options' difficulty reaches the creatures a save's level restores: their experience is the template's scaled (easy four fifths, hard five quarters).</summary>
public sealed class OptionsDifficultyTests
{
    [Fact]
    public void ARestoredCreaturesExperienceFollowsTheDifficulty()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        int[] Experience(int difficulty)
        {
            var creatures = new WalkGame(LevelLoader.WithDifficulty(start, difficulty)).World.Creatures;
            return [.. Enumerable.Range(0, creatures.Count).Select(slot => creatures[slot].ExperienceValue)];
        }
        var (easy, normal, hard) = (Experience(0), Experience(1), Experience(2));
        var scaled = 0;
        for (var i = 0; i < normal.Length; i++)
        {
            if (normal[i] > 6)
            {
                Assert.True(hard[i] == (5 * normal[i] / 4) || hard[i] == normal[i], $"slot {i}");
                Assert.True(easy[i] == (4 * normal[i] / 5) || easy[i] == normal[i], $"slot {i}");
                scaled += hard[i] != normal[i] ? 1 : 0;
            }
        }
        Assert.True(scaled > 0, "no creature of the fixture's level is scaled by the difficulty");
    }
}
