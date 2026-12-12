using WW.Content.Mods;
using WW.Runner.Mods;

namespace WW.Runner.Assets;

/// <summary>
/// Game files with pictures laid over them by name (a language pack's <c>textures/NAME.png</c>): the drawing's
/// <see cref="Picture"/> of a name is the layer's when it has one, else the files' own (a played mod's, else the game's). Every file, the mods and the models are
/// the files' as they are: only what is drawn changes, so nothing of it reaches the rules or a save.
/// </summary>
// new: not in the original
public sealed class PicturesOverFiles(IGameFiles files, IReadOnlyDictionary<string, Func<byte[]>> pictures) : IGameFiles
{
    /// <inheritdoc/>
    public bool Exists(string path) => files.Exists(path);

    /// <inheritdoc/>
    public byte[] Read(string path) => files.Read(path);

    /// <inheritdoc/>
    public Stream Open(string path) => files.Open(path);

    /// <summary>The layer's PNG of the name (by <see cref="ModAssets.PictureKey"/>), else the files' own (a played mod's), else null.</summary>
    public byte[]? Picture(string name) => pictures.TryGetValue(ModAssets.PictureKey(name), out var read) ? read() : files.Picture(name);

    /// <inheritdoc/>
    public ModShelf Shelf => files.Shelf;

    /// <inheritdoc/>
    public IReadOnlyList<InstalledMod> Played => files.Played;

    /// <summary>The files as <paramref name="mods"/> change them, with the same pictures laid over.</summary>
    public IGameFiles Playing(IReadOnlyList<InstalledMod> mods) => new PicturesOverFiles(files.Playing(mods), pictures);
}
