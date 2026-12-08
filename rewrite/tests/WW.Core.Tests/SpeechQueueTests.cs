using WW.Core.Speech;
using WW.Core.Composition;

namespace WW.Core.Tests;

/// <summary>
/// The speech queue's talk bits through a line's life, over the walk's driver: with the sound off (the oracle's runs) each found
/// segment ends at the next step; with the sound on it plays for its play time. The function tests (fq_cs_specs_replay5) compare the rules with the original.
/// </summary>
public sealed class SpeechQueueTests
{
    private const int Npc = 18, Species = 1;
    private static readonly SpeechFolders Folders = new("N/", "S/");

    /// <summary>Sound off: segment 0 found sets the bit to 1, the next step -2 (segment 1 next), then segment 1 is missing: the bit is 0 and the line leaves.</summary>
    [Fact]
    public void WithTheSoundOffEachSegmentLastsOneStep()
    {
        var (queue, _) = Queue(soundOff: true, "S/001-1611wav/EC000700_001.wav");
        queue.Queue(Npc, 7, SpeechQueue.Npc);
        queue.Check();
        Assert.Equal(SpeechQueue.Playing, queue.TalkBit(Npc));
        queue.Check();
        Assert.Equal(SpeechQueue.BetweenSegments, queue.TalkBit(Npc));
        Assert.Equal(1, queue[0].Segment);
        queue.Check();
        Assert.Equal(SpeechQueue.Silent, queue.TalkBit(Npc));
        Assert.Equal(0, queue.Count);
    }

    /// <summary>A line with no file at all leaves at once with the bit -1: the dialog times it by its length.</summary>
    [Fact]
    public void ALineWithNoFileIsTimed()
    {
        var (queue, _) = Queue(soundOff: true);
        queue.Queue(Npc, 7, SpeechQueue.Npc);
        queue.Check();
        Assert.Equal(SpeechQueue.NoFile, queue.TalkBit(Npc));
        Assert.Equal(0, queue.Count);
    }

    /// <summary>Sound on: the segment plays for its play time (100 ms) in frame time; the narrator's page follows the segments.</summary>
    [Fact]
    public void WithTheSoundOnASegmentPlaysForItsTime()
    {
        var (queue, driver) = Queue(soundOff: false, "N/000-1611wav/EN000042_000.wav");
        queue.Queue(SpeechQueue.NarratorSpeaker, 42, SpeechQueue.Narrator);
        queue.Check();
        Assert.Equal(0, queue.NarratorPage);
        driver.Advance(60);
        queue.Check();
        Assert.Equal(SpeechQueue.Playing, queue.TalkBit(SpeechQueue.NarratorSpeaker));
        driver.Advance(60);
        queue.Check();
        Assert.Equal(SpeechQueue.BetweenSegments, queue.TalkBit(SpeechQueue.NarratorSpeaker));
        Assert.Equal(1, queue.NarratorPage);
        queue.Check();
        Assert.Equal(SpeechQueue.Silent, queue.TalkBit(SpeechQueue.NarratorSpeaker));
        Assert.Equal(-1, queue.NarratorPage);
    }

    /// <summary>A speaker already playing holds its next line back.</summary>
    [Fact]
    public void ASpeakerSpeaksOneLineAtATime()
    {
        var (queue, _) = Queue(soundOff: false, "S/001-1611wav/EC000700_001.wav", "S/001-1611wav/EC000800_001.wav");
        queue.Queue(Npc, 7, SpeechQueue.Npc);
        queue.Queue(Npc, 8, SpeechQueue.Npc);
        queue.Check();
        Assert.Equal(3, queue[0].Op);
        Assert.Equal(0, queue[1].Op);
        Assert.Equal(-1, queue[1].Handle);
    }

    private static (SpeechQueue Queue, WalkSpeechDriver Driver) Queue(bool soundOff, params string[] files)
    {
        var driver = new WalkSpeechDriver(files.Contains, _ => 100) { SoundOff = soundOff };
        return (new SpeechQueue(driver, _ => Species, Folders), driver);
    }
}
