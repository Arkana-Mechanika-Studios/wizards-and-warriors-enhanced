using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Security.Cryptography;

namespace WW.Content.Movies;

/// <summary>
/// The Bink 1 video format's constant tables: the sixteen code trees, the run fill block's sixteen pixel orders, the coefficients' scan order and the
/// quantisers' factors. They are the format's own numbers, which the public descriptions name without listing; they are read at run time from the
/// game's player (RAD's <c>binkw32.dll</c> in the player's game folder), as the game's other files are read, so that this program holds none of them.
/// </summary>
// new: the format's constants, read where the game's player (RAD's binkw32.dll, the version the game ships) holds them, checked by a hash of the tables
public sealed class BinkTables
{
    /// <summary>The game's Bink player in the game folder, whose tables the movies are decoded with.</summary>
    public const string PlayerFile = "binkw32.dll";

    /// <summary>How many leaves a tree has, and how many trees there are.</summary>
    public const int Leaves = 16;

    /// <summary>The longest code of any tree, in bits.</summary>
    public const int LongestCode = 7;

    /// <summary>How many coefficients a block has: one quantiser's factors, one pixel order.</summary>
    internal const int BlockPlaces = 64;

    // where the known player holds the tables: addresses with the DLL at its preferred base (the trees: 16 addresses of lookup tables, and how many bits
    // each looks up)
    private const uint TreeTablesAt = 0x10036030, TreeBitsAt = 0x100339D8, FillOrdersAt = 0x100331F8, ScanAt = 0x1003A7DC;
    private const uint IntraAt = 0x1002F1EC, InterAt = 0x100311EC;

    // the SHA-256 of the known player's tables, read in this order: the trees' bits, the sixteen trees, the fill orders, the scan, intra, inter
    private const string KnownTablesHash = "C8E75887069B591C497BDEB30145F740222FFF806998EE6D39E2E50E31C49192";

    private BinkTables(ImmutableArray<byte> leafByBits, ImmutableArray<byte> fillOrders, ImmutableArray<byte> scan, ImmutableArray<int> intra, ImmutableArray<int> inter) =>
        (LeafByBits, FillOrders, Scan, Intra, Inter) = (leafByBits, fillOrders, scan, intra, inter);

    /// <summary>What the block type values 12 to 15 repeat the last type: 4, 8, 12 or 32 times.</summary>
    internal static ReadOnlySpan<byte> TypeRuns => [4, 8, 12, 32];

    /// <summary>Per tree and the next <see cref="LongestCode"/> bits (the first read lowest): the code's leaf in the low four bits, its length above them.</summary>
    internal ImmutableArray<byte> LeafByBits { get; }

    /// <summary>The run fill block's sixteen pixel orders: 16 x 64 places in the block (row * 8 + column).</summary>
    internal ImmutableArray<byte> FillOrders { get; }

    /// <summary>The coefficients' scan order (pairs of columns): coefficient number to its place in the block (row * 8 + column).</summary>
    internal ImmutableArray<byte> Scan { get; }

    /// <summary>
    /// The factors of blocks drawn new: for each of the 16 quantisers the 64 factors by a coefficient's place. A factor holds the quantiser's step (1, 4/3,
    /// 5/3, 2, 8/3, 7/2, 4, 5, 6, 8, 12, 17, 22, 28, 34, 44), the place's weight and the inverse transform's row and column scales, times 65,536.
    /// </summary>
    internal ImmutableArray<int> Intra { get; }

    /// <summary>The factors of blocks added to the last picture, as <see cref="Intra"/>.</summary>
    internal ImmutableArray<int> Inter { get; }

