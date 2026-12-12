using System.Buffers.Binary;
using System.Globalization;
using System.Text;

namespace WW.Content.Mods;

/// <summary>How a field's bytes hold its value.</summary>
// new: not in the original; the field kinds of the record layouts a mod changes
public enum FieldKind
{
    /// <summary>A signed byte.</summary>
    Int8,

    /// <summary>An unsigned byte.</summary>
    UInt8,

    /// <summary>A signed 16-bit word, little-endian.</summary>
    Int16,

    /// <summary>An unsigned 16-bit word, little-endian (flags, masks).</summary>
    UInt16,

    /// <summary>A signed 32-bit word, little-endian.</summary>
    Int32,

    /// <summary>An unsigned 32-bit word, little-endian (flags, masks).</summary>
    UInt32,

    /// <summary>A text of printable ASCII ended by a zero byte, the rest of the field zero (a name); a text that fills the field has no zero byte.</summary>
    Text,

    /// <summary>Bytes no reader decodes, as hexadecimal digits (two a byte).</summary>
    Raw,
}

/// <summary>One field of a record: its name in a mod's files, where it lies in the record and how its bytes hold the value.</summary>
/// <param name="Name">Its name ("price", "resistances.4", "damage.sides").</param>
/// <param name="Offset">Its first byte from the record's start.</param>
/// <param name="Kind">How its bytes hold the value.</param>
/// <param name="Size">Its bytes.</param>
// new: not in the original; a field of the layouts the readers decode (WW.Content.Records, WW.Content.ExeTables)
public sealed record ModField(string Name, int Offset, FieldKind Kind, int Size)
{
    /// <summary>The value the field's bytes hold: a whole number (<see cref="long"/>) or, for a text or raw field, a string.</summary>
    public object Read(ReadOnlySpan<byte> record)
    {
        var at = record.Slice(Offset, Size);
        return Kind switch
        {
            FieldKind.Int8 => (long)(sbyte)at[0],
            FieldKind.UInt8 => (long)at[0],
            FieldKind.Int16 => (long)BinaryPrimitives.ReadInt16LittleEndian(at),
            FieldKind.UInt16 => (long)BinaryPrimitives.ReadUInt16LittleEndian(at),
            FieldKind.Int32 => (long)BinaryPrimitives.ReadInt32LittleEndian(at),
            FieldKind.UInt32 => (long)BinaryPrimitives.ReadUInt32LittleEndian(at),
            FieldKind.Text => Encoding.ASCII.GetString(at.IndexOf((byte)0) is var end and >= 0 ? at[..end] : at),
            _ => Convert.ToHexStringLower(at),
        };
    }

    /// <summary>Writes <paramref name="value"/> (as <see cref="Check"/> accepts it) into the record.</summary>
    public void Write(Span<byte> record, object value)
    {
        var at = record.Slice(Offset, Size);
        switch (Kind)
        {
            case FieldKind.Text:
                at.Clear();
                Encoding.ASCII.GetBytes((string)value, at);
                break;
            case FieldKind.Raw:
                Convert.FromHexString((string)value).CopyTo(at);
                break;
            default:
                var number = (long)value;
                for (var i = 0; i < Size; i++)
                {
                    at[i] = (byte)(number >> (8 * i));
                }
                break;
        }
    }

    /// <summary>Why <paramref name="value"/> cannot be the field's (a number out of its range, a text too long or not printable ASCII), or null.</summary>
    public string? Check(object value)
    {
        if (Kind is FieldKind.Text or FieldKind.Raw)
        {
            return value is not string text ? "is to be a text in quotes"
                : Kind == FieldKind.Text && text.Length > Size ? $"is longer than {Size} letters"
                : Kind == FieldKind.Text && text.Any(c => c is < ' ' or > '~') ? "holds a letter outside printable ASCII (a translation belongs in a language pack)"
                : Kind == FieldKind.Raw && (text.Length != 2 * Size || !text.All(char.IsAsciiHexDigit)) ? $"is to be {2 * Size} hexadecimal digits"
                : null;
        }
        var (least, most) = Range;
        return value is not long number ? "is to be a whole number"
            : number < least || number > most ? $"is {number}, outside {least.ToString(CultureInfo.InvariantCulture)} to {most.ToString(CultureInfo.InvariantCulture)}"
            : null;
    }

    // the numbers a field of a numeric kind holds
    private (long Least, long Most) Range => Kind switch
    {
        FieldKind.Int8 => (sbyte.MinValue, sbyte.MaxValue),
        FieldKind.UInt8 => (0, byte.MaxValue),
        FieldKind.Int16 => (short.MinValue, short.MaxValue),
        FieldKind.UInt16 => (0, ushort.MaxValue),
        FieldKind.Int32 => (int.MinValue, int.MaxValue),
        _ => (0, uint.MaxValue),
    };
}

/// <summary>Where a table a mod changes lies: in a data file of the game folder, or in the program's data (deep6.exe, at a virtual address).</summary>
// new: not in the original
public enum TablePlace
{
    /// <summary>A file of records after a header record whose first word is the count (D6ITEM.DAT): records numbered from 1.</summary>
    DataFile,

    /// <summary>A table in deep6.exe's data segment at a virtual address, of a fixed count.</summary>
    Program,
}

/// <summary>
/// A table of the game a mod changes by record and field: its name in a mod's files, where it lies, how its records are numbered and spaced, and its fields. The
/// record <c>n</c> starts <c>(n - First) * Stride</c> bytes after the table's start (a data file's: after its header record).
/// </summary>
/// <param name="Name">Its name in a mod's files ("items").</param>
/// <param name="InRules">It belongs in <c>rules.json</c> (the experience and class skill tables), not under <c>data/</c>.</param>
/// <param name="File">The game file that holds it ("D6ITEM.DAT", "deep6.exe").</param>
/// <param name="Place">A data file's records, or a table of the program.</param>
/// <param name="Address">The program's table's virtual address (0 for a data file).</param>
/// <param name="First">The first record's number.</param>
/// <param name="Count">The records the game's table holds.</param>
/// <param name="Stride">The bytes from one record to the next.</param>
/// <param name="Fields">The fields, by name.</param>
// new: not in the original
public sealed record ModTable(string Name, bool InRules, string File, TablePlace Place, uint Address, int First, int Count, int Stride, IReadOnlyList<ModField> Fields)
{
    /// <summary>The field of a name, or null.</summary>
    public ModField? Field(string name) => Fields.FirstOrDefault(f => f.Name == name);

    /// <summary>The record's offset from the table's start.</summary>
    public int RecordOffset(int record) => (record - First) * Stride;

    /// <summary>
    /// A program table whose records lie apart (the shops' first stocks, each its own array): each record's virtual address, by number from
    /// <see cref="First"/>; null: the records follow each other from <see cref="Address"/>.
    /// </summary>
    public IReadOnlyList<uint>? RecordAddresses { get; init; }

    /// <summary>A program table's record's virtual address.</summary>
    public uint AddressOf(int record) => RecordAddresses is { } apart ? apart[record - First] : Address + (uint)RecordOffset(record);
}
