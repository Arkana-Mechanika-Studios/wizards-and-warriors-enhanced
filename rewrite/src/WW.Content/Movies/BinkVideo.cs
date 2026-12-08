namespace WW.Content.Movies;

/// <summary>One plane of a Bink picture: 8-bit samples in rows of <see cref="Stride"/>, with room beyond the picture for whole 16 x 16 blocks.</summary>
// new: the decoder's own picture store; the game's player keeps its planes inside the BINK handle
public sealed class BinkPlane
{
    internal BinkPlane(int width, int height)
    {
        (Width, Height) = (width, height);
        Stride = (width + 15) & ~15;
        Samples = new byte[Stride * ((height + 15) & ~15)];
    }

    /// <summary>The plane's width in samples.</summary>
    public int Width { get; }

    /// <summary>The plane's height in samples.</summary>
    public int Height { get; }

    /// <summary>From one row's start to the next.</summary>
    public int Stride { get; }

    /// <summary>The samples, rows top down.</summary>
    public byte[] Samples { get; private set; }

    internal int BlocksWide => (Width + 7) / 8;

    internal int BlocksHigh => (Height + 7) / 8;

    internal void SwapWith(BinkPlane other) => (Samples, other.Samples) = (other.Samples, Samples);
}

/// <summary>
/// The Bink 1 video decoder (revision i): each frame's packet is decoded over the last picture into three planes, the brightness at the picture's size
/// and two colour planes at half of it each way. Frames must be decoded in order from a key frame.
/// </summary>
// orig: NextBinkFrame_ (BinkVid.c); the C: calls RAD's player (BinkDoFrame), whose decoding this replaces: the planes, bundles and ten block
// C: types of the public Bink video description, the tables and whole-number steps as the player's, compared frame by frame with its pictures
public sealed class BinkVideo
{
    private const int Skip = 0, Big = 1, Moved = 2, RunFill = 3, MovedResidue = 4, IntraDct = 5, Fill = 6, InterDct = 7, TwoColours = 8, Raw = 9;
    private const int HighTrees = 16;
    private readonly string _what;
    private readonly BinkPlane[] _last;
    private readonly BinkBundle _types, _bigTypes, _colours, _patterns, _moveX, _moveY, _intraDc, _interDc, _runs;
    private readonly BinkTree[] _colourHighTrees = new BinkTree[HighTrees];
    private readonly BinkTables _tables;
    private readonly BinkCoefficients _coefficients;
    private readonly byte[] _block = new byte[64];
    private int _lastColourHigh;

    /// <summary>
    /// A decoder for pictures of <paramref name="width"/> x <paramref name="height"/> with the format's <paramref name="tables"/>; the first picture is
    /// drawn over black.
    /// </summary>
    public BinkVideo(int width, int height, BinkTables tables, string what)
    {
        (_what, _tables, _coefficients) = (what, tables, new BinkCoefficients(tables));
        Planes = [new BinkPlane(width, height), new BinkPlane((width + 1) / 2, (height + 1) / 2), new BinkPlane((width + 1) / 2, (height + 1) / 2)];
        _last = [.. Planes.Select(p => new BinkPlane(p.Width, p.Height))];
        BinkBundle Bundle(string name) => new($"{what}: {name}", tables);
        (_types, _bigTypes, _colours, _patterns) = (Bundle("block types"), Bundle("sub-block types"), Bundle("colours"), Bundle("patterns"));
        (_moveX, _moveY, _intraDc, _interDc, _runs) = (Bundle("x motion"), Bundle("y motion"), Bundle("intra DC"), Bundle("inter DC"), Bundle("run lengths"));
        for (var i = 0; i < HighTrees; i++)
        {
            _colourHighTrees[i] = new BinkTree(tables);
        }
    }

    /// <summary>The picture's planes after <see cref="Decode"/>: brightness (Y), then the blue (U) and the red (V) colour difference.</summary>
    public IReadOnlyList<BinkPlane> Planes { get; }