    /// <summary>The tables of the player <paramref name="dll"/>: the bytes of the game folder's <see cref="PlayerFile"/>.</summary>
    /// <exception cref="ContentFormatException">The file is not the version of the player the game ships (its tables are elsewhere or differ).</exception>
    public static BinkTables FromPlayer(byte[] dll)
    {
        var image = new PlayerImage(dll);
        var treeBits = image.Read(TreeBitsAt, Leaves);
        var treeTables = image.Read(TreeTablesAt, Leaves * 4);
        var trees = new byte[Leaves][];
        for (var tree = 0; tree < Leaves; tree++)
        {
            if (treeBits[tree] is 0 or > LongestCode)
            {
                throw image.Unknown($"tree {tree} looks up {treeBits[tree]} bits");
            }
            trees[tree] = image.Read(BinaryPrimitives.ReadUInt32LittleEndian(treeTables.AsSpan(tree * 4)), 1 << treeBits[tree]);
        }
        var (fillOrders, scan) = (image.Read(FillOrdersAt, Leaves * BlockPlaces), image.Read(ScanAt, BlockPlaces));
        var (intra, inter) = (image.Read(IntraAt, Leaves * BlockPlaces * 4), image.Read(InterAt, Leaves * BlockPlaces * 4));
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var part in new[] { treeBits }.Concat(trees).Append(fillOrders).Append(scan).Append(intra).Append(inter))
        {
            hash.AppendData(part);
        }
        if (Convert.ToHexString(hash.GetHashAndReset()) != KnownTablesHash)
        {
            throw image.Unknown("its tables differ");
        }
        // a tree's table looks up its own number of bits: repeated over the longest code's
        var leafByBits = new byte[Leaves << LongestCode];
        for (var tree = 0; tree < Leaves; tree++)
        {
            for (var bits = 0; bits < 1 << LongestCode; bits++)
            {
                leafByBits[(tree << LongestCode) | bits] = trees[tree][bits & ((1 << treeBits[tree]) - 1)];
            }
        }
        return new BinkTables([.. leafByBits], [.. fillOrders], [.. scan], Factors(intra), Factors(inter));
    }

    private static ImmutableArray<int> Factors(byte[] bytes) =>
        [.. Enumerable.Range(0, bytes.Length / 4).Select(i => BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(i * 4)))];

    // the player's file as Windows lays it out (a 32-bit PE image): the bytes at an address with the image at its preferred base
    // new: no original counterpart; Windows loads the player for the original
    private sealed class PlayerImage
    {
        private const int SectionBytes = 40, HeadBytes = 248;
        private readonly byte[] _dll;
        private readonly uint _base;
        private readonly (uint Address, uint Size, uint At)[] _sections;

        public PlayerImage(byte[] dll)
        {
            _dll = dll;
            var pe = dll.Length >= 0x40 ? BinaryPrimitives.ReadInt32LittleEndian(dll.AsSpan(0x3C)) : -1;
            if (pe < 0 || pe > dll.Length - HeadBytes || dll[0] != 'M' || dll[1] != 'Z'
                || BinaryPrimitives.ReadUInt32LittleEndian(dll.AsSpan(pe)) != 0x4550 || BinaryPrimitives.ReadUInt16LittleEndian(dll.AsSpan(pe + 24)) != 0x10B)
            {
                throw Unknown("it is no 32-bit Windows library");
            }
            _base = BinaryPrimitives.ReadUInt32LittleEndian(dll.AsSpan(pe + 24 + 28));
            var count = BinaryPrimitives.ReadUInt16LittleEndian(dll.AsSpan(pe + 6));
            var table = pe + 24 + BinaryPrimitives.ReadUInt16LittleEndian(dll.AsSpan(pe + 20));
            if (table + (count * SectionBytes) > dll.Length)
            {
                throw Unknown("its section table is cut short");
            }
            _sections = [.. Enumerable.Range(0, count).Select(i => Section(dll.AsSpan(table + (i * SectionBytes))))];
        }

        // count bytes at an address of the image, from the section that holds them whole
        public byte[] Read(uint address, int count)
        {
            var offset = (long)address - _base;
            foreach (var (start, size, at) in _sections)
            {
                if (offset >= start && offset + count <= start + size && at + (offset - start) + count <= _dll.Length)
                {
                    return _dll.AsSpan((int)(at + (offset - start)), count).ToArray();
                }
            }
            throw Unknown($"nothing is at 0x{address:X8}");
        }

        public ContentFormatException Unknown(string why) =>
            new($"{PlayerFile} is not the version of RAD's Bink player the game ships ({why}): the movies are decoded with its tables");

        // a section's address in the image, its size in the file and where it starts in the file
        private static (uint Address, uint Size, uint At) Section(ReadOnlySpan<byte> entry) =>
            (BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]), BinaryPrimitives.ReadUInt32LittleEndian(entry[16..]), BinaryPrimitives.ReadUInt32LittleEndian(entry[20..]));
    }
}
