namespace WW.Content.Records;

/// <summary>
/// One fixed-record database file: record 0 is a header whose first four bytes hold the record count, records 1..count follow.
/// The record number is the identity every other file refers to (object lists, scripts, treasure, shops).
/// </summary>
/// <typeparam name="T">The decoded record type.</typeparam>
/// <param name="Header">All bytes of record 0 (count plus the editor's stale bytes); kept so a file can be written back unchanged.</param>
/// <param name="Records">Records 1..count in order; <c>Records[0]</c> is record number 1.</param>
// orig: LoadItems_ (deep6.c), LoadTreasureLists_ (treasure.c), LoadTriggerData_ (events.c); every database loader does lseek(index * size)
public sealed record RecordTable<T>(ReadOnlyMemory<byte> Header, IReadOnlyList<T> Records)
{
    /// <summary>The record with the given 1-based number, as the rest of the game refers to it.</summary>
    public T this[int number] => Records[number - 1];
}
