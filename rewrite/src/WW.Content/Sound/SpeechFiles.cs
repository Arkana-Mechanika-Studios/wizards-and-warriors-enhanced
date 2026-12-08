using System.Text;
using WW.Core.Speech;

namespace WW.Content.Sound;

/// <summary>
/// The speech files' facts the game's timing reads: a wave file's play time (its sound data's length over its bytes per second, from the RIFF header's
/// "fmt " and "data" chunks), and the speech folders the paths file names.
/// </summary>
// new: a content reader for the sound driver's answer
// orig: LoadPaths_ (deep6.c); the folders, as the original behaves
public static class SpeechFiles
{
    private const int MsPerSecond = 1000;

    /// <summary>The play time of a RIFF wave file in milliseconds, rounded down; 0 for a file with no sound data or no rate.</summary>
    /// <exception cref="ContentFormatException">The file is not a RIFF wave file.</exception>
    public static int PlayMs(ReadOnlySpan<byte> wave)
    {
        var (format, _, data) = WaveFile.Header(wave);
        return format.AverageBytesPerSecond == 0 ? 0 : (int)((long)data * MsPerSecond / format.AverageBytesPerSecond);
    }

    /// <summary>The music folder when the paths file names none (the GOG release's).</summary>
    public const string DefaultMusicFolder = "MUSIC/";

    /// <summary>
    /// The speech folders of the paths file (SSPATH.DAT: lines "NAME value"): NARRATOR and SPEECH, with '\' as '/' and a '/' after; "SPEECH/" for a name
    /// the file does not give, as <c>LoadPaths_</c> fills it.
    /// </summary>
    // orig: LoadPaths_ (deep6.c); as the original behaves (paths 2 and 3; not function-tested)
    public static SpeechFolders Folders(ReadOnlySpan<byte> pathsFile)
    {
        var paths = Paths(pathsFile);
        return new SpeechFolders(paths.GetValueOrDefault("NARRATOR", SpeechFolders.Default.Narrator), paths.GetValueOrDefault("SPEECH", SpeechFolders.Default.Speech));
    }

    /// <summary>The music folder of the paths file (MUSIC), written as <see cref="Folders"/> writes the speech's; <see cref="DefaultMusicFolder"/> without one.</summary>
    // orig: LoadPaths_ (deep6.c); path 4, which StartCDMusic_ and CheckMP3Music_ put before a track's name
    public static string MusicFolder(ReadOnlySpan<byte> pathsFile) => Paths(pathsFile).GetValueOrDefault("MUSIC", DefaultMusicFolder);

    // the file's paths by their upper-case names, each with '\' as '/' and a '/' after
    private static Dictionary<string, string> Paths(ReadOnlySpan<byte> pathsFile)
    {
        var paths = new Dictionary<string, string>();
        foreach (var raw in Encoding.Latin1.GetString(pathsFile).Split('\n'))
        {
            var line = raw.Trim();
            var space = line.IndexOf(' ');
            if (space <= 0)
            {
                continue;
            }
            var value = line[(space + 1)..].Trim().Replace('\\', '/');
            paths[line[..space].ToUpperInvariant()] = value.EndsWith('/') ? value : value + "/";
        }
        return paths;
    }
}
