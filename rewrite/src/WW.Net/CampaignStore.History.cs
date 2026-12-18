using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Net;

// new: The primary always points to the last completed write. Rotation happens in that same replace.
public sealed partial class CampaignStore
{
    private History HistoryOf(Guid id) => new(DirectoryOf(id), id);

    // new: Only keep metadata for the older worlds. Open the selected one again when the host resumes.
    private sealed class History
    {
        private readonly string[] _automaticCopies = ["auto-1.d7w", "auto-2.d7w", "auto-3.d7w"];
        private readonly string _directory;
        private readonly Guid _id;
        private readonly Dictionary<string, CampaignInfo?> _copies = [];

        public History(string directory, Guid id)
        {
            _directory = directory;
            _id = id;
            Primary = Open(Current);
        }

        public CampaignSave? Primary { get; }
        public bool HasFiles => Directory.EnumerateFiles(_directory, "*.d7w").Any();

        // A healthy primary can be resumed even if a backup is in use. Decode backups only
        // when listing recovery choices or choosing which file to rotate.
        private CampaignInfo? Copy(string name)
        {
            if (!_copies.TryGetValue(name, out var saved))
            {
                saved = Open(name)?.Info;
                _copies.Add(name, saved);
            }
            return saved;
        }

        // A locked file or an unknown version must stop a write. Neither is evidence of corruption.
        private CampaignSave? Open(string name)
        {
            var path = Path.Combine(_directory, name);
            try { return Read(path, _id); }
            catch (Exception error) when (error is FileNotFoundException or InvalidDataException or EndOfStreamException) { return null; }
        }

        public IEnumerable<CampaignInfo> Choices()
        {
            if (Primary is not null) yield return Primary.Info;
            var backups = _automaticCopies.Prepend(Backup).Select(Copy).OfType<CampaignInfo>()
                .OrderByDescending(info => info.Generation).ToArray();
            var latest = Primary?.Info ?? backups.FirstOrDefault();
            if (latest is null)
            {
                if (HasFiles) throw new InvalidDataException("No valid campaign checkpoint remains.");
                yield break;
            }
            foreach (var copy in backups)
            {
                yield return copy with { Recovery = true, Head = (latest.Revision, latest.Generation) };
            }
        }

        public void Check(CampaignInfo selected)
        {
            if (!Choices().Any(info => info.Revision == selected.Revision && info.Generation == selected.Generation &&
                info.Recovery == selected.Recovery && info.Head == selected.Head))
            {
                throw new InvalidDataException("The selected campaign has changed.");
            }
        }

        public CampaignSave Load(CampaignInfo selected)
        {
            Check(selected);
            if (!selected.Recovery) return Primary!;
            var name = _copies.First(pair => pair.Value?.Revision == selected.Revision).Key;
            var saved = Read(Path.Combine(_directory, name), _id);
            if (saved.Info.Revision != selected.Revision) throw new InvalidDataException("The backup has changed.");
            return saved;
        }

        // Rotate by generation, independent of the host's clock or intervening manual saves.
        public string Destination()
        {
            if (Primary!.Info.Automatic)
            {
                var oldest = _automaticCopies.MinBy(file => Copy(file)?.Generation ?? 0)!;
                return Path.Combine(_directory, oldest);
            }
            // Refuse to overwrite a locked or unsupported manual backup.
            Copy(Backup);
            return Path.Combine(_directory, Backup);
        }
    }
}
