using System.Numerics;

namespace WW.Content.Movies;

/// <summary>
/// One of a Bink plane's nine value streams (block types, colours, motion ...): its values come in bursts for many blocks at once, read before a row of
/// blocks whenever the stream holds none, and the blocks take them in order. Each kind of stream has its own burst coding.
/// </summary>
// new: the format's bundles (the public Bink video description); the game's player keeps the same nine streams inside ExpandBink
internal sealed class BinkBundle
{
    private readonly string _what;
    private short[] _values = [];
    private int _countBits;
    private int _count;
    private int _next;
    private bool _finished;

    /// <summary>A stream of the plane called <paramref name="what"/> in messages, its values coded with the trees of <paramref name="tables"/>.</summary>
    public BinkBundle(string what, BinkTables tables) => (_what, Tree) = (what, new BinkTree(tables));

    /// <summary>The code tree of the stream's values (the colours' low halves; the two DC streams have none).</summary>
    public BinkTree Tree { get; }

    /// <summary>Empties the stream for a new plane whose bursts hold up to <paramref name="largestBurst"/> + 511 values.</summary>
    public void Start(int largestBurst)
    {
        _countBits = BitOperations.Log2((uint)(largestBurst + 511)) + 1;
        if (_values.Length < 1 << _countBits)
        {
            _values = new short[1 << _countBits];
        }
        (_count, _next, _finished) = (0, 0, false);
    }

    /// <summary>The stream's next value.</summary>
    /// <exception cref="ContentFormatException">A block asks for a value the stream does not hold.</exception>
    public int Next() => _next < _count ? _values[_next++] : throw new ContentFormatException($"{_what}: a block needs a value its stream does not hold");

    /// <summary>Block types and sub-block types: one type for the burst, or types from the tree where 12 to 15 repeat the last type 4, 8, 12 or 32 times.</summary>
    public void FillTypes(ref BinkBits bits)
    {
        if (!BeginBurst(ref bits))
        {
            return;
        }
        if (bits.ReadBit())
        {
            _values.AsSpan(0, _count).Fill((short)bits.Read(4));
            return;
        }
        var last = 0;
        for (var i = 0; i < _count;)
        {
            var value = Tree.Next(ref bits);
            if (value < 12)
            {
                _values[i++] = (short)(last = value);
                continue;
            }
            var run = BinkTables.TypeRuns[value - 12];
            if (i + run > _count)
            {
                throw new ContentFormatException($"{_what}: a run of block types passes the burst's end");
            }
            _values.AsSpan(i, run).Fill((short)last);
            i += run;
        }
    }

    /// <summary>
    /// Colours: one colour for the burst or one per value; a colour's high half comes from the tree in <paramref name="highTrees"/> chosen by the last
    /// high half read (<paramref name="lastHigh"/>, kept from burst to burst), its low half from the stream's own tree.
    /// </summary>
    public void FillColours(ref BinkBits bits, BinkTree[] highTrees, ref int lastHigh)
    {
        if (!BeginBurst(ref bits))
        {
            return;
        }
        var single = bits.ReadBit();
        for (var i = 0; i < (single ? 1 : _count); i++)
        {
            lastHigh = highTrees[lastHigh].Next(ref bits);
            _values[i] = (short)((lastHigh << 4) | Tree.Next(ref bits));
        }
        if (single)
        {
            _values.AsSpan(1, _count - 1).Fill(_values[0]);
        }
    }

    /// <summary>Patterns: bytes of two values from the tree, the low half first.</summary>
    public void FillPatterns(ref BinkBits bits)
    {
        if (!BeginBurst(ref bits))
        {
            return;
        }
        for (var i = 0; i < _count; i++)
        {
            var low = Tree.Next(ref bits);
            _values[i] = (short)(low | (Tree.Next(ref bits) << 4));
        }
    }

    /// <summary>Motion: one value of 4 bits for the burst or values from the tree; a value that is not 0 is followed by its sign bit.</summary>
    public void FillMotion(ref BinkBits bits)
    {
        if (!BeginBurst(ref bits))
        {
            return;
        }
        var single = bits.ReadBit();
        for (var i = 0; i < (single ? 1 : _count); i++)
        {
            var value = single ? (int)bits.Read(4) : Tree.Next(ref bits);
            _values[i] = (short)(value != 0 && bits.ReadBit() ? -value : value);
        }
        if (single)
        {
            _values.AsSpan(1, _count - 1).Fill(_values[0]);
        }
    }

    /// <summary>Run lengths: one value of 4 bits for the burst or values from the tree.</summary>
    public void FillRuns(ref BinkBits bits)
    {
        if (!BeginBurst(ref bits))
        {
            return;
        }
        if (bits.ReadBit())
        {
            _values.AsSpan(0, _count).Fill((short)bits.Read(4));
            return;
        }
        for (var i = 0; i < _count; i++)
        {
            _values[i] = (short)Tree.Next(ref bits);
        }
    }

    /// <summary>
    /// DC values: a first value of 11 bits (<paramref name="signed"/>: 10 bits and a sign), then groups of up to 8 values, each group either repeating
    /// the running value or adding signed steps of the group's bit width to it.
    /// </summary>
    public void FillDc(ref BinkBits bits, bool signed)
    {
        const int FirstBits = 11, Group = 8;
        if (!BeginBurst(ref bits))
        {
            return;
        }
        var value = (int)bits.Read(signed ? FirstBits - 1 : FirstBits);
        if (signed && value != 0 && bits.ReadBit())
        {
            value = -value;
        }
        _values[0] = (short)value;
        for (var i = 1; i < _count; i += Group)
        {
            var stepBits = (int)bits.Read(4);
            for (var j = i; j < Math.Min(i + Group, _count); j++)
            {
                var step = stepBits == 0 ? 0 : (int)bits.Read(stepBits);
                value += step != 0 && bits.ReadBit() ? -step : step;
                _values[j] = checked((short)value);
            }
        }
    }

    // true when a burst is to be read now (the stream holds no values and is not finished for the plane) and it holds values
    private bool BeginBurst(ref BinkBits bits)
    {
        if (_finished || _next < _count)
        {
            return false;
        }
        (_count, _next) = ((int)bits.Read(_countBits), 0);
        _finished = _count == 0;
        return !_finished;
    }
}
