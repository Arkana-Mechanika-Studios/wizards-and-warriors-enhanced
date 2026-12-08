using WW.Content.Movies;

namespace WW.Content.Tests.Movies;

/// <summary>The Bink video decoder against the game's own player: the container's head, and every frame's planes of both movies.</summary>
public sealed class BinkVideoTests
{
    /// <summary>The heads of the game's two movies: the sizes, frame counts, rates and sound tracks the player reports.</summary>
    [Theory]
    [InlineData("intro", 3899, 30, 1, new[] { 22050 }, new[] { false }, new[] { true })]
    [InlineData("book", 4902, 2997, 100, new[] { 11025, 11025 }, new[] { false, true }, new[] { true, false })]
    public void TheHeadIsRead(string movie, int frames, int dividend, int divider, int[] rates, bool[] stereo, bool[] sixteenBit)
    {
        if (BinkReference.Open(movie, nameof(TheHeadIsRead)) is not var (file, reference))
        {
            return;
        }
        using (file)
        {
            Assert.Equal((320, 240, frames, dividend, divider), (file.Width, file.Height, file.FrameCount, file.RateDividend, file.RateDivider));
            Assert.Equal(frames, reference.FrameCount);
            Assert.Equal(rates, file.Tracks.Select(t => t.SampleRate));
            Assert.Equal(stereo, file.Tracks.Select(t => t.Stereo));
            Assert.Equal(sixteenBit, file.Tracks.Select(t => t.SixteenBit));
            Assert.Equal(Enumerable.Range(0, rates.Length), file.Tracks.Select(t => (int)t.Id));
            Assert.True(file.IsKeyFrame(0));
            Assert.DoesNotContain(Enumerable.Range(1, frames - 1), file.IsKeyFrame);
        }
    }

    /// <summary>
    /// Every frame of both movies decodes to the planes the game's player decodes, sample for sample, and to the colours of the player's 32-bit picture,
    /// pixel for pixel: each frame's planes and picture hash as the player's, and the dumped frames (the first three, the last, and some between) are
    /// compared whole to say where a difference lies. The player's 16-bit picture (the game's own screens) is the same colours cut to 5, 6 and 5 bits.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Theory]
    [InlineData("intro")]
    [InlineData("book")]
    public void EveryFrameIsThePlayers(string movie)
    {
        if (BinkReference.Open(movie, nameof(EveryFrameIsThePlayers)) is not var (file, reference))
        {
            return;
        }
        using (file)
        {
            var video = new BinkVideo(file.Width, file.Height, BinkReference.PlayerTables(), file.What);
            var dumped = reference.DumpedFrames().ToHashSet();
            var (different, otherColours, otherHighColours) = (new List<int>(), new List<int>(), new List<int>());
            var rgba = new byte[file.Width * file.Height * 4];
            for (var frame = 0; frame < file.FrameCount; frame++)
            {
                video.Decode(file.ReadFrame(frame).Picture.Span);
                var planes = BinkReference.Layout(video);
                if (dumped.Contains(frame))
                {
                    var players = reference.Planes(frame);
                    var at = planes.AsSpan().CommonPrefixLength(players);
                    Assert.True(at == players.Length, $"{movie} frame {frame}: the planes differ from byte {at} (ours {planes[Math.Min(at, planes.Length - 1)]})");
                }
                if (BinkReference.Hash(planes) != reference.PlanesHash(frame))
                {
                    different.Add(frame);
                }
                BinkColour.ToRgba(video, rgba);
                var picture = BinkReference.AsThePlayers(rgba);
                if (dumped.Contains(frame))
                {
                    var at = picture.AsSpan().CommonPrefixLength(reference.Picture(frame));
                    Assert.True(at == picture.Length, $"{movie} frame {frame}: the picture differs at pixel ({at / 4 % file.Width}, {at / 4 / file.Width}) channel {at % 4}");
                }
                if (BinkReference.Hash(picture) != reference.PictureHash(frame))
                {
                    otherColours.Add(frame);
                }
                if (BinkReference.Hash(BinkReference.AsHighColour(rgba)) != reference.HighColourHash(frame))
                {
                    otherHighColours.Add(frame);
                }
            }
            Assert.True(otherColours.Count == 0, $"{movie}: {otherColours.Count} pictures differ, the first {string.Join(", ", otherColours.Take(10))}");
            Assert.True(different.Count == 0, $"{movie}: {different.Count} frames differ, the first {string.Join(", ", different.Take(10))}");
            Assert.True(otherHighColours.Count == 0, $"{movie}: {otherHighColours.Count} 16-bit pictures differ, the first {string.Join(", ", otherHighColours.Take(10))}");
        }
    }

    /// <summary>The format's tables come only from the game's player: a file that is no library, or one cut short, gives none and says why.</summary>
    [Fact]
    public void ANonPlayerGivesNoTables()
    {
        var notALibrary = Assert.Throws<ContentFormatException>(() => BinkTables.FromPlayer(new byte[300]));
        Assert.Contains("it is no 32-bit Windows library", notALibrary.Message);
        Assert.Throws<ContentFormatException>(() => BinkTables.FromPlayer([(byte)'M', (byte)'Z']));
    }
}
