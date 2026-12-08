namespace WW.Core.Items;

/// <summary>
/// One shop's list of items (<c>gSmitInfo[yard]</c>, 256 entries of 8 bytes): each entry an item kind (0 or less: none) and a count, with the pad word the
/// files keep, and whether the entry's item is identified (<c>gSmitIDENTIFY</c>, -1 not). A buy screen and the bank's screens show the present entries five
/// to a page (<c>NewITEMREQ_</c>).
/// </summary>
// orig: _gSmitInfo, _gSmitIDENTIFY (townsmit.c); the entry {i16 id, i16 pad, i32 count}, 2,048 bytes a list
public sealed class ShopList
{
    /// <summary>The entries of a list.</summary>
    public const int Entries = 256;

    /// <summary>The entries a page of the item screen shows.</summary>
    public const int PerPage = 5;

    /// <summary>The item kinds (0 or less: no item).</summary>
    public short[] Ids { get; } = new short[Entries];

    /// <summary>The pad word after each kind (kept as the files have it).</summary>
    public short[] Pads { get; } = new short[Entries];

    /// <summary>The counts (a gold entry's: its gold).</summary>
    public int[] Counts { get; } = new int[Entries];

    /// <summary>Whether each entry's item is identified (-1 not).</summary>
    public short[] Identified { get; } = new short[Entries];

    /// <summary>Every entry cleared.</summary>
    public void Clear()
    {
        Array.Clear(Ids);
        Array.Clear(Pads);
        Array.Clear(Counts);
    }

    /// <summary>The entries with an item, in order.</summary>
    public IEnumerable<int> Present() => Enumerable.Range(0, Entries).Where(e => Ids[e] > 0);

    /// <summary>The last page's number: the present entries less one, by five (0 for an empty list).</summary>
    // orig: SmitNumPages_ (townsmit.c); (count - 1) / 5, C division (so -1 / 5 is 0)
    public int LastPage() => (Present().Count() - 1) / PerPage;

    /// <summary>The entries page <paramref name="page"/> shows: the present ones after <paramref name="page"/> pages of five, five at most.</summary>
    // orig: NewITEMREQ_ (townsmit.c); the present entries skipped by pages of five, then up to five fields
    public IReadOnlyList<int> Shown(int page) => [.. Present().Skip(page * PerPage).Take(PerPage)];
}

/// <summary>
/// The shops' four lists (<c>gSmitInfo</c>): lists 0 to 2 a town's stock, list 3 the scratch list the sell and bank screens fill from a member, with the pack
/// slot each of its entries came from (<c>correspondingPCSlot</c>).
/// </summary>
// orig: _gSmitInfo, _correspondingPCSlot (townsmit.c)
public sealed class ShopStock
{
    /// <summary>The lists: three towns' and the scratch list.</summary>
    public const int Lists = 4, Scratch = 3;

    /// <summary>The lists.</summary>
    public ShopList[] List { get; } = [new(), new(), new(), new()];

    /// <summary>The pack slot of each scratch entry (0 where none).</summary>
    public int[] Slots { get; } = new int[ShopList.Entries];
}