    /// <summary>Decodes the next frame's picture packet over the last picture.</summary>
    /// <exception cref="ContentFormatException">The packet is damaged or cut short.</exception>
    public void Decode(ReadOnlySpan<byte> packet)
    {
        for (var i = 0; i < Planes.Count; i++)
        {
            Planes[i].SwapWith(_last[i]);
        }
        var bits = new BinkBits(packet, _what);
        bits.Skip(32);      // the planes' size, for a player that skips them
        foreach (var plane in CodedOrder)
        {
            DecodePlane(ref bits, Planes[plane], _last[plane]);
            bits.AlignToWord();
        }
    }

    // the packet holds the brightness, then the red difference, then the blue
    private static ReadOnlySpan<int> CodedOrder => [0, 2, 1];

    private void DecodePlane(ref BinkBits bits, BinkPlane now, BinkPlane last)
    {
        ReadPlaneHead(ref bits, now);
        var block = _block.AsSpan();
        for (var row = 0; row < now.BlocksHigh; row++)
        {
            FillBundles(ref bits);
            for (var column = 0; column < now.BlocksWide; column++)
            {
                var type = _types.Next();
                var at = (row * 8 * now.Stride) + (column * 8);
                if (type == Big)
                {
                    // a 16 x 16 block takes two blocks of this row and of the next, where its type stands once more for both
                    if ((row & 1) == 0)
                    {
                        DrawNew(ref bits, _bigTypes.Next(), block);
                        PutDoubled(block, now, at);
                    }
                    column++;
                }
                else if (type is Skip or Moved or MovedResidue or InterDct)
                {
                    DrawFromLast(ref bits, type, now, last, column * 8, row * 8);
                }
                else
                {
                    DrawNew(ref bits, type, block);
                    for (var y = 0; y < 8; y++)
                    {
                        block.Slice(y * 8, 8).CopyTo(now.Samples.AsSpan(at + (y * now.Stride)));
                    }
                }
            }
        }
    }

    // the plane's head: the streams emptied and sized by the plane's width, and their trees in order (sixteen for the colours' high halves; none for DC)
    private void ReadPlaneHead(ref BinkBits bits, BinkPlane plane)
    {
        var (wide, blocks) = (plane.BlocksWide * 8, plane.BlocksWide);
        _types.Start(wide / 8);
        _bigTypes.Start(wide / 16);
        _colours.Start(blocks * 64);
        _patterns.Start(blocks * 8);
        _moveX.Start(wide / 8);
        _moveY.Start(wide / 8);
        _intraDc.Start(wide / 8);
        _interDc.Start(wide / 8);
        _runs.Start(blocks * 48);
        _types.Tree.Read(ref bits);
        _bigTypes.Tree.Read(ref bits);
        foreach (var tree in _colourHighTrees)
        {
            tree.Read(ref bits);
        }
        _lastColourHigh = 0;
        _colours.Tree.Read(ref bits);
        _patterns.Tree.Read(ref bits);
        _moveX.Tree.Read(ref bits);
        _moveY.Tree.Read(ref bits);
        _runs.Tree.Read(ref bits);
    }

    // before a row of blocks each stream that holds no values reads its next burst
    private void FillBundles(ref BinkBits bits)
    {
        _types.FillTypes(ref bits);
        _bigTypes.FillTypes(ref bits);
        _colours.FillColours(ref bits, _colourHighTrees, ref _lastColourHigh);
        _patterns.FillPatterns(ref bits);
        _moveX.FillMotion(ref bits);
        _moveY.FillMotion(ref bits);
        _intraDc.FillDc(ref bits, signed: false);
        _interDc.FillDc(ref bits, signed: true);
        _runs.FillRuns(ref bits);
    }

