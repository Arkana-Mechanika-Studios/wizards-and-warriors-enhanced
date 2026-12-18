using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The guide's scene at a new game (Deep6GarethTown_) over the hub of the creation tour's party. Against the original's capture made with the sound off
///: guildmaster 21 says his lines in the dialog window
/// without the view's arrows, the newest at g00 and g01 as the capture shows them, and his script's EXIT ends the scene before g02 shows the hub. With his
/// voice a line stays while its speech file plays; Escape ends the scene at once. The world data gets the guide's state 31.
/// </summary>
public sealed class GuideSceneTests
{
    private const uint FrameMs = 45;
    private const int GarethState = 31, G00Ms = 1_500, G01Ms = 3_500, G02Ms = 7_500;

    // the newest two lines the capture's dialog window shows at g00 and at g01
    private static readonly string[] AtG00 =
    [
        "Gareth: I have seen visions of unspeakable horror in the night...",
        "Gareth: I fear the Prophecy of the Age has come to pass...",
    ];

    private static readonly string[] AtG01 =
    [
        "Gareth: I had a very strange dream earlier this day...",
        "Gareth: I was walking through a graveyard in the night...",
    ];

    private static (TownGame Town, GuideScene Guide)? Open(bool speechOff)
    {
        if (BuildingTests.Open() is not { } town)
        {
            return null;
        }
        town.SpeechOff = speechOff;
        town.OpenGuide();
        return (town, Assert.IsType<GuideScene>(town.Guide));
    }

    private static ScreenFrame Turn(TownGame town, params byte[] typed) => town.Turn(0, 0, PointerButtons.None, FrameMs, typed);

    [Fact]
    public void WithTheSoundOffTheGuideSaysTheCapturedLinesAndLeavesBeforeTheHubShows()
    {
        if (Open(speechOff: true) is not var (town, guide))
        {
            return;
        }
        Assert.Equal(1, town.Folder.WorldStates[GarethState]);
        var frame = Turn(town);
        Assert.Equal(ScreenKind.TownHub, frame.Kind);
        Assert.DoesNotContain(frame.ElementSpan.ToArray(), e => e.Command == (int)TownCommand.Scroll);
        var ms = (int)FrameMs;
        int? saidAtG00 = null, saidAtG01 = null;
        for (; town.Guide is not null && ms < 60_000; ms += (int)FrameMs)
        {
            Turn(town);
            saidAtG00 ??= ms >= G00Ms ? guide.Talk.Lines.Count : null;
            saidAtG01 ??= ms >= G01Ms ? guide.Talk.Lines.Count : null;
        }
        var lines = guide.Talk.Lines;
        Console.WriteLine($"the scene ended after {ms} ms, {lines.Count} lines; said at g00 {saidAtG00}, at g01 {saidAtG01}");
        Assert.Null(town.Guide);
        Assert.True(ms < G02Ms, $"the scene lasted {ms} ms");
        Assert.Equal(AtG00, lines.Skip(lines.IndexOf(AtG00[0])).Take(2));
        Assert.Equal(AtG01, lines.Skip(lines.IndexOf(AtG01[0])).Take(2));
        // the capture's newest line is the 5th at g00 and the 13th at g01; ours is at most one line on (the scene's start is not timed to the frame)
        Assert.InRange(saidAtG00!.Value, 5, 6);
        Assert.InRange(saidAtG01!.Value, 13, 14);
        Assert.Contains(Turn(town).ElementSpan.ToArray(), e => e.Command == (int)TownCommand.Scroll);
    }

    [Fact]
    public void WithHisVoiceALineStaysWhileItPlaysAndEscapeEndsTheScene()
    {
        if (Open(speechOff: false) is not var (town, guide))
        {
            return;
        }
        // the first line shown with its voice started (the speech file of guildmaster 21)
        string? first = null;
        for (var n = 0; n < 40 && first is null; n++)
        {
            Turn(town);
            first = guide.Talk.Showing;
        }
        Assert.NotNull(first);
        Assert.Contains(town.Sounds.Pending, c => c.SpeechFile is { } f && f.Contains("k21-1611wav", StringComparison.OrdinalIgnoreCase));
        Turn(town, 0x1B);
        Assert.Null(town.Guide);
        Assert.True(guide.Left);
    }

    /// <summary>
    /// v18h: the talk's message queue emptied under the line it shows (a level's load on the same globals, v18g's crash in a session) leaves the dialog idle:
    /// the scene's next turns do not fail, and it ends as before.
    /// </summary>
    [Fact]
    public void AQueueEmptiedUnderTheShownLineLeavesTheDialogIdle()
    {
        if (Open(speechOff: true) is not var (town, guide))
        {
            return;
        }
        for (var n = 0; n < 40 && guide.Talk.Showing is null; n++)
        {
            Turn(town);
        }
        Assert.NotNull(guide.Talk.Showing);
        town.Messages.Queue.Clear();
        Turn(town);
        Assert.Null(guide.Talk.Showing);
        Turn(town, 0x1B);
        Assert.Null(town.Guide);
    }
}
