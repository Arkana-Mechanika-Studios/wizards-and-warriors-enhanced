using System.Buffers.Binary;
using System.Text;

namespace WW.Content;

/// <summary>
/// Sequential little-endian reader over one file's bytes. The only place where readers meet raw bytes; every read is range
/// checked and a short or malformed file raises <see cref="ContentFormatException"/> naming the file kind and position.
/// </summary>
// new: replaces the original's fread/memcpy of structs straight into memory (each loader does it its own way)
public sealed class ByteReader
{
    private readonly ReadOnlyMemory<byte> _data;
    private readonly string _what;

    /// <summary>Starts at offset 0. <paramref name="what"/> names the format ("BSP", "TWD") for error messages.</summary>
    public ByteReader(ReadOnlyMemory<byte> data, string what)
    {
        _data = data;
        _what = what;
    }

    /// <summary>Current offset from the start of the file.</summary>
    public int Position { get; private set; }

    /// <summary>Total number of bytes.</summary>
    public int Length => _data.Length;

    /// <summary>Bytes left after <see cref="Position"/>.</summary>
    public int Remaining => _data.Length - Position;

    /// <summary>Moves to an absolute offset (0..Length).</summary>
    public void Seek(int offset)
    {
        if (offset < 0 || offset > _data.Length)
        {
            throw Fail($"seek to {offset} outside 0..{_data.Length}");
        }
        Position = offset;
    }

    /// <summary>Skips <paramref name="count"/> bytes.</summary>
    public void Skip(int count) => Seek(checked(Position + count));

    /// <summary>Reads one unsigned byte.</summary>
    public byte ReadByte() => Take(1)[0];

    /// <summary>Reads one signed byte.</summary>
    public sbyte ReadSByte() => unchecked((sbyte)Take(1)[0]);

    /// <summary>Reads a 16-bit unsigned integer.</summary>
    public ushort ReadUInt16() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

    /// <summary>Reads a 16-bit signed integer.</summary>
    public short ReadInt16() => BinaryPrimitives.ReadInt16LittleEndian(Take(2));

    /// <summary>Reads a 32-bit unsigned integer.</summary>
    public uint ReadUInt32() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

    /// <summary>Reads a 32-bit signed integer.</summary>
    public int ReadInt32() => BinaryPrimitives.ReadInt32LittleEndian(Take(4));

    /// <summary>Reads a 32-bit IEEE float.</summary>
    public float ReadSingle() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));

    /// <summary>Reads <paramref name="count"/> bytes as a copy.</summary>
    public byte[] ReadBytes(int count) => Take(count).ToArray();

    /// <summary>Reads a fixed-size zero-padded ASCII string (the original's char name[N]); stops at the first NUL.</summary>
    public string ReadFixedString(int size)
    {
        var span = Take(size);
        var end = span.IndexOf((byte)0);
        return Encoding.ASCII.GetString(end < 0 ? span : span[..end]);
    }

    /// <summary>Reads the next <paramref name="count"/> bytes without copying; the span is valid for the life of the data.</summary>
    public ReadOnlySpan<byte> Take(int count)
    {
        if (count < 0 || count > Remaining)
        {
            throw Fail($"read of {count} bytes at {Position} runs past the end ({_data.Length})");
        }
        var span = _data.Span.Slice(Position, count);
        Position += count;
        return span;
    }

    /// <summary>Builds the error for a malformed file, with the position.</summary>
    public ContentFormatException Fail(string message) => new($"{_what}: {message} (at offset {Position})");
}

/// <summary>Raised when a game file does not have the layout its reader expects.</summary>
// new: replaces the original's crash-or-garbage on a bad file
public sealed class ContentFormatException : Exception
{
    /// <summary>Creates the exception with a message naming the format and offset.</summary>
    public ContentFormatException(string message) : base(message)
    {
    }

    /// <summary>Creates the exception for a reason the player is told in words (<see cref="Reason"/>); its message is the reason's key and arguments.</summary>
    public ContentFormatException(TextReason reason) : base(reason.ToString()) => Reason = reason;

    /// <summary>Why, for the player (the host puts it in words), or null: the message is a fault line.</summary>
    public TextReason? Reason { get; }
}
