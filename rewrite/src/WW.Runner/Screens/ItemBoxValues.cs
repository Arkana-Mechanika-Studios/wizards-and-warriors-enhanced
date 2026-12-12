using System.Globalization;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Core.Text;

namespace WW.Runner.Screens;

/// <summary>
/// The item boxes. A shop's list shows its box over the view while the pointer rests on an entry; the sheet shows its box over the page while it is open
/// (a right click on an item). Each box has the item's name, its icon, its cursed or restricted line, its lines (<see cref="ItemBoxLines"/>) and a shop's
/// price. A shop's box is named by its entry's element ("Item@left,top.box"), the sheet's by <see cref="SheetBox"/>; the values are ".name", ".icon",
/// ".restricted", ".lines" (parted by '~') and ".price". Read only, after the frame.
/// </summary>
// orig: ShopBoxReq_ (pcinvent.c), PCShopBoxDisplay_ (pcinvent.c), ItemBoxReq_ (pcinvent.c)
// the buy list's box reads the stock's kind (ShopBoxText_); the other lists' and the sheet's read the member's own item (ItemBoxText_)
internal static class ItemBoxValues
{
    /// <summary>The name of the sheet's box values.</summary>
    public const string SheetBox = "itembox";

    /// <summary>The suffix of the value that holds the open text page's lines (parted by a newline).</summary>
    public const string PageSuffix = ".page";

    /// <summary>The suffix of the value that holds the box's notice.</summary>
    public const string NoticeSuffix = ".notice";

    private const string SheetWeight = "sheet.weight", InfoBar = "infobar";

    // D6STRING: pccrstr 2700 + n
    private const int Restricted = 2700, Price = 2809, Offer = 2810, IdentifyCost = 2814, RepairCost = 2815, PlainNotice = 89, FailedNotice = 90;

    /// <summary>Adds the box of each entry of <paramref name="list"/>'s shown page, in <paramref name="mode"/>.</summary>
    public static void Add(TownBuilding b, IItemScreen list, ShopMode mode, ShopTrade trade, int[] slots, StringTable s, IReadOnlyList<SpellFacts> spells,
        Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<Walk.PanelPicture>> pictures)
    {
        var m = b.Steered;
        var lines = new ItemBoxLines(s, spells);
        foreach (var e in b.Layout.Elements.Where(e => e.Command == (int)BuildingCommand.Item))
        {
            var kind = list.Items.Ids[e.Argument];
            if (kind <= 0 || kind >= trade.Kinds.Count)
            {
                continue;
            }
            var key = $"{nameof(BuildingCommand.Item)}@{N(e.Area.Left)},{N(e.Area.Top)}.box";
            var usable = trade.Equipment.MayUse(m, kind);
            var slot = mode == ShopMode.Buy ? -1 : slots[e.Argument];
            if (slot < 0)
            {
                var k = trade.Kinds[kind];
                Box(key, k, ItemNames.Text(ShownName.Kind, k, null), usable ? "" : s.Text(Restricted), lines.OfKind(k), texts, pictures);
            }
            else
            {
                Owned(key, m.Items[slot], trade.Kinds, usable, lines, texts, pictures);
            }
            // the price line: the stock's price, or the member's item's offer and costs; the enchanting and blessing lists have none
            var (line, price) = mode switch
            {
                ShopMode.Buy => (Price, trade.Prices.Price(m, kind, slot, PriceFor.Buy)),
                ShopMode.Sell => (Offer, trade.Prices.Price(m, kind, slot, PriceFor.Sale)),
                ShopMode.Repair => (RepairCost, trade.Prices.Price(m, kind, slot, PriceFor.Repair)),
                ShopMode.Identify => (IdentifyCost, trade.Prices.Price(m, kind, slot, PriceFor.Identify)),
                _ => (0, 0),
            };
            texts[key + ".price"] = line != 0 ? CFormat.Sprintf(s.Text(line), price) : "";
        }
    }

    /// <summary>Adds the inventory's info bar lines and the sheet's box of the member's item, when the book's box is open (no price).</summary>
    // orig: ItemBoxReq_ (pcinvent.c); the box at (205, 160) over the page, the lines of ItemBoxText_.
    public static void AddSheet(PartyMember m, InventoryBook book, IReadOnlyList<ItemKind> kinds, StringTable s, IReadOnlyList<SpellFacts> spells,
        Dictionary<string, string> texts, Dictionary<string, IReadOnlyList<Walk.PanelPicture>> pictures)
    {
        InventoryLines(kinds, m, book, s, texts);
        foreach (var p in book.PouchItems.Where(p => p.Item.Id > 0 && p.Item.Id < kinds.Count))
        {
            pictures[$"PouchCell:{N(p.Cell)}"] = [new("item", kinds[p.Item.Id].Icon)];          // an open pouch's items at their cells (switch 2.2.4)
        }
        var box = book.Box;
        if (box is { Page: { Queued: true, Active: true } page })
        {
            // orig: PCItemBox_ (pcinvent.c); the item's text covers the page and the box; blank rows are kept (the closing newline keeps the value non-empty)
            texts[SheetBox + PageSuffix] = string.Join('\n', page.Lines) + "\n";
            texts[SheetWeight] = "";                    // the pack's load line is not drawn while the text page covers the pack
            if (box.Item is { Id: > 0 } open && open.Id < kinds.Count)
            {
                texts[InfoBar] = ItemLine(open, kinds[open.Id], box.Usable, s);      // the line the pack's hover left on the bar stays
            }
            return;
        }
        if (box?.Item is { Id: > 0 } shown && shown.Id < kinds.Count)
        {
            Owned(SheetBox, shown, kinds, box.Usable, new ItemBoxLines(s, spells), texts, pictures);
            if (box.Notice is { } notice)
            {
                // orig: ItemBoxReq_ (pcinvent.c); while the notice shows, it takes the place of the item's lines
                texts[SheetBox + ".restricted"] = "";
                texts[SheetBox + ".lines"] = "";
                texts[SheetBox + NoticeSuffix] = s.Text(Restricted + (notice == ItemNotice.Plain ? PlainNotice : FailedNotice));
            }
            if (box.Taught is var (first, second))
            {
                // orig: ItemBoxReq_ (pcinvent.c); the message's two lines take the place of the item's lines as a notice does
                texts[SheetBox + ".restricted"] = "";
                texts[SheetBox + ".lines"] = "";
                texts[SheetBox + NoticeSuffix] = first + "\n" + second;
            }
            if (box.Division is { } division)
            {
                texts["division.title"] = s.Text(2811);
                texts["division.left"] = N(division.Left);
                texts["division.right"] = N(division.Right);
                texts["infobar"] = CFormat.Sprintf(s.Text(5063), texts[SheetBox + ".name"]);
            }
        }
    }

