using WW.Core.Sound;

namespace WW.Core.Tests.Sound;

/// <summary>Which music track plays when: the original's StartCDMusic_, StopCDMusic_ and CheckMP3Music_ over tracks of made-up lengths.</summary>
public sealed class MusicRulesTests
{
    private static MusicRules Rules(int trackMs = 0) => new(_ => trackMs);

    // pumps until the rules ask for something; the milliseconds that took and the request
    private static (int Ms, MusicCue Cue) Until(MusicRules rules, int frameMs, bool inWorld, int spoke)
    {
        for (var ms = frameMs; ms < 1_000_000; ms += frameMs)
        {
            rules.Pump(frameMs, inWorld, spoke);
            if (rules.Take() is { Action: not MusicCueAction.None } cue)
            {
                return (ms, cue);
            }
        }
        throw new InvalidOperationException("no request");
    }

    /// <summary>The start plays daytime1; not started, nothing is ever asked.</summary>
    [Fact]
    public void TheStartPlaysDaytime()
    {
        var rules = Rules();
        rules.Pump(5000, inWorld: false, spoke: 0);
        rules.Pump(5000, inWorld: false, spoke: 0);
        Assert.Equal(default, rules.Take());
        rules.Start();
        Assert.Equal(new MusicCue(MusicCueAction.Play, 0), rules.Take());
    }

    /// <summary>Outside the world a track follows the last one's end after five seconds: daytime1 again. The pump that ends a track begins the wait, the one that reaches it plays.</summary>
    [Fact]
    public void OutsideTheWorldDaytimeComesBackAfterFiveSeconds()
    {
        var rules = Rules(trackMs: 1000);
        rules.Start();
        rules.Take();
        var (ms, cue) = Until(rules, 40, inWorld: false, spoke: 3);
        Assert.Equal(new MusicCue(MusicCueAction.Play, 0), cue);
        Assert.Equal(1000 + 5000 - 40, ms);                 // the pump that ends the track counts its 40 ms in the wait
    }

    /// <summary>In the world the wait is two minutes, and the spoke's track follows, then track 1 (spoke 1's eerie1, then intense1, then eerie1 again).</summary>
    [Fact]
    public void InTheWorldTheSpokesTrackComesAfterTwoMinutes()
    {
        var rules = Rules();
        rules.Start();
        rules.Take();
        var (ms, cue) = Until(rules, 50, inWorld: true, spoke: 1);
        Assert.Equal(new MusicCue(MusicCueAction.Play, 4), cue);
        Assert.Equal(120000, ms);
        Assert.Equal(1, Until(rules, 50, inWorld: true, spoke: 1).Cue.Track);
        Assert.Equal(4, Until(rules, 50, inWorld: true, spoke: 1).Cue.Track);
    }

    /// <summary>Each spoke's alternation, as CheckMP3Music_'s switch has it; a spoke of no group keeps the last track.</summary>
    [Theory]
    [InlineData(0, 0, 6)]
    [InlineData(11, 6, 0)]
    [InlineData(8, 0, 4)]
    [InlineData(7, 2, 1)]
    [InlineData(9, 1, 3)]
    [InlineData(10, 5, 1)]
    [InlineData(12, 3, 7)]
    [InlineData(13, 5, 5)]
    public void EachSpokeAlternatesItsTrack(int spoke, int last, int next) => Assert.Equal(next, MusicRules.NextInWorld(spoke, last));

    /// <summary>A wait begun outside the world goes on in the world with what was left (not two minutes), and outside the world the last track is reset to 0.</summary>
    [Fact]
    public void AWaitCarriesOverIntoTheWorld()
    {
        var rules = Rules();
        rules.Start();
        rules.Take();
        rules.Pump(100, inWorld: false, spoke: 0);
        rules.Pump(1000, inWorld: false, spoke: 0);
        Assert.Equal(3900, rules.SilenceMs);
        var (ms, cue) = Until(rules, 100, inWorld: true, spoke: 0);
        Assert.Equal(3900, ms);
        Assert.Equal(6, cue.Track);
    }

    /// <summary>The stop asks the music to stop, ends the waits, and nothing more is asked until the next start; a stop before any start asks nothing.</summary>
    [Fact]
    public void TheStopEndsTheMusic()
    {
        var rules = Rules();
        rules.Stop();
        Assert.Equal(default, rules.Take());
        rules.Start();
        rules.Stop();
        Assert.Equal(MusicCueAction.Stop, rules.Take().Action);
        rules.Pump(200000, inWorld: true, spoke: 1);
        Assert.Equal(default, rules.Take());
    }

    /// <summary>With the music off (the original's -QM) nothing plays.</summary>
    [Fact]
    public void OffNothingPlays()
    {
        var rules = new MusicRules(_ => 0) { Enabled = false };
        rules.Start();
        rules.Pump(200000, inWorld: true, spoke: 1);
        Assert.Equal(default, rules.Take());
    }
}
