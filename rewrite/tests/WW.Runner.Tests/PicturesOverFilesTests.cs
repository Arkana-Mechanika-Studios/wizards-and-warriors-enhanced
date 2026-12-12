using WW.Runner.Assets;
using WW.Runner.Mods;

namespace WW.Runner.Tests;

/// <summary>
/// Pictures laid over game files (a language pack's): the layer's picture of a name wins over the files' own (a
/// played mod's), a name the layer lacks is the files', every file is read through unchanged, and a game played with other mods keeps the layer.
/// </summary>
// new: not in the original; tests PicturesOverFiles
public sealed class PicturesOverFilesTests
{
    // game files with one file and a played mod's picture of the name "config/cfg_gfx" and "exit_up"
    private sealed class ModdedFiles : IGameFiles
    {
        public bool Exists(string path) => path == "a.dat";

        public byte[] Read(string path) => path == "a.dat" ? [7] : throw new FileNotFoundException(path);

        public byte[]? Picture(string name) => name is "config/cfg_gfx" or "exit_up" ? [1] : null;

        public IGameFiles Playing(IReadOnlyList<InstalledMod> mods) => new ModdedFiles();
    }

    [Fact]
    public void TheLayersPictureWinsOverAModsAndTheFilesStayTheirs()
    {
        var files = ((IGameFiles)new ModdedFiles()).WithPictures(new Dictionary<string, Func<byte[]>> { [ModShelf.PictureKey("config/cfg_gfx")] = () => [2] });
        Assert.Equal([2], files.Picture("config/CFG_GFX"));     // the layer's, over the mod's
        Assert.Equal([1], files.Picture("exit_up"));            // the mod's, where the layer has none
        Assert.Null(files.Picture("other"));
        Assert.Equal([7], files.Read("a.dat"));
        Assert.True(files.Exists("a.dat"));
        Assert.Equal([2], files.Playing([]).Picture("config/cfg_gfx"));
    }
}
