using WW.Core.RuleSets;
using WW.Runner.Menus;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The settings' two rules rows: "Rules for new games" steps the file's <c>rules</c> (Fixed by default, an unknown value reported and replaced); "Rules for
/// this game" shows the game's rules and, asked once, switches them (or says why not); any other key keeps them.
/// </summary>
// new: tests SettingRows' and SettingsMenu's rules rows
public sealed class RulesSettingsTests
{
    private static int Gameplay => SettingRows.Pages.ToList().IndexOf("Gameplay");

    [Fact]
    public void RulesForNewGamesStepsBetweenFixedAndClassic()
    {
        var menu = new SettingsMenu(new GameSettings());
        menu.Do(MenuCommand.Tab, Gameplay);
        var row = menu.Rows.ToList().FindIndex(r => r.Label == SettingRows.RulesForNewGames);
        Assert.Equal("Fixed", menu.Rows[row].Value(menu.Draft));
        Assert.Equal(RulePreset.Fixed, menu.Draft.RulesForNewGames().Preset);
        menu.Do(MenuCommand.Increase, row);
        Assert.Equal(("classic", "Classic"), (menu.Draft.Rules, menu.Rows[row].Value(menu.Draft)));
        Assert.Equal(RulePreset.Classic, menu.Draft.RulesForNewGames().Preset);
        Assert.Equal("fixed", SettingRows.Defaults(menu.Draft, Gameplay).Rules);
        Assert.DoesNotContain(menu.Rows, r => r.Label == SettingRows.RulesForThisGame);        // no game: no row of its rules
    }

    [Fact]
    public void AnUnknownRulesValueIsReportedAndFixedIsUsed()
    {
        var valid = new GameSettings { Rules = "restored" }.Validated(out var problems);
        Assert.Equal("fixed", valid.Rules);
        Assert.Contains(problems, p => p.Contains("rules", StringComparison.Ordinal));
        Assert.Equal("classic", new GameSettings { Rules = "Classic" }.Validated(out _).Rules);
    }

    [Fact]
    public void RulesForThisGameAsksOnceThenSwitches()
    {
        var game = new Game();
        var switched = new List<string>();
        var menu = new SettingsMenu(new GameSettings(), game) { RulesSwitched = switched.Add };
        menu.Do(MenuCommand.Tab, Gameplay);
        var row = menu.Rows.ToList().FindIndex(r => r.Label == SettingRows.RulesForThisGame);
        Assert.Equal(SettingRows.RulesForNewGames, menu.Rows[row - 1].Label);
        Assert.Equal("Classic", menu.Rows[row].Value(menu.Draft));
        menu.Do(MenuCommand.Increase, row);
        Assert.Equal(RulePreset.Fixed, menu.Asked);
        Assert.StartsWith("Switch this game to Fixed?", menu.Line);
        Assert.Empty(game.Switches);
        menu.Press(MenuKey.Enter);                                                          // the answer
        Assert.Equal([RulePreset.Fixed], game.Switches);
        Assert.Equal(["fixed"], switched);
        Assert.Equal("switched to Fixed", menu.Line);
        Assert.Equal("Fixed", menu.Rows[row].Value(menu.Draft));
        Assert.False(menu.Changed);                                                         // the game's rules are not a setting of the file
    }

    [Fact]
    public void AnyOtherKeyKeepsTheRulesAndARefusalIsSaid()
    {
        var game = new Game();
        var menu = new SettingsMenu(new GameSettings(), game);
        menu.Do(MenuCommand.Tab, Gameplay);
        var row = menu.Rows.ToList().FindIndex(r => r.Label == SettingRows.RulesForThisGame);
        menu.Do(MenuCommand.Increase, row);
        menu.Press(MenuKey.Down);
        Assert.Null(menu.Asked);
        Assert.Equal("The game keeps its rules.", menu.Line);
        Assert.Empty(game.Switches);
        game.Refusal = "Not in a fight.";
        menu.Do(MenuCommand.Decrease, row);
        Assert.Null(menu.Asked);
        Assert.Equal("Not in a fight.", menu.Line);
    }

    // a game whose rules the menu switches: it records each switch
    private sealed class Game : IGameRules
    {
        public GameRules Rules { get; private set; } = GameRules.Classic;

        public string? Refusal { get; set; }

        public List<RulePreset> Switches { get; } = [];

        public string? RulesRefusal(MenuTexts? texts = null) => Refusal;

        public string SwitchRules(RulePreset preset, MenuTexts? texts = null)
        {
            Switches.Add(preset);
            Rules = GameRules.Of(preset);
            return $"switched to {preset}";
        }
    }
}
