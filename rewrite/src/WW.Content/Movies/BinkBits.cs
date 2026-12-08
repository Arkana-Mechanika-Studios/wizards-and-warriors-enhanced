using System.Buffers.Binary;

namespace WW.Content.Movies;

/// <summary>
/// A Bink packet's bits: the packet is 32-bit little-endian words read from each word's lowest bit, which is the bytes in turn, each from its lowest bit.
/// A number of n bits has its first-read bit lowest. Reading past the end gives a format error.
/// </summary>
// new: the format's bit order (the public Bink video description); the game's player reads the same words inside ExpandBink
internal ref struct BinkBits
{
    private readonly ReadOnlySpan<byte> _data;
    private readonly string _what;
    private long _position;

    /// <summary>Starts at the packet's first bit.</summary>
    public BinkBits(ReadOnlySpan<byte> data, string what)
    {
        _data = data;
        _what = what;
        _position = 0;
    }

    /// <summary>Bits left.</summary>
    public readonly long Left => ((long)_data.Length * 8) - _position;

    /// <summary>The next <paramref name="count"/> bits (0 to 32) as a number.</summary>
    public uint Read(int count)
    {
        var value = Peek(count);
        Skip(count);
        return value;
    }

    /// <summary>The next bit.</summary>
    public bool ReadBit() => Read(1) != 0;

    /// <summary>The next <paramref name="count"/> bits (0 to 32) without moving; bits past the end read as 0.</summary>
    public readonly uint Peek(int count)
    {
        var at = (int)(_position >> 3);
        ulong window;
        if (at + 8 <= _data.Length)
        {
            window = BinaryPrimitives.ReadUInt64LittleEndian(_data[at..]);
        }
        else
        {
            window = 0;
            for (var i = _data.Length - 1; i >= at; i--)
            {
                window = (window << 8) | _data[i];
            }
        }
        return (uint)((window >> (int)(_position & 7)) & ((1UL << count) - 1));
    }

    /// <summary>Moves on by <paramref name="count"/> bits.</summary>
    /// <exception cref="ContentFormatException">The packet has fewer bits left.</exception>
    public void Skip(int count)
    {
        _position += count;
        if (_position > (long)_data.Length * 8)
        {
            throw new ContentFormatException($"{_what}: the packet's bits run out");
        }
    }

    /// <summary>Moves to the next 32-bit word's start, if not at one (or to the end, in a packet that is not whole words).</summary>
    public void AlignToWord() => _position = Math.Min((_position + 31) & ~31L, (long)_data.Length * 8);
}
