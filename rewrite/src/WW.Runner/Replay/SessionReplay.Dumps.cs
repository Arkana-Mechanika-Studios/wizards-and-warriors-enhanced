namespace WW.Runner.Replay;

// new: the replay's diagnosis against dumps of the original's memory (trace.c D6PLAT_TRACE_DUMP)
public sealed partial class SessionReplay
{
    /// <summary>Dumps of the original's creature records (<c>gMonster</c>, 680 bytes a slot) by frame number (trace.c <c>D6PLAT_TRACE_DUMP</c>): a diagnosis, compared by field at those lines.</summary>
    public IReadOnlyDictionary<int, byte[]> CreatureDumps { get; set; } = new Dictionary<int, byte[]>();

    /// <summary>Per dumped frame the replay reached: the mapped creature fields that differ from the dump (slot, field, original, product).</summary>
    public SortedDictionary<int, List<(int Slot, string Field, uint Original, uint Product)>> DumpDifferences { get; } = [];

    /// <summary>Dumps of the original's graphic objects (the ones the <c>obj</c> column hashes, trace.c <c>obj_&lt;frame&gt;.bin</c>) by frame number: a diagnosis, as the creatures'.</summary>
    public IReadOnlyDictionary<int, byte[]> ObjectDumps { get; set; } = new Dictionary<int, byte[]>();

    /// <summary>Per dumped frame the replay reached: the objects' hashed fields that differ from the dump (index, field, original, product).</summary>
    public SortedDictionary<int, List<(int Index, string Field, uint Original, uint Product)>> ObjectDumpDifferences { get; } = [];

    // the creature and object fields that differ from the dumps of the original's memory at a line (a diagnosis only)
    private void CompareWithDumps(int frame)
    {
        if (CreatureDumps.TryGetValue(frame, out var records) && !DumpDifferences.ContainsKey(frame))
        {
            DumpDifferences[frame] = _columns.FieldDifferences(records);
        }
        if (ObjectDumps.TryGetValue(frame, out var objects) && !ObjectDumpDifferences.ContainsKey(frame))
        {
            ObjectDumpDifferences[frame] = _columns.ObjectDifferences(objects);
        }
    }
}
