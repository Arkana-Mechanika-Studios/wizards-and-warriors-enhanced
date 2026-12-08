using WW.Content.Movies;

namespace WW.Content.Tests.Movies;

/// <summary>The Bink audio decoder against the game's own player: every sample of the three sound tracks of the two movies.</summary>
public sealed class BinkAudioTests
{
    /// <summary>
    /// A whole track decodes to the player's samples: as many per frame, and each the player's number or one step from it (the player's transform works
    /// in single precision, ours in double, so a sample at a rounding edge falls to either side); at least 999 of 1,000 are the same number. A step is 1,
    /// or 256 for the track the player gives cut to 8 bits (the event movie's stereo track).
    /// </summary>
    [Theory]
    [InlineData("intro", 0)]
    [InlineData("book", 0)]
    [InlineData("book", 1)]
    public void ATracksSamplesAreThePlayers(string movie, int track)
    {
        if (BinkReference.Open(movie, nameof(ATracksSamplesAreThePlayers)) is not var (file, reference))
        {
            return;
        }
        using (file)
        {
            var audio = new BinkAudio(file.Tracks[track], file.What);
            var sixteenBit = file.Tracks[track].SixteenBit;
            var (players, perFrame, step) = (reference.Sound(track, sixteenBit), reference.SoundBytesPerFrame(track), sixteenBit ? 1 : 256);
            var (at, same, worst, worstAt) = (0, 0L, 0, 0);
            for (var frame = 0; frame < file.FrameCount; frame++)
            {
                var samples = audio.Decode(file.ReadFrame(frame).Sound[track].Span);
                Assert.True(samples.Length * (sixteenBit ? 2 : 1) == perFrame[frame], $"{movie} track {track} frame {frame}: {samples.Length} samples, the player's {perFrame[frame]} bytes");
                for (var i = 0; i < samples.Length; i++, at++)
                {
                    var difference = Math.Abs(samples[i] - players[at]);
                    same += difference == 0 ? 1 : 0;
                    (worst, worstAt) = difference > worst ? (difference, at) : (worst, worstAt);
                }
            }
            Assert.Equal(players.Length, at);
            Assert.True(worst <= step, $"{movie} track {track}: sample {worstAt} differs by {worst}; {same} of {at} are the same");
            Assert.True(same > at * 0.999, $"{movie} track {track}: only {same} of {at} samples are the same");
        }
    }
}
