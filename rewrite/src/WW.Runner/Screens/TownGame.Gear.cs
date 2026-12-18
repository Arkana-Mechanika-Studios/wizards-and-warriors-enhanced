using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;

namespace WW.Runner.Screens;

// The town's rules over the members' gear outside the shops' lists: the armory's stock file, read by the armory and by a drop from a member's sheet in
// the town; a new role's forbidden gear taken off.
// orig: MakeSmitInventoryFileName_ (townsmit.c): "D6SMIT%02d.DAT"
public sealed partial class TownGame
{
    // the armory's stock file's prefix (D6SMITnn.DAT)
    private const string ArmoryFile = "D6SMIT";

    /// <inheritdoc/>
    // orig: PutItemInSmitInventory_ (townsmit.c); C# TownStockFile.Dropped, over the town's armory's stock file
    // BUG: with switch G26a on (Fixed) the open building's list stays as it is: the drop reads the armory's file into the town's one shop list (the original's
    // one gSmitInfo), which the open shop shows, so what was bought in this visit came back to the list and could be bought again. An open shop's list is
    // written first (its own Close); after the drop the open armory reads its file again (the drop is in it), any other building gets its list back
    public void Dropped(InventoryItem item)
    {
        var open = Rules().IsOn(Core.RuleSets.RuleSwitches.DropKeepsTheShopList) ? _building?.Rules : null;
        var list = Stock.List[Town];
        (short[] Ids, short[] Pads, int[] Counts, short[] Identified)? kept = open is null ? null : ([.. list.Ids], [.. list.Pads], [.. list.Counts], [.. list.Identified]);
        (open as GuildShop)?.Close();
        (open as ModeShop)?.Close();
        var armoryName = TownStockFile.Name(ArmoryFile, Town);
        TownStockFile.Dropped(item, _content.ItemKinds, list, Buildings.SmitStock, ShopFiles, armoryName, Rules());
        if (open is ModeShop armory && armory.FileName == armoryName)
        {
            armory.Open();
        }
        else if (kept is { } k)
        {
            k.Ids.CopyTo(list.Ids, 0);
            k.Pads.CopyTo(list.Pads, 0);
            k.Counts.CopyTo(list.Counts, 0);
            k.Identified.CopyTo(list.Identified, 0);
        }
    }

    // the item rules of the town's members, with the game's rules and what its pouches hold (switch 2.2.4: a pouch's contents weigh and go with it)
    private (Equipment Equipment, Inventory Inventory) GameItems()
    {
        var (equipment, inventory) = _content.Items(Random);
        inventory.GameRules = Rules();
        inventory.Pouches = _sessionPouches ?? Folder.Extras.Pouches;
        inventory.LimitManualStacks = MultiPlayer && !LegacySessionRules;
        return (equipment, inventory);
    }

    // the rules that take off a new role's forbidden gear, their lines D6STRING 7004 and 7005
    private RestrictedItems Restricted(Inventory inventory, Equipment equipment, BuildingContent content) =>
        new(inventory, equipment, content.ArmourShares, (Strings.Text(RestrictedItems.SoldLine), Strings.Text(RestrictedItems.PackedLine))) { GameRules = Rules() };

    // the town's sheet shows an item's notices in its item box (ItemNoticeBoard); the seam has nothing more to do
    // new: the notices' seam of the town's sheet
    private sealed class NoNotices : IItemNoticeSeams
    {
        public void Notice(ItemNotice notice)
        {
        }
    }

    // the use of an item from the town's sheet over the town's party: the spell rows of the town's table, no creature in play
    // orig: InvokeTheItem_ (pcinvent.c) from PCItemBox_'s use ball; ItemSpell_ (combat.c)'s search (C# SpellRules.ItemSpellRow)
    private const int SpellNameBase = 9000;     // LoadStrings_: string 9000 + id - 1 names a spell

    private ItemUse ItemUse(Equipment equipment, ItemNoticeBoard board)
    {
        var rows = _content.SpellRows;
        var seams = new TownItemUse(board, new Core.Text.TaughtLines(Strings, row => Strings.Text(SpellNameBase + rows[row].Id - 1)));
        return new ItemUse(_content.ItemKinds, _content.Spells, id => SpellRules.ItemSpellRow(rows, id), equipment, new Core.Creatures.CreatureTable(), Party.Records,
            Random, seams, seams);
    }

    // the town's answers to the item use: a failed use's notice in the item box; what was taught goes to the item box; no curse
    // is worn out in the town (CheckPCItemCurses_ runs in the world)
    // new: the town's answers to IItemUseSeams and IItemNoticeSeams
    private sealed class TownItemUse(ItemNoticeBoard board, Core.Text.TaughtLines words) : IItemUseSeams, IItemNoticeSeams
    {
        public List<string> Lines { get; } = [];

        // orig: InvokeTheItem_ (pcinvent.c); the box's two lines of what was taught, four seconds
        public void Taught(int kind, Teaching how)
        {
            Lines.Add($"taught {kind}");
            var (first, second) = words.Of(how);
            board.Teach(first, second);
        }

        public void RedrawWornSlot(Core.Characters.PartyMember member, int slot)
        {
        }

        public void CurseLine(int member, CurseLine line, int value) => Lines.Add($"curse {member} {line}");

        public void CurseKills(int member) => Lines.Add($"curse kills {member}");

        public void TellSheet(int member)
        {
        }

        public void CopyAbilityToCreature(int member, int ability, short score)
        {
        }

        public Core.Characters.ITraitQueries Traits => Core.Composition.NoTraits.Instance;

        public void Notice(ItemNotice notice) => board.Post(notice);
    }

    // the layout of the creation step open
    // new: the host draws the layout of whichever request creation has open
    private static ScreenLayout CreationLayout(PartyCreation creation) => creation.Request switch
    {
        PictureChoice r => r.Layout,
        AbilityPoints r => r.Layout,
        SkillChoice r => r.Layout,
        SpellChoice r => r.Layout,
        _ => ScreenLayout.Empty,
    };
}
