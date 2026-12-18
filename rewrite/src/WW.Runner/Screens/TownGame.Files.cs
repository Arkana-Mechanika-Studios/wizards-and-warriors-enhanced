using WW.Content.ExeTables;
using WW.Content.Saves;
using WW.Content.Text;
using WW.Core;
using WW.Core.Scripts;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>The town's contents of the game's files, and the files a loaded game's mods give it.</summary>
// new: not in the original (one game folder, no mods); the contents as TownGame.Open reads them
public sealed partial class TownGame
{
    /// <summary>A host write failed. Finish the current frame in memory so guests can receive their characters.</summary>
    public string? CheckpointError { get; private set; }

    /// <summary>Open a town over a player's files, passing the whole roster to its writer after each change.</summary>
    public static TownGame Open(IGameFiles files, byte[]? roster, Action<byte[]> saveRoster, uint seed, WorkingFiles? folder = null)
    {
        TownGame? town = null;
        void Checkpoint(byte[] bytes) => town!.WriteCheckpoint(() => saveRoster(bytes));
        town = new TownGame(files, CreationContent.Load(files), Contents(files), new RosterFile(roster, Checkpoint), new GameRandom(seed), folder);
        return town;
    }

    // Both the roster and guild can be written during a single shop action and again when leaving.
    private void WriteCheckpoint(Action write)
    {
        if (CheckpointError is not null)
        {
            return;
        }
        try
        {
            write();
        }
        catch (Exception error) when (MultiPlayer && LocalPlayer == 1 && error is IOException or UnauthorizedAccessException)
        {
            CheckpointError = error.Message;
        }
    }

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

    /// <summary>
    /// The player's own files of its town (D3 of the multiplayer note): the shops' stock files the working files hold, and the guild's two words, by name, as
    /// the town has them now. A session's host keeps them for the player while it plays, and sends them back.
    /// </summary>
    // new: the original's player kept these files on its own machine (the town ran there); a session's host keeps them on its behalf
    public IReadOnlyDictionary<string, byte[]> PlayerFiles() =>
        CollectPlayerFiles(Folder.Files.File, Party.Guild, _sessionPouches is null ? null : RosterPouches());

    /// <summary>Read the guest's shops, guild and any pouch contents saved with this roster.</summary>
    public static IReadOnlyDictionary<string, byte[]> StartingPlayerFiles(IGameFiles files, byte[]? savedGuild = null, byte[]? pouches = null)
    {
        byte[]? Read(string name) => files.Exists(name) ? files.Read(name) : null;
        var guild = new GuildFlags();
        GuildFile.Read(savedGuild ?? Read(TownFiles.GuildFile), guild);
        return CollectPlayerFiles(Read, guild, pouches);
    }

    private static IReadOnlyDictionary<string, byte[]> CollectPlayerFiles(Func<string, byte[]?> read, GuildFlags guild, byte[]? pouches)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in GameArchive.ShopFiles)
        {
            if (read(name) is { } bytes)
            {
                files[name] = bytes;
            }
        }
        files[TownFiles.GuildFile] = GuildFile.Write(guild);
        if (pouches is not null)
        {
            files[PouchFile] = pouches;
        }
        return files;
    }

    /// <summary>
    /// Another player's town on a session's host (D3 of the multiplayer note): the town over the host's game files, the player's roster
    /// (<paramref name="roster"/>, handed to <paramref name="rosterWritten"/> after each change) and its own shops' and guild's files
    /// (<see cref="PlayerFiles"/>, read from <paramref name="playerFiles"/>).
    /// </summary>
    // new: the original ran this town on the player's own machine over its own files (deep6.c's PlayDeep6_ loop there)
    public static TownGame OfPlayer(IGameFiles files, byte[]? roster, IReadOnlyDictionary<string, byte[]> playerFiles, Action<byte[]> rosterWritten, uint seed,
        bool useHostFolder = false)
    {
        // Version 5 replay needs the original behavior. New guests start without the host's inn archive.
        var town = Open(files, roster, rosterWritten, seed, useHostFolder ? null : WorkingFiles.Empty);
        town._incomingPouches = playerFiles.GetValueOrDefault(PouchFile);
        foreach (var (name, bytes) in playerFiles)
        {
            if (name.Equals(TownFiles.GuildFile, StringComparison.OrdinalIgnoreCase))
            {
                GuildFile.Read(bytes, town.Party.Guild);
            }
            else if (GameArchive.ShopFiles.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                town.Folder.Files.Set(name, bytes);
            }
        }
        town.SaveGuild();
        return town;
    }

    /// <summary>The roster's whole file as the town holds it now (a session's host sends it back to its player).</summary>
    public byte[] RosterBytes() => Roster.Bytes();

    /// <summary>Check an incoming roster before replacing a player's file.</summary>
    public static bool IsCompleteRoster(ReadOnlySpan<byte> bytes) => RosterFile.IsComplete(bytes);

    /// <summary>
    /// The world's records of this town's player's members (in the world) written to its roster as they stand, out on the adventure, the town's party left as
    /// it is. This is the last world record before a level change, shutdown or multiplayer graveyard visit.
    /// </summary>
    // new: R6 (D24 of the design note); the record written as the gate's RecordPC_ with 1 writes it (TownReturn.Record)
    public void RecordOutOnAdventure(IReadOnlyList<byte[]> records)
    {
        foreach (var record in records)
        {
            Core.Screens.TownReturn.Record(Roster, Roster.Adopt(record), Core.Screens.Inn.OutOnAdventure);
        }
    }
}
