using WW.Core.Composition;
using WW.Core.Sound;
using WW.Core.Speech;

namespace WW.Core.Tests.Sound;

/// <summary>Speech is heard from the speaker's head ('C' and 'P' lines, type 7) and from nowhere ('K' and 'N', type 8), as the original's queue plays it.</summary>
public sealed class SpeechPlacementTests
{
    private const string Npc = "S/001-1611wav/EC000700_001.wav";
    private const string BigNpc = "S/019-1611wav/EC000700_019.wav";
    private const string Guild = "S/K00-1611wav/EK000700_000.wav";
    private static readonly SpeechFolders Folders = new("N/", "S/");
    private static readonly Mat3 Facing = new(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f);

    private static (SpeechQueue Queue, SoundCues Cues) Setup(short species, Vec3 speakerAt, params string[] files)
    {
        var cues = new SoundCues();
        var stage = new SoundStage(cues, (_, _) => speakerAt, _ => 100);
        stage.Update(default, Facing, 0);
        var driver = new WalkSpeechDriver(files.Contains, _ => 100, cues, stage, _ => (1000f, species));
        return (new SpeechQueue(driver, _ => species, Folders), cues);
    }

    /// <summary>An NPC's line far away is quieter (and panned); a big creature's line (model 0x13) loses no volume with distance.</summary>
    [Fact]
    public void AnNpcLineIsHeardFromItsHead()
    {
        var far = new Vec3(20000f, 0f, 20000f);
        var (queue, cues) = Setup(1, far, Npc);
        queue.Queue(1, 7, SpeechQueue.Npc);
        queue.Check();
        var cue = cues.Take().Single(c => c.Action == CueAction.Play);
        Assert.Equal((Npc, CueVolume.Speech), (cue.SpeechFile, cue.Heard));
        Assert.True(cue.Volume < -1000 && cue.Pan != 0, $"volume {cue.Volume} pan {cue.Pan}");

        var (bigQueue, bigCues) = Setup(0x13, far, BigNpc);
        bigQueue.Queue(1, 7, SpeechQueue.Npc);
        bigQueue.Check();
        var big = bigCues.Take().Single(c => c.Action == CueAction.Play);
        Assert.Equal(0, big.Volume);
        Assert.NotEqual(0, big.Pan);
    }

    /// <summary>A guildmaster's line is centred at full volume.</summary>
    [Fact]
    public void AGuildmastersLineHasNoPlace()
    {
        var (queue, cues) = Setup(1, new Vec3(20000f, 0f, 20000f), Guild);
        queue.Queue(6, 7, SpeechQueue.Guildmaster);
        queue.Check();
        var cue = cues.Take().Single(c => c.Action == CueAction.Play);
        Assert.Equal((0, 0), (cue.Volume, cue.Pan));
    }
}