    /// <summary>The info bar's line of a member's item (in a slot or held): its name, " cursed" and "unusable" tags and a stack's count.</summary>
    // orig: InvItemText_ (pcinvent.c)
    // C: InvName_'s name, pccrstr 1 for a cursed slot, pccrstr 0 for an item not usable, and for a stack " - " and pccrstr 5 with the count
    public static string ItemLine(InventoryItem item, ItemKind k, bool usable, StringTable s)
    {
        var line = System.Text.Encoding.Latin1.GetString(ItemNames.Text(ItemNames.OfInstance(item, uniqueKnown: true), k, item));
        line += (item.Flags & InventoryItem.CursedWorn) != 0 ? " " + s.Text(Restricted + 1) : "";
        line += usable ? "" : " " + s.Text(Restricted);
        return (k.Flags & ItemKind.Stacks) != 0 ? line + " - " + CFormat.Sprintf(s.Text(Restricted + 5), item.Charges) : line;
    }

    /// <summary>The inventory's info bar lines: an item held, its line; else the line of the item under the pointer (each pack cell it covers, its worn slot).</summary>
    // orig: PCInventory_ (pcinvent.c); InvItemText_ of selectInvItem while selectInvSlot is set, else of the hovered cell's or slot's item
    // C: the original writes a line when its kind or slot changes and keeps it (ClearInfoBarLine_ off an item); here each frame's line is the one that rule
    // leaves (a portrait's line wins)
    public static void InventoryLines(IReadOnlyList<ItemKind> kinds, PartyMember m, InventoryBook book, StringTable s, Dictionary<string, string> texts)
    {
        if (book.HeldSlot >= 0)
        {
            if (book.Held is { Id: > 0 } held && held.Id < kinds.Count)
            {
                texts[CreationHelp.InfoBar] = ItemLine(held, kinds[held.Id], book.MayUse(held.Id), s);
            }
            return;
        }
        foreach (var e in book.Layout.Elements)
        {
            var slot = book.ItemSlot((SheetCommand)e.Command, e.Argument);
            // an open pouch's cell: the item over it (switch 2.2.4, Fixed)
            var item = (SheetCommand)e.Command == SheetCommand.PouchCell ? book.PouchItemAt(e.Argument) : slot >= 0 ? m.Items[slot] : null;
            if (item is { Id: > 0 } && item.Id < kinds.Count)
            {
                var count = slot >= 0 ? book.PouchCount(slot) : 0;
                var line = ItemLine(item, kinds[item.Id], book.MayUse(item.Id), s);
                texts[$"{(SheetCommand)e.Command}@{N(e.Area.Left)},{N(e.Area.Top)}{CreationHelp.Hover}"] = count > 0 ? PouchLines.Say(PouchLines.Holds, line, count) : line;
            }
        }
    }

    // the box of the member's own item: its shown name (identified or not), its lines
    private static void Owned(string key, InventoryItem item, IReadOnlyList<ItemKind> kinds, bool usable, ItemBoxLines lines, Dictionary<string, string> texts,
        Dictionary<string, IReadOnlyList<Walk.PanelPicture>> pictures)
    {
        var k = kinds[item.Id];
        var (warning, shown) = lines.OfOwned(item, k, usable);
        Box(key, k, ItemNames.Text(ItemNames.OfInstance(item, uniqueKnown: true), k, item), warning, shown, texts, pictures);
    }

    // a box's values
    private static void Box(string key, ItemKind k, ReadOnlySpan<byte> name, string warning, IReadOnlyList<string> lines, Dictionary<string, string> texts,
        Dictionary<string, IReadOnlyList<Walk.PanelPicture>> pictures)
    {
        texts[key + ".name"] = System.Text.Encoding.Latin1.GetString(name);
        pictures[key + ".icon"] = [new("item", k.Icon)];
        texts[key + ".restricted"] = warning;
        texts[key + ".lines"] = string.Join('~', lines.Where(l => l.Length > 0));
    }

    private static string N(int n) => n.ToString(CultureInfo.InvariantCulture);
}