    // a block drawn without the last picture, into block (rows top down): a run fill, an intra DCT block, one colour, two colours or 64 colours
    private void DrawNew(ref BinkBits bits, int type, Span<byte> block)
    {
        switch (type)
        {
            case RunFill:
                DrawRunFill(ref bits, block);
                break;
            case IntraDct:
                _coefficients.ReadDct(ref bits, _intraDc.Next(), intra: true);
                _coefficients.Inverse();
                for (var i = 0; i < 64; i++)
                {
                    block[i] = unchecked((byte)_coefficients.Block[i]);
                }
                break;
            case Fill:
                block.Fill((byte)_colours.Next());
                break;
            case TwoColours:
                var (clear, set) = ((byte)_colours.Next(), (byte)_colours.Next());
                for (var y = 0; y < 8; y++)
                {
                    var pattern = _patterns.Next();
                    for (var x = 0; x < 8; x++)
                    {
                        block[(y * 8) + x] = ((pattern >> x) & 1) != 0 ? set : clear;
                    }
                }
                break;
            case Raw:
                for (var i = 0; i < 64; i++)
                {
                    block[i] = (byte)_colours.Next();
                }
                break;
            default:
                throw new ContentFormatException($"{_what}: block type {type} where a block drawn new is expected");
        }
    }

    // runs of pixels along one of sixteen orders over the block: a run takes one colour or a colour per pixel; a 64th pixel left over takes one more
    private void DrawRunFill(ref BinkBits bits, Span<byte> block)
    {
        var order = _tables.FillOrders.AsSpan((int)bits.Read(4) * 64, 64);
        var placed = 0;
        while (placed < 63)
        {
            var run = _runs.Next() + 1;
            if (placed + run > 64)
            {
                throw new ContentFormatException($"{_what}: a run fill block's runs pass 64 pixels");
            }
            var single = bits.ReadBit();
            var colour = single ? (byte)_colours.Next() : (byte)0;
            for (var i = 0; i < run; i++)
            {
                block[order[placed++]] = single ? colour : (byte)_colours.Next();
            }
        }
        if (placed == 63)
        {
            block[order[placed]] = (byte)_colours.Next();
        }
    }

    // a block from the last picture: as it is, moved, moved with a residue added, or moved with an inverse-transformed difference added
    private void DrawFromLast(ref BinkBits bits, int type, BinkPlane now, BinkPlane last, int x, int y)
    {
        var (fromX, fromY) = type == Skip ? (x, y) : (x + _moveX.Next(), y + _moveY.Next());
        if (fromX < 0 || fromY < 0 || fromX + 8 > last.Stride || (fromY + 8) * last.Stride > last.Samples.Length)
        {
            throw new ContentFormatException($"{_what}: a block moves from ({fromX}, {fromY}), outside the picture");
        }
        var (to, from) = ((y * now.Stride) + x, (fromY * last.Stride) + fromX);
        for (var row = 0; row < 8; row++)
        {
            last.Samples.AsSpan(from + (row * last.Stride), 8).CopyTo(now.Samples.AsSpan(to + (row * now.Stride)));
        }
        if (type is Skip or Moved)
        {
            return;
        }
        if (type == MovedResidue)
        {
            _coefficients.ReadResidue(ref bits, (int)bits.Read(7));
        }
        else
        {
            _coefficients.ReadDct(ref bits, _interDc.Next(), intra: false);
            _coefficients.Inverse();
        }
        for (var i = 0; i < 64; i++)
        {
            ref var sample = ref now.Samples[to + ((i >> 3) * now.Stride) + (i & 7)];
            sample = unchecked((byte)(sample + _coefficients.Block[i]));
        }
    }

    // an 8 x 8 block drawn with every pixel doubled each way
    private static void PutDoubled(ReadOnlySpan<byte> block, BinkPlane plane, int at)
    {
        for (var y = 0; y < 16; y++)
        {
            var row = plane.Samples.AsSpan(at + (y * plane.Stride), 16);
            for (var x = 0; x < 16; x++)
            {
                row[x] = block[((y >> 1) * 8) + (x >> 1)];
            }
        }
    }
}
