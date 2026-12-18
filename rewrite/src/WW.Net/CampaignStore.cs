using System.Security.Cryptography;
using System.Text;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Net;

/// <summary>Host-owned campaign directories and the local player's private device key.</summary>
// new: A town roster and its world must always come from the same generation.
public sealed partial class CampaignStore(string folder)
{
    private const int TownVersion = 3;
    private const int LevelVersion = 4;
    private const int MaxBytes = 128 << 20;
    private const string Current = "world.d7w", Backup = "previous.d7w";
    private static ReadOnlySpan<byte> Magic => "Deep7-world"u8;

    internal Func<string, FileStream> OpenTemporary { get; init; } =
        path => new FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);

    private string DirectoryOf(Guid id) => Path.Combine(folder, id.ToString("N"));

    // Only the first sign-in to an older checkpoint still needs its original credential.
    internal string Credential(Guid campaign, bool create) => LegacyCredential(DeviceKey(create), campaign);

    internal static string LegacyCredential(byte[] key, Guid campaign) =>
        Convert.ToHexString(HMACSHA256.HashData(key, campaign.ToByteArray()));

    internal byte[] DeviceKey(bool create)
    {
        var path = Path.Combine(folder, "player.key");
        if (create && !File.Exists(path)) CreateKey(path, RandomNumberGenerator.GetBytes(32));
        using var input = File.OpenRead(path);
        if (input.Length != 32) throw new InvalidDataException("Invalid campaign key.");
        var bytes = new byte[32];
        input.ReadExactly(bytes);
        return bytes;
    }

    // The owner moves this file offline. Normal sign-in never needs to read it.
    internal string RecoveryCode(Guid world, string check)
    {
        var path = Path.Combine(folder, $"rescue-{world:N}-{check}.txt");
        if (!File.Exists(path))
        {
            var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
            CreateKey(path, Encoding.ASCII.GetBytes(code));
        }
        using var input = File.OpenRead(path);
        if (input.Length != 32) throw new InvalidDataException("Invalid recovery file.");
        Span<byte> bytes = stackalloc byte[32];
        input.ReadExactly(bytes);
        return Encoding.ASCII.GetString(bytes);
    }

    // A failed first write must not leave a partial player.key that blocks all future campaigns.
    // Two simultaneous starts may race here. Neither may replace an existing key.
    private void CreateKey(string path, byte[] bytes)
    {
        Directory.CreateDirectory(folder);
        var pending = Path.Combine(folder, Path.GetRandomFileName());
        var output = OpenTemporary(pending);
        try
        {
            using (output)
            {
                if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(pending, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                output.Write(bytes);
                output.Flush(true);
            }
            File.Move(pending, path);
        }
        finally
        {
            DiscardTemporary(pending);
        }
    }

    internal static Guid Identity(string credential) =>
        new(SHA256.HashData(Encoding.UTF8.GetBytes(credential)).AsSpan(0, 16));

    /// <summary>Show the latest usable checkpoint first. The host can also choose an older copy explicitly.</summary>
    public IReadOnlyList<CampaignInfo> List(Action<string> log, bool includeBackups = false)
    {
        var saves = new List<CampaignInfo>();
        if (!Directory.Exists(folder)) return saves;
        string[] paths;
        try
        {
            paths = Directory.GetDirectories(folder);
        }
        catch (Exception error) when (IsFileError(error))
        {
            log(error.Message);
            return saves;
        }
        foreach (var path in paths)
        {
            if (!Guid.TryParseExact(Path.GetFileName(path), "N", out var id)) continue;
            try
            {
                var history = HistoryOf(id);
                var choices = history.Choices();
                saves.AddRange(includeBackups ? choices : choices.Take(1));
            }
            catch (Exception error) when (IsFileError(error))
            {
                log($"{path}: {error.Message}");
            }
        }
        return saves.OrderBy(s => s.Recovery).ThenByDescending(s => s.SavedUtc).ToArray();
    }

    /// <summary>Use the generation selected in the wizard, never a later save or an unapproved backup.</summary>
    public CampaignSave Load(CampaignInfo selected) => HistoryOf(selected.Id).Load(selected);

    /// <summary>Replace a verified checkpoint under an exclusive writer lock. A stale host cannot overwrite another session.</summary>
    public CampaignInfo Commit(CampaignInfo previous, CampaignSave next) =>
        Commit(previous, next, Access(previous.Id)?.Revision ?? Guid.Empty);

    internal CampaignInfo Commit(CampaignInfo previous, CampaignSave next, Guid accessRevision)
    {
        if (next.Info.Id != previous.Id || next.Info.Generation != previous.NextGeneration)
        {
            throw new InvalidOperationException("The campaign sequence has changed.");
        }
        var directory = DirectoryOf(previous.Id);
        Directory.CreateDirectory(directory);
        using var lease = WriterLock(directory);
        CheckAccess(previous.Id, accessRevision);
        var current = Path.Combine(directory, Current);
        var pending = Path.Combine(directory, "writing.tmp");
        var history = HistoryOf(previous.Id);
        if (previous.Generation != 0)
        {
            history.Check(previous);
        }
        else if (history.HasFiles)
        {
            throw new IOException("The campaign already exists.");
        }

        var destination = history.Primary is null ? null : history.Destination();
        // An interrupted save may have left an uncommitted file. Only the writer may remove it.
        File.Delete(pending);
        try
        {
            Write(pending, next);
            var verified = Read(pending, previous.Id);
            if (verified.Info.Revision != next.Info.Revision) throw new InvalidDataException("Unexpected campaign revision.");
            if (destination is null)
            {
                // A missing or damaged primary must never displace a valid backup.
                File.Move(pending, current, overwrite: previous.Recovery);
            }
            else
            {
                File.Replace(pending, current, destination);
            }
            return next.Info;
        }
        finally
        {
            DiscardTemporary(pending);
        }
    }

    // Keep the original result if a failed write also prevents cleanup.
    private static void DiscardTemporary(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { }
    }

    private void Write(string path, CampaignSave save)
    {
        using var stream = OpenTemporary(path);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);
        writer.Write(Magic);
        writer.Write(save.Info.Level is null ? TownVersion : LevelVersion);
        var digestAt = stream.Position;
        stream.Position += SHA256.HashSizeInBytes;
        writer.Write(save.Info.Automatic);
        save.Write(writer);
        writer.Flush();
        if (stream.Length > MaxBytes) throw new InvalidDataException("Campaign size limit exceeded.");
        stream.Position = digestAt + SHA256.HashSizeInBytes;
        var checksum = SHA256.HashData(stream);
        stream.Position = digestAt;
        stream.Write(checksum);
        stream.Flush(true);
    }

    private static CampaignSave Read(string path, Guid id)
    {
        using var stream = File.OpenRead(path);
        using var reader = new BinaryReader(stream);
        if (stream.Length > MaxBytes || !reader.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))
        {
            throw new InvalidDataException("Invalid campaign header.");
        }
        var version = reader.ReadInt32();
        if (version is < 1 or > LevelVersion) throw new NotSupportedException("Unsupported campaign version.");
        var checksum = reader.ReadBytes(SHA256.HashSizeInBytes);
        var payloadAt = stream.Position;
        if (!SHA256.HashData(stream).AsSpan().SequenceEqual(checksum))
        {
            throw new InvalidDataException("Campaign checksum mismatch.");
        }
        stream.Position = payloadAt;
        // Version 1 predates automatic saves. Its checkpoints are all manual.
        var kind = version == 1 ? 0 : reader.ReadByte();
        if (kind > 1) throw new InvalidDataException("Invalid checkpoint type.");
        // Before version 3 every player had to be present at every restart.
        if (version == LevelVersion && kind != 1) throw new InvalidDataException("Expected an automatic level checkpoint.");
        var save = CampaignSave.Read(reader, automatic: kind == 1, hasInnMask: version >= TownVersion, hasLevel: version == LevelVersion);
        if (save.Info.Id != id) throw new InvalidDataException("The world belongs to another campaign.");
        return save;
    }

    internal static bool IsFileError(Exception error) =>
        error is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException or CryptographicException;
}
