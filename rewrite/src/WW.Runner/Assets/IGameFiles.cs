using WW.Runner.Mods;

namespace WW.Runner.Assets;

/// <summary>
/// Read access to the player's game folder, implemented by the host (the runner and the content readers do no I/O).
/// Paths are relative to the game folder with forward slashes, in the case the original uses; the lookup ignores case, as Windows does.
/// </summary>
// new: no original counterpart; the original opens files by relative path with fopen
public interface IGameFiles
{
    /// <summary>True if the file exists.</summary>
    bool Exists(string path);

    /// <summary>The whole file.</summary>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    byte[] Read(string path);

    /// <summary>
    /// The file as a stream that seeks, for a file read a piece at a time (a movie); the caller closes it. A host with the folder on disk opens the file;
    /// the default holds it whole.
    /// </summary>
    /// <exception cref="FileNotFoundException">There is no such file.</exception>
    Stream Open(string path) => new MemoryStream(Read(path), writable: false);

    /// <summary>
    /// The PNG a played mod brings for the picture of a name (<see cref="WW.Content.Mods.ModAssets"/>: <c>itemicon/i_2hand</c>, <c>wad/020522wall-top</c>), or
    /// null: the game's own picture (<see cref="ModPictures"/>). A plain folder has none.
    /// </summary>
    byte[]? Picture(string name) => null;

    /// <summary>
    /// These files with <paramref name="pictures"/> laid over them by key (<see cref="WW.Content.Mods.ModAssets.PictureKey"/>: a language pack's
    /// <c>textures/NAME.png</c>): each drawn in place of the picture of its name, a played mod's included (<see cref="PicturesOverFiles"/>).
    /// </summary>
    IGameFiles WithPictures(IReadOnlyDictionary<string, Func<byte[]>> pictures) => new PicturesOverFiles(this, pictures);

    /// <summary>The mods installed beside the program, which a game may play (<see cref="ModdedGameFiles"/>); none for a plain game folder.</summary>
    ModShelf Shelf => ModShelf.None;

    /// <summary>The mods these files play (their changes laid into the files as they are read); none for the folder's own.</summary>
    IReadOnlyList<InstalledMod> Played => [];

    /// <summary>The same game folder as <paramref name="mods"/> change it (none: the folder's own files); a plain folder knows no mod and stays itself.</summary>
    IGameFiles Playing(IReadOnlyList<InstalledMod> mods) => this;
}
