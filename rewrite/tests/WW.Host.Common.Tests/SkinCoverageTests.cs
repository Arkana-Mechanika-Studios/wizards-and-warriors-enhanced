using WW.Core.Screens;
using WW.Host.Common.Ui;

namespace WW.Host.Common.Tests;

/// <summary>
/// The classic skin has a rule for every command a screen's rules can put on that screen, so no element a player can meet is drawn as the painter's plain
/// grey box with its label: the screens' check (ScreenTourTests) finds such a box only on the tour's stops, this one also where no stop reaches (a guild's
/// answers in a building, the level-up ball before Scroll 1's follow-up). The balls and arrows whose rules are by argument are checked by argument.
/// No game files needed.
/// </summary>
// new: no original counterpart; a check of the skin's data
public sealed class SkinCoverageTests
{
    // the commands no layout registers: the save screen's Delete (the original never registers it: SaveLoadScreen's STAND-IN)
    private static readonly HashSet<string> Unregistered = ["SaveLoad.Delete"];

    public static TheoryData<string, Type> Screens => new()
    {
        { "MemberSheet", typeof(SheetCommand) }, { "TownHub", typeof(TownCommand) }, { "Creation", typeof(CreationCommand) }, { "Inn", typeof(InnCommand) },
        { "Building", typeof(BuildingCommand) }, { "Request", typeof(RequestCommand) }, { "Graveyard", typeof(GraveCommand) }, { "SaveLoad", typeof(SaveLoadCommand) },
    };

    /// <summary>Every command of a screen has a rule there (or the screen a rule for every command).</summary>
    [Theory]
    [MemberData(nameof(Screens))]
    public void EveryCommandOfAScreenHasARule(string screen, Type commands)
    {
        var rules = Skin.Classic.Screen(screen).Elements;
        var missing = Enum.GetNames(commands).Where(c => c != "None" && !Unregistered.Contains($"{screen}.{c}"))
            .Where(c => !rules.Any(r => r.Command == "*" || r.Command.Equals(c, StringComparison.OrdinalIgnoreCase))).ToList();
        Assert.True(missing.Count == 0, $"{screen}: no rule for {string.Join(", ", missing)}");
    }

    /// <summary>The rules by argument: the sheet's five status balls and four scroll arrows, the level-up's two arrows on creation's page.</summary>
    [Fact]
    public void EveryBallAndArrowHasItsRule()
    {
        var sheet = Skin.Classic.Screen("MemberSheet");
        Assert.All(Enumerable.Range(0, SheetPanel.BallOperation.Length), b => Assert.NotNull(sheet.Rule(nameof(SheetCommand.StatusBall), b, "Button")));
        Assert.All(Enumerable.Range(0, 4), a => Assert.NotNull(sheet.Rule(nameof(SheetCommand.ListScroll), a, "Button", 4)));
        Assert.All(Enumerable.Range(0, 2), a => Assert.NotNull(Skin.Classic.Screen("Creation").Rule(nameof(CreationCommand.Scroll), a, "Button")));
    }
}
