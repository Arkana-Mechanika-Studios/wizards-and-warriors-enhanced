namespace WW.Content.Movies;

/// <summary>
/// The work list a Bink block's coefficients are read with: entries of a first coefficient and a mode, walked once per bit plane; an entry can be put
/// before the list's start (met from the next pass on) or after its end (met in the same pass).
/// </summary>
// new: the format's coefficient list (Kostya Shishkov's public notes on Bink's coefficient reading); the game's player walks it inside ExpandBink
internal ref struct BinkWorkList
{
    /// <summary>Room for the entries: the list starts in the middle and grows both ways.</summary>
    public const int Room = 128;

    /// <summary>A group of four coefficients with twelve more behind it.</summary>
    public const byte GroupWithMore = 0;

    /// <summary>Three more groups of four are behind this one.</summary>
    public const byte GroupsBehind = 1;

    /// <summary>A last group of four coefficients.</summary>
    public const byte LastGroup = 2;

    /// <summary>One coefficient.</summary>
    public const byte Single = 3;

    private readonly Span<byte> _entries;

    /// <summary>An empty list over <paramref name="entries"/> (2 x <see cref="Room"/> bytes).</summary>
    public BinkWorkList(Span<byte> entries)
    {
        _entries = entries;
        Start = End = Room / 2;
    }

    /// <summary>The first entry's index.</summary>
    public int Start { get; private set; }

    /// <summary>One past the last entry's index.</summary>
    public int End { get; private set; }

    /// <summary>The entry's first coefficient.</summary>
    public readonly int First(int at) => _entries[at * 2];

    /// <summary>The entry's mode.</summary>
    public readonly byte Mode(int at) => _entries[(at * 2) + 1];

    /// <summary>True if the entry was handled and emptied.</summary>
    public readonly bool IsEmpty(int at) => (_entries[at * 2] | _entries[(at * 2) + 1]) == 0;

    /// <summary>Replaces the entry.</summary>
    public readonly void Set(int at, int first, byte mode) => (_entries[at * 2], _entries[(at * 2) + 1]) = ((byte)first, mode);

    /// <summary>Empties the entry.</summary>
    public readonly void Empty(int at) => Set(at, 0, GroupWithMore);

    /// <summary>Adds an entry after the end.</summary>
    public void Append(int first, byte mode) => Set(End++, first, mode);

    /// <summary>Adds an entry before the start.</summary>
    public void Prepend(int first, byte mode) => Set(--Start, first, mode);
}

/// <summary>
/// A Bink block's coefficients: the 63 coefficients of a DCT block read in bit planes and scaled by a quantiser, the residue of a moved block built
/// from masks, and the inverse transform in whole numbers. One reader serves a decoder's blocks in turn.
/// </summary>
// new: the format's block coding (Kostya Shishkov's public notes: the list's four modes, the residue's masks, the pair scan); the starting lists and the
// transform's whole-number steps are as the game's player (RAD's binkw32.dll) decodes, checked frame by frame against it
internal sealed class BinkCoefficients
{
    private const int Count = 64;
    private readonly int[] _values = new int[Count];                    // by coefficient number, as read
    private readonly byte[] _read = new byte[Count];                    // the coefficients read, in the order they were
    private readonly byte[] _entries = new byte[BinkWorkList.Room * 2];
    private readonly BinkTables _tables;
    private int _readCount;

    /// <summary>A reader whose quantisers and scan order are those of <paramref name="tables"/>.</summary>
    public BinkCoefficients(BinkTables tables) => _tables = tables;

    /// <summary>The block last read, by place (row * 8 + column).</summary>
    public int[] Block { get; } = new int[Count];

    /// <summary>
    /// Reads a DCT block's coefficients after its DC and its quantiser, and leaves in <see cref="Block"/> the scaled values ready for
    /// <see cref="Inverse"/>. The quantiser comes from the <paramref name="intra"/> table (a block drawn new) or the inter table (a block added to).
    /// </summary>
    public void ReadDct(ref BinkBits bits, int dc, bool intra)
    {
        var list = new BinkWorkList(_entries);
        list.Append(4, BinkWorkList.GroupWithMore);
        list.Append(24, BinkWorkList.GroupWithMore);
        list.Append(44, BinkWorkList.GroupWithMore);
        list.Append(1, BinkWorkList.Single);
        list.Append(2, BinkWorkList.Single);
        list.Append(3, BinkWorkList.Single);
        (_readCount, var budget) = (0, int.MaxValue);
        for (var plane = (int)bits.Read(4) - 1; plane >= 0; plane--)
        {
            Pass(ref bits, ref list, plane, 1 << plane, ref budget);
        }
        var quantiser = (intra ? _tables.Intra : _tables.Inter).AsSpan((int)bits.Read(4) * Count, Count);
        Array.Clear(Block);
        Block[0] = unchecked(dc * quantiser[0]) >> 11;
        for (var i = 0; i < _readCount; i++)
        {
            var place = _tables.Scan[_read[i]];
            Block[place] = unchecked(_values[_read[i]] * quantiser[place]) >> 11;
        }
    }

