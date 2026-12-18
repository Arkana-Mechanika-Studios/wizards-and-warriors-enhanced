using System.Globalization;
using WW.Content;
using WW.Content.Movies;
using WW.Runner.Assets;

namespace WW.Runner.Movies;

// The pack check's look at a language pack's movie: its head as the player reads it, then, with the
// game's player's tables, every frame's picture and every track's sound decoded as a run would decode them, so a damaged or cut file is found before a
// player meets it.
// new: not in the original (the original's player meets a damaged movie as it plays it)
public sealed partial class MoviePlayer
{
    /// <summary>
    /// Checks the movie in <paramref name="stream"/> (it must seek; closed here), called <paramref name="what"/>: its head, then with the game's player from
    /// <paramref name="game"/> (null: the head only) every frame decoded. The result: the head's facts in a line (the picture's size, the frame rate, the
    /// length, the sound tracks; null when the head is refused), the sound tracks' numbers, and why the movie cannot be played whole (null: it can).
    /// </summary>
    public static (string? Facts, IReadOnlyList<uint> Tracks, string? Problem) Check(Stream stream, string what, IGameFiles? game)
    {
        BinkFile file;
        BinkTables? tables;
        try
        {
            tables = game is null ? null : PlayerTables(game);
            file = BinkFile.Open(stream, what);
        }
        catch (ContentFormatException e)
        {
            stream.Dispose();
            return (null, [], e.Message);
        }
        using (file)
        {
            var seconds = file.FrameCount * (double)file.RateDivider / file.RateDividend;
            var sound = file.Tracks.Count == 0 ? "no sound" : $"sound tracks {string.Join(", ", file.Tracks.Select(t => t.Id))}";
            var facts = string.Create(CultureInfo.InvariantCulture,
                $"{file.Width} x {file.Height}, {file.RateDividend / (double)file.RateDivider:0.##} frames a second, {file.FrameCount} frames ({(int)seconds / 60}:{seconds % 60:00.0}), {sound}");
            return (facts, [.. file.Tracks.Select(t => t.Id)], tables is null ? null : Damage(file, tables));
        }
    }

    // every frame decoded, picture and sound of each track: why one fails, or null
    private static string? Damage(BinkFile file, BinkTables tables)
    {
        var frame = 0;
        try
        {
            var video = new BinkVideo(file.Width, file.Height, tables, file.What);
            var audio = file.Tracks.Select(t => new BinkAudio(t, file.What)).ToList();
            for (; frame < file.FrameCount; frame++)
            {
                var packets = file.ReadFrame(frame);
                for (var t = 0; t < audio.Count; t++)
                {
                    audio[t].Decode(packets.Sound[t].Span);
                }
                video.Decode(packets.Picture.Span);
            }
            return null;
        }
        catch (Exception e) when (e is ContentFormatException or IndexOutOfRangeException or OverflowException or ArgumentException)
        {
            // as a run meets it (Turn): the reader says why, or its numbers lead outside a table or a picture
            return e is ContentFormatException ? e.Message : $"{file.What}: frame {frame} is damaged ({e.GetType().Name})";
        }
    }
}
