namespace WW.Host.Common;

// new: The last displayed frame still owns its floor map while we build the next.
// Share identical stretches within that snapshot, leaving the builder free to move on.
internal sealed class StrategicColumns
{
    private const int Size = StrategicRoom.Size;
    private const int Run = 8;
    private readonly ushort[] _offsets;
    private readonly uint[] _values;

    public int Length => Size * Size;
    public uint this[int index] => _offsets.Length == 0 ? _values[0]
        : _values[_offsets[index / Run] + index % Run];

    public StrategicColumns(uint uniform)
    {
        _offsets = [];
        _values = [uniform];
    }

    public StrategicColumns(ReadOnlySpan<uint> source, Span<uint> scratch)
    {
        _offsets = new ushort[Length / Run];
        var used = 0;
        for (var i = 0; i < Length; i += Run)
        {
            var block = source.Slice(i, Run);
            var slot = i / Run;
            if (i >= Run && block.SequenceEqual(source.Slice(i - Run, Run)))
            {
                _offsets[slot] = _offsets[slot - 1];
            }
            else if (i >= Size && block.SequenceEqual(source.Slice(i - Size, Run)))
            {
                _offsets[slot] = _offsets[slot - Size / Run];
            }
            else
            {
                _offsets[slot] = checked((ushort)used);
                block.CopyTo(scratch[used..]);
                used += Run;
            }
        }
        _values = scratch[..used].ToArray();
    }
}
