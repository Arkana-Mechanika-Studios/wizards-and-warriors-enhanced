using WW.Content.Saves;
using WW.Core.Scripts;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Runner.Assets;

namespace WW.Runner.Screens;

/// <summary>
/// The files the town's buildings keep. The shops' stock (<c>D6SMITnn.DAT</c>, <c>D6YARDnn.DAT</c>, ...) lives where the original's does, in the game's
/// working files (<paramref name="working"/>: the original's folder, which a save packs and a load restores): a new game's hold the game folder's shipped
/// ones, a loaded game's the save's. The guild's two words (<c>GMINFO.DAT</c>, no file of the save's archive) are the player folder's (<paramref name="saved"/>,
/// <paramref name="save"/>), else the game folder's.
/// </summary>
/// <param name="game">The game's files.</param>
/// <param name="working">The game's working files now (a load replaces them).</param>
/// <param name="saved">The guild file written before, or null.</param>
/// <param name="save">Writes the guild file.</param>
// new: the folder half of LoadYardInventory_ and SaveYardInventory_ (townyard.c); the format is ShopStockFile's
// the save packs the 24 townshopDataFileName from the folder; a load runs ResetAdventures_ (which unlinks them) and writes the archive's
// orig: SaveArchive_, RestoreArchive_ (segwrite.c), ResetAdventures_ (deep6.c)
public sealed class TownFiles(IGameFiles game, Func<GameArchive> working, Func<string, byte[]?> saved, Action<string, byte[]> save) : IShopFiles
{
    private readonly Dictionary<string, byte[]> _written = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The guild's file kept in memory only, the stock in <paramref name="working"/> (a replay, a picture).</summary>
    public static TownFiles InMemory(IGameFiles game, Func<GameArchive> working) => new(game, working, _ => null, (_, _) => { });

    /// <summary>The files written in this game, by name.</summary>
    public IReadOnlyDictionary<string, byte[]> Written => _written;

    /// <inheritdoc/>
    public bool Load(string name, ShopList list)
    {
        var bytes = Bytes(name);
        if (bytes is null)
        {
            return false;
        }
        ShopStockFile.Read(bytes, list, name);
        return true;
    }

    /// <inheritdoc/>
    public void Save(string name, ShopList list)
    {
        Write(name, ShopStockFile.Write(list));
    }

    /// <summary>The two persistent words used by the shipyard and guild scripts.</summary>
    public const string GuildFile = "GMINFO.DAT";

    /// <summary>Reads the original pair of little-endian words, initially zero. Creates the file when it is absent.</summary>
    // orig: GMData_Read_ (deep6.c)
    public void ReadGuild(GuildFlags flags)
    {
        var input = Bytes(GuildFile);
        WW.Content.Saves.GuildFile.Read(input, flags);
        if (input is null)
        {
            WriteGuild(flags);
        }
    }

    /// <summary>Writes the ship word first and the guild word second.</summary>
    // orig: GMData_Write_ (deep6.c)
    public void WriteGuild(GuildFlags flags) => Write(GuildFile, WW.Content.Saves.GuildFile.Write(flags));

    private void Write(string name, byte[] bytes)
    {
        _written[name] = bytes;
        if (name == GuildFile)
        {
            save(name, bytes);
        }
        else
        {
            working().Set(name, bytes);
        }
    }

    // a stock file as the working files hold it now; the guild's as written, else the player folder's, else the game folder's
    private byte[]? Bytes(string name) => name != GuildFile ? working().File(name)?.ToArray()
        : _written.TryGetValue(name, out var written) ? written : saved(name) ?? (game.Exists(name) ? game.Read(name) : null);
}
