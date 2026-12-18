using WW.Content;
using WW.Content.Movies;
using WW.Runner.Assets;

namespace WW.Runner.Movies;

/// <summary>
/// The loudness of a movie's sound track, a window at a time (the channels mixed, decibels): what the subtitle timing template finds the spoken
/// phrases in (WW.Host.Common's SubtitleTemplate). Only the sound is decoded; the pictures are not.
/// </summary>
// new: v18a; not in the original (the original has no subtitles)
public static class MovieLoudness
{
    /// <summary>
    /// The loudness of the track numbered <paramref name="trackId"/> of the game's movie <paramref name="path"/>, in windows of
    /// <paramref name="windowMs"/>; null with <paramref name="problem"/> when the file is missing, no movie of the game's kind, or has no such track.
    /// </summary>
    public static IReadOnlyList<double>? Read(IGameFiles files, string path, int trackId, int windowMs, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(files);
        problem = null;
        if (!files.Exists(path))
        {
            problem = $"{path} is not in the game folder";
            return null;
        }
        try
        {
            using var movie = BinkFile.Open(files.Open(path), path);
            var index = movie.Tracks.ToList().FindIndex(t => t.Id == trackId);
            if (index < 0)
            {
                problem = $"{path} has no sound track {trackId}";
                return null;
            }
            var track = movie.Tracks[index];
            var audio = new BinkAudio(track, path);
            var window = track.SampleRate * windowMs / 1000;
            var (loudness, sum, count) = (new List<double>(), 0.0, 0);
            for (var f = 0; f < movie.FrameCount; f++)
            {
                var samples = audio.Decode(movie.ReadFrame(f).Sound[index].Span);
                for (var s = 0; s + track.Channels <= samples.Length; s += track.Channels)
                {
                    var mixed = 0.0;
                    for (var c = 0; c < track.Channels; c++)
                    {
                        mixed += samples[s + c];
                    }
                    mixed /= track.Channels;
                    sum += mixed * mixed;
                    if (++count == window)
                    {
                        loudness.Add(10 * Math.Log10(sum / window + 1));
                        (sum, count) = (0, 0);
                    }
                }
            }
            return loudness;
        }
        catch (ContentFormatException e)
        {
            problem = e.Message;
            return null;
        }
    }
}
