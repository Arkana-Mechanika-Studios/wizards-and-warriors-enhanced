using WW.Content.ExeTables;
using WW.Content.Text;
using WW.Runner.Assets;

namespace WW.Runner.Screens;

/// <summary>The town's contents of the game's files, and the files a loaded game's mods give it.</summary>
// new: not in the original (one game folder, no mods); the contents as TownGame.Open reads them
public sealed partial class TownGame
{
    // the town's contents of the game's files
    private static TownContent Contents(IGameFiles files) =>
        TownContent.Load(files, ExeImage.Open(files.Read(ExeName)), TextReaders.ReadStrings(files.Read(TextReaders.StringFile)));

    /// <summary>
    /// The town plays over <paramref name="files"/> from now on: a game loaded in the walk plays other mods than the one before (their items, tables), so the
    /// contents are read again; the same files change nothing.
    /// </summary>
    // new: not in the original (one game folder, no mods)
    public void Play(IGameFiles files)
    {
        if (ReferenceEquals(files, Files))
        {
            return;
        }
        Files = files;
        _content = CreationContent.Load(files);
        _town = Contents(files);
    }
}
