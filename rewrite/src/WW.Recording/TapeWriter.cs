using System.IO.Compression;

namespace WW.Recording;

/// <summary>
/// The recording's tape in memory: bytes appended as they come, packed in independent chunks (a chunk of raw bytes is packed when it is full), so a
/// snapshot can be taken while the session goes on and the cost of a write is a copy. It stops growing at <see cref="Limit"/> packed bytes: the end
/// of a longer session is not in it (<see cref="Full"/>).
/// </summary>
// new: not in the original; the memory of the input recording of a problem report; after Darklands Restoration's TapeWriter
public sealed class TapeWriter
{
    /// <summary>The packed bytes the tape may hold (a recording stops growing here).</summary>
    public const long Limit = 12L * 1024 * 1024;

    private const int ChunkBytes = 64 * 1024;
    private readonly List<byte[]> _chunks = [];
    private readonly MemoryStream _open = new();
    private readonly Lock _gate = new();
    private long _packed;

    /// <summary>True once the limit was reached: nothing more is kept.</summary>
    public bool Full { get; private set; }

    /// <summary>The packed size so far, in bytes (about: the chunk being filled is not packed yet).</summary>
    public long PackedBytes
    {
        get
        {
            lock (_gate)
            {
                return _packed + (_open.Length / 4);
            }
        }
    }

    /// <summary>Appends bytes.</summary>
    public void Write(ReadOnlySpan<byte> bytes)
    {
        lock (_gate)
        {
            if (Full)
            {
                return;
            }
            _open.Write(bytes);
            if (_open.Length >= ChunkBytes)
            {
                Seal();
            }
        }
    }

    /// <summary>The tape so far as bytes (chunk count, then each chunk's length and packed bytes); the session goes on.</summary>
    public byte[] Snapshot()
    {
        lock (_gate)
        {
            using var result = new MemoryStream();
            using var writer = new BinaryWriter(result);
            var pending = _open.Length > 0 ? Pack(_open.GetBuffer().AsSpan(0, (int)_open.Length)) : null;
            writer.Write(_chunks.Count + (pending is null ? 0 : 1));
            foreach (var chunk in pending is null ? _chunks : _chunks.Append(pending))
            {
                writer.Write(chunk.Length);
                writer.Write(chunk);
            }
            writer.Flush();
            return result.ToArray();
        }
    }

    /// <summary>The raw bytes of a tape <see cref="Snapshot"/> made.</summary>
    public static byte[] Unpack(byte[] snapshot)
    {
        using var reader = new BinaryReader(new MemoryStream(snapshot));
        using var all = new MemoryStream();
        for (var count = reader.ReadInt32(); count > 0; count--)
        {
            var packed = reader.ReadBytes(reader.ReadInt32());
            using var deflate = new DeflateStream(new MemoryStream(packed), CompressionMode.Decompress);
            deflate.CopyTo(all);
        }
        return all.ToArray();
    }

    private void Seal()
    {
        _chunks.Add(Pack(_open.GetBuffer().AsSpan(0, (int)_open.Length)));
        _packed += _chunks[^1].Length;
        _open.SetLength(0);
        Full = _packed >= Limit;
    }

    private static byte[] Pack(ReadOnlySpan<byte> raw)
    {
        using var packed = new MemoryStream();
        using (var deflate = new DeflateStream(packed, CompressionLevel.Fastest, leaveOpen: true))
        {
            deflate.Write(raw);
        }
        return packed.ToArray();
    }
}
