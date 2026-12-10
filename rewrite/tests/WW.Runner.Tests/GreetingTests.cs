using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Runner.Screens;
using WW.HostApi;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// A building's greeting, over the creation tour's party in the armory (Smitty, GM 3): a click
/// on the dialog window or Space fast-forwards the lines in both modes (the same lines in the history, the script run to its end, the input free in a few
/// turns); in Fixed a member switch does not repeat the opening greeting, and a switch back says nothing the member was told during the visit (switch 171).
/// </summary>
// new: tests BuildingTalk.FastForward and the Fixed greeting rule (orig: GMGreet_, CheckBlockInput_)
public sealed class GreetingTests
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const uint FrameMs = 45;
    private const short PortraitX = 590, WindowX = 300, WindowY = 420;

    // the lines said from a building's opening (or a switch) until its talk is quiet, and the turns it took
    private static (List<string> Lines, int Turns) Said(TownGame town, int from, Func<int, (short X, short Y, PointerButtons B, byte[] Typed)>? input = null)
    {
        var talk = town.Building!.Talk;
        var turns = 0;
        for (; turns < 2000 && (turns < 2 || talk.Queued || talk.Blocked > 0); turns++)
        {
            var (x, y, b, typed) = input?.Invoke(turns) ?? (0, 0, PointerButtons.None, []);
            town.Turn(x, y, b, FrameMs, typed);
        }
        return ([.. talk.Lines.Skip(from)], turns);
    }

    [Fact]
    public void AClickOrAKeyFastForwardsTheLinesInBothModes()
    {
        if (BuildingTests.Open() is not { } plain)
        {
            return;
        }
        plain.OpenBuilding(GameStage.Armory);
        var (lines, turns) = Said(plain, 0);
        Assert.True(lines.Count >= 2, "the greeting said too little");
        foreach (var (rules, key) in new[] { (GameRules.Classic, false), (GameRules.Classic, true), (GameRules.Fixed, false) })
        {
            var town = BuildingTests.Open()!;
            town.Rules = () => rules;
            town.OpenBuilding(GameStage.Armory);
            var (hurried, quick) = Said(town, 0, t => t != 1 ? (0, 0, PointerButtons.None, []) : key ? (0, 0, PointerButtons.None, [(byte)' ']) : (WindowX, WindowY, Click, []));
            Assert.Equal(lines, hurried);
            Assert.True(quick < turns / 2, $"fast-forward took {quick} turns, the lines read {turns}");
        }
    }

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void FixedSaysTheOpenerOnceAndNothingTwiceToAMember(RulePreset preset)
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        town.Rules = () => GameRules.Of(preset);
        town.OpenBuilding(GameStage.Armory);
        var (first, _) = Said(town, 0);
        var opener = first[0];
        var count = town.Building!.Talk.Lines.Count;
        var (second, _) = Said(town, count, t => t == 0 ? (PortraitX, 120, Click, []) : (0, 0, PointerButtons.None, []));
        count = town.Building.Talk.Lines.Count;
        var (third, _) = Said(town, count, t => t == 0 ? (PortraitX, 40, Click, []) : (0, 0, PointerButtons.None, []));
        if (preset == RulePreset.Classic)
        {
            Assert.Equal(opener, second[0]);
            Assert.Equal(opener, third[0]);
            return;
        }
        Assert.DoesNotContain(opener, second);
        Assert.Empty(third);
    }
}
