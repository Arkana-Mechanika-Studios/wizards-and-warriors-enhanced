using WW.Content.Mods;
using WW.Runner.Mods;

namespace WW.Runner.Assets;

/// <summary>
/// A game folder with the mods installed beside the program (<see cref="Shelf"/>), as the mods it plays (<see cref="Played"/>) change it: a file a mod changes
/// (D6ITEM.DAT, deep6.exe's tables) is read with the changes laid in (<see cref="ModContent.Apply"/>), once; every other file is the folder's. The changes
/// apply where the files are read, so every reader sees the modded data as it would see a modded file. A model a mod brings (<c>models/PATH.mdl</c>) is read in
/// place of the game's file of that path, by every reader (the rules' tables and the drawing alike), and a picture a mod brings is handed to the drawing by its
/// name (<see cref="Picture"/>). The mods played do not clash, so an asset two of them bring is the same in both: the first's is taken.
/// </summary>
// new: not in the original
public sealed class ModdedGameFiles : IGameFiles
{
    private readonly IGameFiles _folder;
    // the changed files, made once each (the game reads its files on its one thread)
    private readonly Dictionary<string, byte[]> _changed = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _changes;
    // the stock files of the shops the mods give new first stocks: a new game has none of them, so each such shop starts from the mod's list
    private readonly HashSet<string> _restocked;
    // the played mods' pictures and models by key (ModAssets)
    private readonly Dictionary<string, Func<byte[]>> _assets = new(StringComparer.Ordinal);

    private ModdedGameFiles(IGameFiles folder, ModShelf shelf, IReadOnlyList<InstalledMod> played)
    {
        _folder = folder;
        Shelf = shelf;
        Played = played;
        _changes = new HashSet<string>(played.SelectMany(m => m.Content.Changes.Select(c => c.Table.File)), StringComparer.OrdinalIgnoreCase);
        _restocked = new HashSet<string>(ModTables.StockFilesOf(played.SelectMany(m => m.Content.Changes)), StringComparer.OrdinalIgnoreCase);
        foreach (var (key, read) in played.SelectMany(m => m.Content.Assets))
        {
            _assets.TryAdd(key, read);
        }
    }

    /// <summary>The game folder <paramref name="folder"/> with the mods of <paramref name="shelf"/> installed, playing none.</summary>
    public static ModdedGameFiles Over(IGameFiles folder, ModShelf shelf) => new(folder, shelf, []);

    /// <inheritdoc/>
    public ModShelf Shelf { get; }

    /// <inheritdoc/>
    public IReadOnlyList<InstalledMod> Played { get; }

    /// <inheritdoc/>
    public IGameFiles Playing(IReadOnlyList<InstalledMod> mods) => mods.SequenceEqual(Played) ? this : new ModdedGameFiles(_folder, Shelf, mods);

    /// <inheritdoc/>
    public bool Exists(string path) => !_restocked.Contains(Name(path)) && (_folder.Exists(path) || ModelOf(path) is not null);

    /// <inheritdoc/>
    public byte[]? Picture(string name) => _assets.TryGetValue(ModAssets.PictureKey(name), out var read) ? read() : null;

    /// <inheritdoc/>
    public byte[] Read(string path)
    {
        if (ModelOf(path) is { } model)
        {
            return model();
        }
        if (!_changes.Contains(Name(path)))
        {
            return _folder.Read(path);
        }
        if (!_changed.TryGetValue(Name(path), out var bytes))
        {
            bytes = ModContent.Apply(Name(path), _folder.Read(path), [.. Played.Select(m => (m.Name, m.Content))]);
            _changed[Name(path)] = bytes;
        }
        return (byte[])bytes.Clone();
    }

    /// <inheritdoc/>
    public Stream Open(string path) => _changes.Contains(Name(path)) || ModelOf(path) is not null ? new MemoryStream(Read(path), writable: false) : _folder.Open(path);

    // a played mod's model in place of the game's file of that path, or null
    private Func<byte[]>? ModelOf(string path) =>
        _assets.Count > 0 && ModAssets.IsModel(Name(path)) && _assets.TryGetValue(ModAssets.ModelKey(path), out var read) ? read : null;

    // a path's file name: the tables a mod changes lie at the folder's top
    private static string Name(string path) => path.Replace('\\', '/');
}