    /// <summary>
    /// Reads a moved block's residue, at most <paramref name="masks"/> masks of it, and leaves the pixel differences in <see cref="Block"/>.
    /// </summary>
    public void ReadResidue(ref BinkBits bits, int masks)
    {
        var list = new BinkWorkList(_entries);
        list.Append(4, BinkWorkList.GroupWithMore);
        list.Append(24, BinkWorkList.GroupWithMore);
        list.Append(44, BinkWorkList.GroupWithMore);
        list.Append(0, BinkWorkList.LastGroup);
        _readCount = 0;
        for (var mask = 1 << (int)bits.Read(3); mask != 0 && Grow(ref bits, mask, ref masks) && Pass(ref bits, ref list, 0, mask, ref masks); mask >>= 1)
        {
        }
        Array.Clear(Block);
        for (var i = 0; i < _readCount; i++)
        {
            Block[_tables.Scan[_read[i]]] = _values[_read[i]];
        }
    }

    /// <summary>
    /// The inverse transform of the scaled coefficients in <see cref="Block"/>, in place: the eight columns, then the eight rows rounded down from
    /// 8 fraction bits.
    /// </summary>
    public void Inverse()
    {
        for (var column = 0; column < 8; column++)
        {
            InverseLine(Block, column, 8, 0, 0);
        }
        for (var row = 0; row < 8; row++)
        {
            InverseLine(Block, row * 8, 1, 127, 8);
        }
    }

    // the residue's first step for a mask: each coefficient already not zero may grow by the mask, away from zero; false when the masks ran out
    private bool Grow(ref BinkBits bits, int mask, ref int budget)
    {
        for (var i = 0; i < _readCount; i++)
        {
            if (!bits.ReadBit())
            {
                continue;
            }
            _values[_read[i]] += _values[_read[i]] < 0 ? -mask : mask;
            if (--budget < 0)
            {
                return false;
            }
        }
        return true;
    }

    // one pass over the list: a bit asks each entry whether it is handled now. A value read is extraBits bits over top, then its sign; its coefficient
    // joins the read ones, and budget counts the values down: false when it ran out
    private bool Pass(ref BinkBits bits, ref BinkWorkList list, int extraBits, int top, ref int budget)
    {
        for (var at = list.Start; at < list.End;)
        {
            if (list.IsEmpty(at) || !bits.ReadBit())
            {
                at++;
                continue;
            }
            var (first, mode) = (list.First(at), list.Mode(at));
            if (mode == BinkWorkList.GroupsBehind)
            {
                list.Set(at, first, BinkWorkList.LastGroup);
                list.Append(first + 4, BinkWorkList.LastGroup);
                list.Append(first + 8, BinkWorkList.LastGroup);
                list.Append(first + 12, BinkWorkList.LastGroup);
                continue;
            }
            if (mode == BinkWorkList.GroupWithMore)
            {
                list.Set(at, first + 4, BinkWorkList.GroupsBehind);
            }
            else
            {
                list.Empty(at++);
            }
            for (var coefficient = first; coefficient < first + (mode == BinkWorkList.Single ? 1 : 4); coefficient++)
            {
                if (mode != BinkWorkList.Single && bits.ReadBit())
                {
                    list.Prepend(coefficient, BinkWorkList.Single);
                    continue;
                }
                var value = (int)bits.Read(extraBits) | top;
                _values[coefficient] = bits.ReadBit() ? -value : value;
                _read[_readCount++] = (byte)coefficient;
                if (--budget < 0)
                {
                    return false;
                }
            }
        }
        return true;
    }

    // eight values of the block from start, step apart, through the 8-point inverse transform; each result has rounding added and is shifted right
    private static void InverseLine(int[] block, int start, int step, int rounding, int shift)
    {
        const int Half = 2896, Quarter = 3784, Low = 2217, High = -5352;
        int i0 = block[start], i1 = block[start + step], i2 = block[start + (2 * step)], i3 = block[start + (3 * step)];
        int i4 = block[start + (4 * step)], i5 = block[start + (5 * step)], i6 = block[start + (6 * step)], i7 = block[start + (7 * step)];
        int evenSum = i0 + i4, evenDifference = i0 - i4, pairSum = i2 + i6, pairTurn = Scale(Half, i2 - i6);
        int innerSum = i5 + i3, innerDifference = i5 - i3, outerSum = i1 + i7, outerDifference = i1 - i7;
        var odd0 = innerSum + outerSum;
        var turn = Scale(Quarter, innerDifference + outerDifference);
        var odd1 = Scale(High, innerDifference) - odd0 + turn;
        var odd2 = Scale(Half, outerSum - innerSum) - odd1;
        var odd3 = Scale(Low, outerDifference) + odd2 - turn;
        int even0 = evenSum + pairSum, even1 = evenDifference + pairTurn - pairSum, even2 = evenDifference - pairTurn + pairSum, even3 = evenSum - pairSum;
        block[start] = (even0 + odd0 + rounding) >> shift;
        block[start + step] = (even1 + odd1 + rounding) >> shift;
        block[start + (2 * step)] = (even2 + odd2 + rounding) >> shift;
        block[start + (3 * step)] = (even3 - odd3 + rounding) >> shift;
        block[start + (4 * step)] = (even3 + odd3 + rounding) >> shift;
        block[start + (5 * step)] = (even2 - odd2 + rounding) >> shift;
        block[start + (6 * step)] = (even1 - odd1 + rounding) >> shift;
        block[start + (7 * step)] = (even0 - odd0 + rounding) >> shift;
    }

    private static int Scale(int factor, int value) => unchecked(factor * value) >> 11;
}
