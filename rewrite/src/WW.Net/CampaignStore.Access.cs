using System.Security.Cryptography;
using System.Text.Json;
using WW.Runner.Menus;

namespace WW.Net;

// new: Restoring world.d7w or any earlier map must never restore a retired key.
// Keep the current access file next to the campaign directory, outside its backup rotation.
public sealed partial class CampaignStore
{
    private string AccessPath(Guid id) => Path.Combine(folder, $"{id:N}.access");
    private string RequiredPath(Guid id) => Path.Combine(DirectoryOf(id), "access.required");

    internal CampaignAccess? Access(Guid id)
    {
        var required = HasMarker(id);
        CampaignAccess access;
        try { access = ReadAccess(AccessPath(id), id); }
        catch (FileNotFoundException) when (!required) { return null; }

        // If the first enrolment stopped between the two files, finish it before
        // allowing a save or a replacement. Never recreate the access list itself.
        if (!required) RequireAccess(id);
        return access;
    }

    // File.Exists also returns false for a directory or a permission error.
    // Only a genuinely absent marker allows a pre-recovery world to enrol.
    private bool HasMarker(Guid id)
    {
        FileAttributes attributes;
        try { attributes = File.GetAttributes(RequiredPath(id)); }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
        if (attributes.HasFlag(FileAttributes.Directory)) throw new InvalidDataException("Invalid access marker.");
        return true;
    }

    private void RequireAccess(Guid id)
    {
        using var file = File.Open(RequiredPath(id), FileMode.OpenOrCreate, FileAccess.Write, FileShare.ReadWrite);
    }

    private static CampaignAccess ReadAccess(string path, Guid id)
    {
        using var file = File.OpenRead(path);
        if (file.Length is <= 32 or > 1024 * 1024) throw new InvalidDataException("Invalid access file size.");
        var digest = new byte[SHA256.HashSizeInBytes];
        var payload = new byte[file.Length - digest.Length];
        file.ReadExactly(digest);
        file.ReadExactly(payload);
        if (!SHA256.HashData(payload).AsSpan().SequenceEqual(digest)) throw new InvalidDataException("Damaged access file.");
        try
        {
            var access = JsonSerializer.Deserialize<CampaignAccess>(payload) ?? throw new InvalidDataException();
            access.Validate(id);
            return access;
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("Unreadable access file.", error);
        }
    }

    internal void CheckAccess(Guid id, Guid expected)
    {
        if ((Access(id)?.Revision ?? Guid.Empty) != expected)
        {
            throw new InvalidDataException("Player access has changed. Reopen this campaign.");
        }
    }

    // Use the world writer's lock for both kinds of change. Publish the entire new pair
    // of keys at once, only after it has survived a flush and a second read.
    internal void ChangeAccess(CampaignInfo info, Guid expected, CampaignAccess next)
    {
        var id = info.Id;
        next.Validate(id);
        var directory = DirectoryOf(id);
        Directory.CreateDirectory(directory);
        using var lease = WriterLock(directory);
        if (info.Generation > 0) HistoryOf(id).Check(info);
        CheckAccess(id, expected);

        var path = AccessPath(id);
        var pending = Path.Combine(folder, Path.GetRandomFileName());
        var payload = JsonSerializer.SerializeToUtf8Bytes(next);
        try
        {
            using (var output = OpenTemporary(pending))
            {
                output.Write(SHA256.HashData(payload));
                output.Write(payload);
                output.Flush(true);
            }
            if (ReadAccess(pending, id).Revision != next.Revision) throw new InvalidDataException("Incorrect access revision.");
            // An older world needs its first list before the marker to avoid lockout.
            // New worlds create the marker when Commit checks access before the first save.
            var first = expected == Guid.Empty;
            File.Move(pending, path, overwrite: !first);
            if (first && info.Generation > 0) RequireAccess(id);
        }
        finally
        {
            DiscardTemporary(pending);
        }
    }

    private static FileStream WriterLock(string directory) =>
        new(Path.Combine(directory, "writer.lock"), FileMode.OpenOrCreate, FileAccess.Write, FileShare.None);
}
