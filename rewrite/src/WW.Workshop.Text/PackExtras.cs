using WW.Host.Common.Languages;
using WW.Localization;
using WW.Runner.Assets;

namespace WW.Workshop.Text;

/// <summary>
/// What a pack translates besides texts: the game's pictures with words (<see cref="WordedPictures"/>: each the pack's own
/// <c>textures/NAME.png</c> or not yet, new since the pack's version or not) and the narrated movies' subtitles (<c>subtitles/MOVIE.srt</c>: started from
/// the timing template, its cues edited as plain lines). The Workshop's Pictures and Subtitles dialogs show them.
/// </summary>
// new: v18a; not in Darklands Restoration's Workshop
public static class PackExtras
{
    /// <summary>A picture with words and whether the pack has its own.</summary>
    /// <param name="Picture">The picture.</param>
    /// <param name="InPack">Whether the pack holds its <c>textures/NAME.png</c>.</param>
    /// <param name="IsNew">Whether a version after the pack's first showed it.</param>
    // new: v18a
    public sealed record PictureState(WordedPictures.Picture Picture, bool InPack, bool IsNew);

    /// <summary>A narrated movie's subtitles in the pack.</summary>
    /// <param name="Movie">The movie (<c>intro</c>, <c>ending1</c>, <c>ending2</c>).</param>
    /// <param name="File">The pack's file (whether it is there or not).</param>
    /// <param name="Cues">Its cues (none when the file is not there).</param>
    /// <param name="Written">How many of them have words.</param>
    // new: v18a
    public sealed record SubtitleState(string Movie, string File, int Cues, int Written)
    {
        /// <summary>Whether the pack has the file.</summary>
        public bool InPack => System.IO.File.Exists(File);
    }

    /// <summary>The pictures with words, each with whether the pack in <paramref name="folder"/> (made for <paramref name="made"/>) has its own.</summary>
    public static IReadOnlyList<PictureState> Pictures(string folder, string? made) =>
        [.. WordedPictures.All.Select(p => new PictureState(p, File.Exists(PictureFile(folder, p)), TextHistory.IsNewer(p.Since, made)))];

    /// <summary>The pack's file of a picture (<c>textures/NAME.png</c>).</summary>
    public static string PictureFile(string folder, WordedPictures.Picture picture) =>
        Path.Combine(folder, picture.PackFile.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>
    /// Writes the game's own picture as the pack's file to draw over (<see cref="TranslationPictures.GamePng"/>); false when the game has no such picture.
    /// A file the pack has is not written over.
    /// </summary>
    public static bool StartPicture(string folder, WordedPictures.Picture picture, IGameFiles game)
    {
        var file = PictureFile(folder, picture);
        if (File.Exists(file))
        {
            return true;
        }
        if (TranslationPictures.GamePng(game, picture.File) is not { } png)
        {
            return false;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllBytes(file, png);
        return true;
    }

    /// <summary>The pack's file of a movie's subtitles (<c>subtitles/MOVIE.srt</c>).</summary>
    public static string SubtitleFile(string folder, string movie) => Path.Combine(folder, "subtitles", movie + ".srt");

    /// <summary>The narrated movies' subtitles of the pack in <paramref name="folder"/>.</summary>
    public static IReadOnlyList<SubtitleState> Subtitles(string folder) =>
        [.. SubtitleTemplate.Narrated.Select(m =>
        {
            var cues = ReadCues(folder, m);
            return new SubtitleState(m, SubtitleFile(folder, m), cues.Count, cues.Count(c => c.Lines.Count > 0));
        })];

    /// <summary>The cues of a movie's subtitles in the pack, empty ones too (none when the file is not there).</summary>
    public static IReadOnlyList<SubtitleCue> ReadCues(string folder, string movie)
    {
        var file = SubtitleFile(folder, movie);
        return File.Exists(file) ? Localization.Subtitles.Read(movie, $"subtitles/{movie}.srt", File.ReadAllText(file), keepEmpty: true).Cues : [];
    }

    /// <summary>
    /// Starts a movie's subtitles from the timing template of the game in <paramref name="game"/> (<see cref="SubtitleTemplate"/>: times, no words); null,
    /// or why not (a file the pack has is never written over).
    /// </summary>
    public static string? StartSubtitles(string folder, string movie, IGameFiles game)
    {
        var file = SubtitleFile(folder, movie);
        if (File.Exists(file))
        {
            return $"the pack has subtitles/{movie}.srt already";
        }
        if (SubtitleTemplate.Write(game, movie, out var problem) is not { } text)
        {
            return problem;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text, new System.Text.UTF8Encoding(false));
        return null;
    }

    /// <summary>Writes a movie's cues (their times and lines, an empty one kept) as the pack's file.</summary>
    public static void SaveCues(string folder, string movie, IEnumerable<(int StartMs, int EndMs, IReadOnlyList<string> Lines)> cues)
    {
        var file = SubtitleFile(folder, movie);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, Localization.Subtitles.Write(cues), new System.Text.UTF8Encoding(false));
    }

    /// <summary>The arguments of the game showing <paramref name="movie"/> from <paramref name="ms"/> with the pack in <paramref name="pack"/>.</summary>
    public static IReadOnlyList<string> MovieArguments(string pack, string movie, int ms, string? game) =>
        ["--play-movie", movie, "--from", (ms / 1000.0).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture), "--language-pack", Path.GetFullPath(pack),
            .. (game is null ? Array.Empty<string>() : new[] { "--game", game })];
}
