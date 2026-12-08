namespace WW.Content.Movies;

/// <summary>
/// One use of a Bink code tree in a plane: which of the sixteen fixed trees, and the order of the sixteen symbols over its leaves, both read from the
/// plane's head. A value is a code read from the bits, its leaf, and the symbol at that leaf.
/// </summary>
// new: the format's tree coding (the public Bink video description: a tree number, then the symbols by selection or by a merge shuffle)
internal sealed class BinkTree
{
    private const int Leaves = BinkTables.Leaves;

    private readonly BinkTables _tables;
    private readonly byte[] _symbols = new byte[Leaves];
    private int _tree;

    /// <summary>A use of the trees of <paramref name="tables"/>.</summary>
    public BinkTree(BinkTables tables) => _tables = tables;

    /// <summary>Reads the tree's number and its symbol order from a plane's head.</summary>
    public void Read(ref BinkBits bits)
    {
        _tree = (int)bits.Read(4);
        for (var i = 0; i < Leaves; i++)
        {
            _symbols[i] = (byte)i;
        }
        if (_tree == 0)
        {
            return;
        }
        if (bits.ReadBit())
        {
            ReadSelection(ref bits);
        }
        else
        {
            ReadShuffle(ref bits);
        }
    }

    /// <summary>The next value: a code of this tree from the bits, as its symbol.</summary>
    public int Next(ref BinkBits bits)
    {
        var entry = _tables.LeafByBits[(_tree << BinkTables.LongestCode) | (int)bits.Peek(BinkTables.LongestCode)];
        bits.Skip(entry >> 4);
        return _symbols[entry & 15];
    }

    // by selection: the first symbols are listed, the others follow in rising order
    private void ReadSelection(ref BinkBits bits)
    {
        var listed = (int)bits.Read(3) + 1;
        Span<bool> taken = stackalloc bool[Leaves];
        for (var i = 0; i < listed; i++)
        {
            _symbols[i] = (byte)bits.Read(4);
            taken[_symbols[i]] = true;
        }
        var at = listed;
        for (var symbol = 0; symbol < Leaves && at < Leaves; symbol++)
        {
            if (!taken[symbol])
            {
                _symbols[at++] = (byte)symbol;
            }
        }
    }

    // by shuffling: runs of 1, 2, 4 and 8 symbols are merged in pairs, a bit choosing each time whose next symbol goes out
    private void ReadShuffle(ref BinkBits bits)
    {
        var depth = (int)bits.Read(2);
        Span<byte> merged = stackalloc byte[Leaves];
        for (var run = 1; run <= 1 << depth; run *= 2)
        {
            for (var start = 0; start < Leaves; start += run * 2)
            {
                var (left, right, leftEnd, rightEnd) = (start, start + run, start + run, start + (run * 2));
                for (var at = start; at < rightEnd; at++)
                {
                    var fromRight = left == leftEnd || (right != rightEnd && bits.ReadBit());
                    merged[at] = fromRight ? _symbols[right++] : _symbols[left++];
                }
            }
            merged.CopyTo(_symbols);
        }
    }
}
