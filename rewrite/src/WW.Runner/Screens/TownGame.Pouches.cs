using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;

namespace WW.Runner.Screens;

// new: a roster holds the keys only. Give each arriving roster fresh keys in the shared adventure.
public sealed partial class TownGame
{
    /// <summary>The key used to carry a guest's pouch contents in the town file message.</summary>
    public const string PouchFile = "Pouches.wwp";
    private byte[]? _incomingPouches;
    private PouchContents? _sessionPouches;

    /// <summary>An empty update clears the pouches. A damaged record must never clear them.</summary>
    public static bool IsCompletePouchFile(ReadOnlySpan<byte> bytes) => ParsePouches(bytes) is not null;

    private static PouchContents? ParsePouches(ReadOnlySpan<byte> bytes)
    {
        var record = ExtrasRecord.Parse(bytes);
        return record.Problem is null ? record.Extras.Pouches : null;
    }

    internal static PouchContents ReadPouches(ReadOnlySpan<byte> bytes) =>
        ParsePouches(bytes) ?? throw new InvalidDataException("The roster's pouch file is damaged or unsupported.");

    internal void JoinPouches(PouchContents shared)
    {
        _sessionPouches = shared;
        ImportPouches(shared, _incomingPouches);
        _incomingPouches = null;
    }

    /// <summary>Start a new adventure with the local roster's contents. A continued save already has its own table.</summary>
    public void RestorePouches(byte[]? contents) => ImportPouches(Folder.Extras.Pouches, contents);

    // Rewrite the keys together. A partial roster could link an untouched key to another character's new pouch.
    private void ImportPouches(PouchContents shared, byte[]? incoming)
    {
        var source = incoming is null ? null : ReadPouches(incoming);
        var updated = new RosterFile(Roster.Bytes());
        var rewritten = false;
        foreach (var slot in RosterSlots())
        {
            var member = updated.Read(slot);
            var changed = false;
            foreach (var pouch in member.Items.Where(KeyedPouch))
            {
                var key = pouch.PouchKey;
                pouch.PouchKey = PouchContents.None;
                // Missing data and a second copy of the same key both mean an empty pouch.
                if (source is not null && source.ByKey.Remove(key, out var contents) && FitsPouch(contents))
                {
                    shared.Open(pouch).AddRange(contents);
                }
                changed |= pouch.PouchKey != key;
            }
            if (changed)
            {
                updated.WriteRecord(slot, member);
                rewritten = true;
            }
        }
        if (rewritten)
        {
            Roster.Restore(updated.Bytes());
        }
    }

    private bool FitsPouch(List<PouchItem> contents)
    {
        var placed = new List<PouchItem>();
        IconSize Icon(int id) => _content.Icons[ItemKinds[id].Icon];
        foreach (var entry in contents)
        {
            var id = entry.Item.Id;
            if (id <= 0 || id >= ItemKinds.Count || !PouchRules.Takes(ItemKinds[id])
                || !PouchRules.Fits(PouchRules.Grid(placed, Icon), entry.Cell, Icon(id)))
            {
                return false;
            }
            placed.Add(entry);
        }
        return placed.Count > 0;
    }

    private bool KeyedPouch(InventoryItem item) => item.Id > 0 && item.Id < ItemKinds.Count &&
        PouchRules.IsPouch(ItemKinds[item.Id]) && item.PouchKey != PouchContents.None;

    private IEnumerable<int> RosterSlots() => Enumerable.Range(0, Roster.Places.Length).Where(slot => Roster.Places[slot] != 0);

    /// <summary>Only the pouches owned by this roster, even when other players share the table.</summary>
    public byte[] RosterPouches()
    {
        var shared = _sessionPouches ?? Folder.Extras.Pouches;
        // An empty update clears the previous checkpoint after the last item leaves a pouch.
        if (shared.ByKey.Count == 0)
        {
            return [];
        }
        var owned = new GameExtras();
        foreach (var pouch in RosterSlots().SelectMany(slot => Roster.Read(slot).Items).Where(KeyedPouch))
        {
            if (shared.ByKey.TryGetValue(pouch.PouchKey, out var contents))
            {
                owned.Pouches.ByKey[pouch.PouchKey] = contents;
                owned.Pouches.NextKey = Math.Max(owned.Pouches.NextKey, pouch.PouchKey + 1);
            }
        }
        return owned.Pouches.IsEmpty ? [] : ExtrasRecord.Write(owned);
    }
}
