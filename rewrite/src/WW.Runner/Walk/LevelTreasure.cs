using WW.Content.Records;
using WW.Content.Saves;
using WW.Core.Items;
using WW.Runner.Assets;

namespace WW.Runner.Walk;

/// <summary>
/// What the walk's boxes read from the files: the level's locks and traps (<c>D6TRAPnn.DAT</c>, with the save's run-time fields over them) and the
/// treasure records and lists (<c>D6TREAS.DAT</c>, <c>D6TRLIST.DAT</c>). Missing files give none.
/// </summary>
// orig: InitSpokeTraps_ (traps.c), SegRead_EventData_ (segwrite.c), LoadTreasureLists_ (treasure.c)
// new: composed as data for the walk
public static class LevelTreasure
{
    private const string TreasureFile = "D6TREAS.DAT", ListFile = "D6TRLIST.DAT";

    // A chest can open between visits. Capture the live lock and trap state
    // alongside the visible prop so returning cannot roll its treasure again.
    internal static List<SavedTrap> TrapRecords(IEnumerable<Trap> traps) =>
        [.. traps.Select((t, i) => new SavedTrap(i, t.Kinds, t.Kind, t.State, t.Inspected, t.SetOffs, [.. t.Ratings]))];

    /// <summary>The level's traps: the file's records, then each saved trap's run-time fields over its record (the kinds, the kind, the state, the inspections, the set-offs, the ratings).</summary>
    // orig: InitSpokeTraps_ (traps.c)
    // orig: SegRead_EventData_ (segwrite.c); the traps' loop
    // +4, +8, +0xC, +0x10, +0x12 and the six bytes at +0x16
    public static IReadOnlyList<Trap> Traps(int spoke, SegmentEvents? saved, IGameFiles files)
    {
        var name = $"D6TRAP{spoke:00}.DAT";
        if (!files.Exists(name))
        {
            return [];
        }
        var traps = TrapReader.Read(files.Read(name));
        foreach (var s in saved?.Traps ?? [])
        {
            if (s.Trap < 0 || s.Trap >= traps.Count)
            {
                continue;
            }
            var t = traps[s.Trap];
            t.Kinds = s.Mask;
            t.Kind = s.Type;
            t.State = s.Locked;
            t.Inspected = s.Difficulty;
            t.SetOffs = s.Attempts;
            for (var i = 0; i < t.Ratings.Length && i < s.RunTime.Count; i++)
            {
                t.Ratings[i] = s.RunTime[i];
            }
        }
        return traps;
    }

    /// <summary>The treasure records by number, none where the file is missing.</summary>
    public static IReadOnlyList<IReadOnlyList<Core.Items.TreasureEntry>?> Records(IGameFiles files) => files.Exists(TreasureFile) ? TreasureTables.Records(files.Read(TreasureFile)) : [];

    /// <summary>The treasure lists by number, none where the file is missing.</summary>
    // orig: DoneTreasureLists_ (treasure.c); our loader's own managed treasure lists belong to the loaded game
    public static IReadOnlyList<TreasureList> Lists(IGameFiles files) => files.Exists(ListFile) ? TreasureTables.Lists(files.Read(ListFile)) : [];
}
