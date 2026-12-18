using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>
/// The trade's list while a member is in the shop mode (ready mode 0x23): the NPC's stock (list 0, to buy) or the member's pack (list 1, to sell), one entry shown at a
/// time on the parchment and stepped through with the scroll buttons; a click on the NPC then trades the entry shown.
/// </summary>
// orig: InitShopOption_, ScrollShopOption_, MakeShopItemList_ (d6spoke.c), ProcMsgNPCTRADE_ (network.c)
// orig: _gShopItemList, _gShopItemIDX, _gShopItemCount; the list's byte is the member's record +0x2761
// as the original behaves; tests: WalkTradeListTests
public sealed class WalkTradeList(CreatureTable table, NpcTalk npc, IReadOnlyList<ItemKind> kinds)
{
    private readonly List<int> _items = [];
    private readonly int[] _listKinds = new int[Party.Size];
    private (int Kind, int Price) _shown;

    /// <summary>The NPC the shop mode trades with (the steered member's ready data).</summary>
    public int Npc { get; private set; } = -1;

    /// <summary>The entry shown (<c>gShopItemIDX</c>).</summary>
    public int Index { get; private set; }

    /// <summary>How many entries the list has (<c>gShopItemCount</c>).</summary>
    public int Count => _items.Count;

    /// <summary>Which list a member is in: 0 the NPC's stock to buy, 1 its own pack to sell (the record's +0x2761).</summary>
    public int ListKind(int member) => _listKinds[member];

    /// <summary>The entry shown, a stock entry or a pack slot by the list, or -1 when the list is empty.</summary>
    // orig: gShopItemList[gShopItemIDX]
    public int Picked => Index >= 0 && Index < _items.Count ? _items[Index] : -1;

    /// <summary>A trade opens: the member's ready mode is the shop mode with the NPC as its data, and the list is made from its first entry.</summary>
    // orig: InitShopOption_ (d6spoke.c): gShopItemIDX 0, MakeShopItemList_
    public void Open(int member, int npcSlot)
    {
        Npc = npcSlot;
        Index = 0;
        Scroll(member, 0);
    }

    /// <summary>The Buy (0) or Sell (1) button: the list changes and starts from its first entry.</summary>
    // orig: MovementLoop_ (d6spoke.c): the list byte set, gShopItemIDX 0, ScrollShopOption_ with 0
    public void Choose(int member, int list)
    {
        _listKinds[member] = list;
        Index = 0;
        Scroll(member, 0);
    }

    /// <summary>The scroll buttons: the list is made again (what the member holds changes), keeps the entry shown where it still is, and steps round.</summary>
    // orig: ScrollShopOption_ (d6spoke.c); as the original behaves: the entry shown is remembered only when the index is above 0; not found, the index is 0
    public void Scroll(int member, int step)
    {
        var shown = Index > 0 && Index < _items.Count ? _items[Index] : -1;
        Rebuild(member);
        if (shown != -1)
        {
            var at = _items.IndexOf(shown);
            Index = at < 0 || at >= _items.Count ? 0 : at;
        }
        Index = _items.Count > 0 ? (Index + step + _items.Count) % _items.Count : 0;
        _shown = Offer(member);
    }

    // Another player may have bought the entry and sold something else into the same slot.
    internal bool StillShown(int member, int trader, int list, int item) =>
        trader == Npc && list == ListKind(member) && item == Picked && _shown == Offer(member);

    private (int Kind, int Price) Offer(int member)
    {
        if (Picked < 0)
        {
            return default;
        }
        return ListKind(member) == 0
            ? (table[Npc].NpcStock[Picked], table[Npc].NpcPrices[Picked])
            : (npc.Record(member).Items[Picked].Id, 0);
    }

    // MakeShopItemList_: the stock's entries the member may buy, or the pack's slots it may sell
    private void Rebuild(int member)
    {
        _items.Clear();
        if (Npc >= 0)
        {
            _items.AddRange(NpcTrade.ShopSlots(table[Npc], npc.Record(member), kinds, _listKinds[member]));
        }
    }
}
