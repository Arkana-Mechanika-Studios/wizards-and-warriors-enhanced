using System.Text;

namespace WW.Core.Text;

/// <summary>One entry of the game's string table: a string's number and where its text starts in the table's file.</summary>
/// <param name="Id">The string's number (1000 and up).</param>
/// <param name="Offset">Where its text starts, from the start of the file.</param>
// orig: LoadStrings_ (d6string.c); the (id, offset) pairs after the count in D6STRING.DAT
public readonly record struct StringEntry(int Id, int Offset);

/// <summary>
/// The game's string table (D6STRING.DAT): every fixed text of the game by number, among them the fight's 241 combat strings. The whole file is the table, as in
/// the original, which loads it into one buffer and points each of its string arrays into it.
/// </summary>
// orig: _sysStringBuffer (d6string.c), LoadStrings_ (d6string.c), StringAddress_ (d6string.c); tests: WW.FunctionTests Window6Adapters
public sealed class StringTable
{
    /// <summary>The first combat string's number: <c>combatstr[k]</c> is string 3400 + k.</summary>
    // orig: LoadStrings_ (d6string.c); mov ebx, 0xD48 before the loop that fills _combatstr
    public const int CombatBase = 0xD48;

    /// <summary>How many combat strings LoadStrings_ fills (cmp edx, 0x3C4: 241 pointers).</summary>
    public const int CombatCount = 241;

    /// <summary>The number of the narrow "It" string MyName_ falls back to.</summary>
    public const int ItIndex = 214;

    private readonly IReadOnlyList<StringEntry> _entries;
    private readonly byte[] _file;

    /// <summary>Builds the table over the file's bytes and its entries, in the file's order (by number).</summary>
    public StringTable(IReadOnlyList<StringEntry> entries, byte[] file)
    {
        _entries = entries;
        _file = file;
    }

    /// <summary>How many strings there are.</summary>
    public int Count => _entries.Count;

    /// <summary>Every string's number, in the file's order.</summary>
    // new: the language packs' table of the game's texts lists every string
    public IEnumerable<int> Ids => _entries.Select(e => e.Id);

    /// <summary>Where string <paramref name="id"/>'s text starts in the file; <see cref="KeyNotFoundException"/> where the original stops with "string not found".</summary>
    // orig: StringAddress_ (d6string.c)
    // as the original behaves: the probe starts at the last entry with a step of count - 1; a probe below the number moves the floor past
    // it; the step halves (rounding toward zero) until the probe floor + step lies inside the table; a step of 0 that still misses is the original's D6Err_
    public int Address(int id)
    {
        var count = _entries.Count;
        if (count <= 0)
        {
            throw new KeyNotFoundException("the string table is empty");
        }
        var probe = count - 1;
        var floor = 0;
        var step = probe;
        while (true)
        {
            if (probe >= count)
            {
                throw new KeyNotFoundException($"string {id} not found");
            }
            var e = _entries[probe];
            if (e.Id == id)
            {
                return e.Offset;
            }
            if (step == 0)
            {
                throw new KeyNotFoundException($"string {id} not found");
            }
            if (e.Id < id)
            {
                floor = probe + 1;
            }
            int half;
            do
            {
                half = step / 2;
                probe = floor + half;
                step = half;
            }
            while (probe >= count && half > 0);
        }
    }

    /// <summary>String <paramref name="id"/>'s text: the bytes from its address to the next zero, one character a byte.</summary>
    // orig: LoadStrings_ (d6string.c), StringAddress_ (d6string.c); the pointers are _sysStringBuffer plus the address
    public string Text(int id) => CString(_file, Address(id));

    /// <summary><c>combatstr[k]</c>: the fight's k-th string.</summary>
    // orig: _combatstr (d6string.c); filled by LoadStrings_ (d6string.c) from string 3400 on
    public string Combat(int k) => (uint)k < CombatCount ? Text(CombatBase + k) : throw new ArgumentOutOfRangeException(nameof(k), k, "combatstr has 241 entries");

    /// <summary>The C string at <paramref name="offset"/>: up to the next zero byte or the end, one character a byte (Latin-1, as the game's 8-bit text).</summary>
    // new: the original points into the buffer; here the text is copied out once it is asked for
    public static string CString(byte[] bytes, int offset)
    {
        var end = Array.IndexOf(bytes, (byte)0, offset);
        return Encoding.Latin1.GetString(bytes, offset, (end < 0 ? bytes.Length : end) - offset);
    }
}
