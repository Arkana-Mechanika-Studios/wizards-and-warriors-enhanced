using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.RuleSets;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// A level starts in time-phase when the settings ask (the default, as the original's single play: InitSpoke_), in real time when they do not, and as it was
/// without options (a replay). On the fixture save100-game00; without the game folder or the fixture the test reports NOT RUN.
/// </summary>
// new: tests WalkGame.LevelStarts and the settings' StartInTimePhase (planned.md, "Time-phase by default")
public sealed class TimePhaseStartTests
{
    private const string OnLevel0 = "save100-game00.sav";

    [Fact]
    public void ALevelStartsInTimePhaseUnlessTheSettingsSayRealTime()
    {
        foreach (var (timePhase, expected) in new[] { (true, true), (false, false) })
        {
            if (Loaded() is not { } walk)
            {
                return;
            }
            walk.Options = new Menus.GameSettings().RuleInputs() with { StartInTimePhase = timePhase };
            Assert.False(walk.World.Time.TurnBased);      // setting the options alone keeps the options' real time, as a change in the settings does
            walk.LevelStarts();
            Assert.Equal(expected, walk.World.Time.TurnBased);
        }
        if (Loaded() is { } replayed)
        {
            replayed.LevelStarts();                        // no options: a replay's world is left as it is
            Assert.False(replayed.World.Time.TurnBased);
        }
    }

    [Fact]
    public void TheDefaultSettingIsTimePhaseAndScriptedRunsStartInRealTime()
    {
        var settings = new Menus.GameSettings();
        Assert.True(settings.Gameplay.StartInTimePhase);
        Assert.True(settings.RuleInputs().StartInTimePhase);
        Assert.False(settings.ForScriptedRun().RuleInputs().StartInTimePhase);
    }

    private static WalkGame? Loaded()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", OnLevel0));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: TimePhaseStartTests needs the game folder and fixtures/{OnLevel0}");
            return null;
        }
        var files = new FolderGameFiles(folder);
        var bytes = File.ReadAllBytes(path);
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(bytes) with { GameRules = GameRules.Classic }, files) with { SaveBytes = bytes });
    }
}
