using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>The scripted walk's host options: <c>--effect KIND@FRAME[:SPELL]</c> and <c>--answer FRAME:N</c> become the scripted walk's effects and answer keys.</summary>
// new: the hosts' parsing of the walk options (no original counterpart)
public sealed class ScriptedWalkOptionsTests
{
    /// <summary>Effects parse with and without a spell (-1 then); no text gives none.</summary>
    [Fact]
    public void EffectsParse()
    {
        Assert.Equal([(60u, 46, 1013), (300u, 43, -1)], WalkScript.ParseEffects("46@60:1013,43@300"));
        Assert.Empty(WalkScript.ParseEffects(null));
    }

    /// <summary>An answer key goes down at its frame only, with the answer's number in MouseX.</summary>
    [Fact]
    public void AnAnswerKeyCarriesItsNumber()
    {
        var answers = ScriptedClick.ParseAll("400:2");
        var at = WalkScript.For(400, [], null, idle: true, answers: answers);
        // a click on the second answer's line (was the answer key with its number)
        var line = WW.Core.Screens.ClassicInterface.Answer(1, 2);
        Assert.True(at.Pointer.HasFlag(PointerButtons.LeftPressed));
        Assert.True(line.Holds(at.MouseX, at.MouseY));
        Assert.False(WalkScript.For(401, [], null, idle: true, answers: answers).Pointer.HasFlag(PointerButtons.LeftPressed));
    }
}
