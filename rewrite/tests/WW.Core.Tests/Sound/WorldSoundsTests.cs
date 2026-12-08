using WW.Core.Sound;

namespace WW.Core.Tests.Sound;

/// <summary>The world's sounds: requests by number, a creature's placed sound, the ambient slots waiting for their sound's length.</summary>
public sealed class WorldSoundsTests
{
    private static readonly Mat3 FacingZ = new(1f, 0f, 0f, 0f, 1f, 0f, 0f, 0f, 1f);

    /// <summary>A number outside the sound list's 1,024 plays nothing; a creature's sound is placed at it.</summary>
    [Fact]
    public void RequestsOutsideTheListAreDropped()
    {
        var cues = new SoundCues();
        var world = new WorldSounds(cues, (_, _) => new Vec3(0f, 0f, 0f), _ => 100);
        world.Play(1024);
        world.Point(-1, new Vec3(0f, 0f, 0f));
        Assert.Empty(cues.Take());
        world.Creature(70, 2);
        var cue = cues.Take().Single();
        Assert.Equal((70, CueVolume.Effect), (cue.Sound, cue.Heard));
    }

    /// <summary>An ambient slot plays when its clock runs out, and again only once its sound's length has passed.</summary>
    [Fact]
    public void AnAmbientSlotWaitsForItsSound()
    {
        var cues = new SoundCues();
        var world = new WorldSounds(cues, (_, _) => null, _ => 20000);
        var day = new AmbientFrame(16, 2, 0, false, new Vec3(0f, 0f, 0f));
        world.Listen(default, FacingZ, 0);
        world.Ambients(day, underwater: false);
        Assert.Equal(2, cues.Take().Count(c => c.Action == CueAction.Play && c.Heard == CueVolume.Ambient));
        var played = 0;
        for (var t = 16; t < 19000; t += 16)
        {
            world.Listen(default, FacingZ, 16);
            world.Ambients(day, underwater: false);
            played += cues.Take().Count(c => c.Action == CueAction.Play);
        }
        Assert.Equal(0, played);
        world.Listen(default, FacingZ, 11000);
        world.Ambients(day with { FrameMs = 7000 }, underwater: false);
        Assert.Equal(2, cues.Take().Count(c => c.Action == CueAction.Play));
    }

    /// <summary>The bell strikes the hour's strokes more than 1,500 ms apart, from its tower, at the ambient volume.</summary>
    [Fact]
    public void TheBellStrikesEveryOneAndAHalfSeconds()
    {
        var cues = new SoundCues();
        var world = new WorldSounds(cues, (_, _) => null, _ => 100);
        var left = 3;
        var last = 0;
        var strokes = new List<int>();
        for (var clock = 0; clock <= 6000; clock += 100)
        {
            world.Listen(default, FacingZ, 100);
            left = left > 0 ? world.Toll(left, ref last, world.BellClock) : 0;
            strokes.AddRange(cues.Take().Where(c => c.Sound == 15 && c.Heard == CueVolume.Ambient).Select(_ => clock));
        }
        Assert.Equal(new[] { 0, 1600, 3200 }, strokes);
        Assert.Equal(0, left);
    }
}
