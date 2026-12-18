using System.Security.Cryptography;
using WW.Content.Saves;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Runner.Flow;

/// <summary>Reads and writes a player's roster and the pouch contents that belong to that checkpoint.</summary>
// new: keep the original roster format and use the adventure's existing extras format for the companion.
public sealed class SessionRoster(string name, Func<string, byte[]?> read, Action<string, byte[]> write)
{
    /// <summary>Open the same player files for single play, hosting and joining.</summary>
    public static SessionRoster For(IPlayerFolder folder) => new(ProgramFlow.RosterName, folder.ReadFile, folder.WriteFile);

    /// <summary>The contents paired with the roster just read, or staged for the next checkpoint.</summary>
    public byte[]? Pouches { get; private set; }

    private byte[]? _savedHash;
    private int _current;

    private string Companion(int index) => $"{name}.{index}.wwp";

    /// <summary>Read the local roster and look for the matching pouch contents.</summary>
    public byte[]? Read()
    {
        Pouches = _savedHash = null;
        var roster = read(name);
        if (roster is null)
        {
            return null;
        }
        RosterFile.RequireComplete(roster);
        var hash = SHA256.HashData(roster);
        for (var index = 0; index < 2; index++)
        {
            if (read(Companion(index)) is { } bytes && bytes.AsSpan().StartsWith(hash))
            {
                // The prefix identifies the roster. The contents have their own checksum.
                TownGame.ReadPouches(bytes.AsSpan(hash.Length));
                _current = index;
                _savedHash = hash;
                Pouches = bytes[hash.Length..];
                break;
            }
        }
        return roster;
    }

    /// <summary>The greeting carries pouch contents with the player's other files.</summary>
    public IReadOnlyDictionary<string, byte[]> Files(IGameFiles files, byte[]? guild = null) =>
        TownGame.StartingPlayerFiles(files, guild, Pouches);

    /// <summary>The ordered connection delivers changes before the roster they describe.</summary>
    public void ReceiveFiles(IReadOnlyDictionary<string, byte[]> files)
    {
        if (files.TryGetValue(TownGame.PouchFile, out var contents))
        {
            Pouches = contents;
        }
    }

    /// <summary>Open a local town whose roster writes include just its own pouches, even when guests share the world.</summary>
    public TownGame OpenTown(IGameFiles files, uint seed)
    {
        TownGame? town = null;
        void Checkpoint(byte[] roster)
        {
            Pouches = town!.RosterPouches();
            Write(roster);
        }
        town = TownGame.Open(files, Read(), Checkpoint, seed);
        return town;
    }

    /// <summary>Commit a changed roster last. When only pouch contents change, the companion is the only file to replace.</summary>
    public void Write(byte[] roster)
    {
        RosterFile.RequireComplete(roster);
        if (Pouches is { Length: > 0 })
        {
            TownGame.ReadPouches(Pouches);
        }
        if (Pouches is not { Length: > 0 } && _savedHash is null)
        {
            write(name, roster);
            return;
        }
        var hash = SHA256.HashData(roster);
        var next = hash.AsSpan().SequenceEqual(_savedHash) ? _current : 1 - _current;
        var sameRoster = roster.AsSpan().SequenceEqual(read(name));
        write(Companion(next), [.. hash, .. Pouches ?? []]);
        if (!sameRoster)
        {
            write(name, roster);
        }
        _savedHash = hash;
        _current = next;
    }
}
