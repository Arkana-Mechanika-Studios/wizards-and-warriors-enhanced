using System.Runtime.CompilerServices;
using WW.Content.ExeTables;
using WW.Content.Records;
using WW.Core.Fight;
using WW.Core.Items;

namespace WW.Content.Tests.Records;

/// <summary>
/// The item rules' data read from the player's files: the kinds' rule fields agree with the record decoder, every kind's icon
/// fits the pack's grid, the spell places name each spell once, and every treasure entry and list names kinds and lists that exist.
/// Real-file tests report "NOT RUN" without a game.
/// </summary>
// new: replaces nothing in the original; content tests for ItemRulesReader, ItemExeTables and TreasureTables (orig: LoadItems_, LoadTreasureLists_)
public sealed class ItemRulesReaderTests
{
    private static byte[]? File1(string name, [CallerMemberName] string test = "")
    {
        var files = GameFiles.Find(name, test: test);
        return files.Count == 0 ? null : File.ReadAllBytes(files[0]);
    }

    [Fact]
    public void RuleFieldsAgreeWithTheRecordDecoder()
    {
        if (File1("D6ITEM.DAT") is not { } file)
        {
            return;
        }
        var kinds = ItemRulesReader.Read(file);
        var table = ItemDatabase.Parse(file);
        Assert.Equal(ItemKindReader.Slots, kinds.Count);
        for (var id = 1; id <= table.Records.Count; id++)
        {
            var k = kinds[id];
            var r = table[id];
            var at = $"item {id}";
            Assert.True(NameFixes.Item(id, n => table[n].Name) == System.Text.Encoding.Latin1.GetString(k.Name).Split('\0')[0], $"{at} name");
            Assert.True(r.Weight == k.Weight && r.Icon == k.Icon && r.Price == k.Price && (uint)r.Restrictions == k.Restrictions, $"{at} weight, icon, price, restrictions");
            Assert.True(r.Charges.Count == k.Charges.Count && r.Charges.Sides == k.Charges.Sides && r.Charges.Bonus == k.Charges.Bonus, $"{at} charges");
            Assert.True(r.ArmorClass == k.ArmorClass && r.Penalty == k.Penalty && r.Regeneration == k.Regeneration && r.DamageExtra[1] == k.Guard, $"{at} armour");
            Assert.True(r.Resistances.SequenceEqual(k.Resistances), $"{at} resistances");
        }
        for (var id = table.Records.Count + 1; id < kinds.Count; id++)
        {
            Assert.True(kinds[id].Weight == 0 && kinds[id].Name.All(b => b == 0), $"empty slot {id}");
        }
    }

    [Fact]
    public void EveryKindsIconFitsThePacksGrid()
    {
        if (File1("D6ITEM.DAT") is not { } items || File1("deep6.exe") is not { } exe)
        {
            return;
        }
        var icons = ItemExeTables.IconSizes(ExeImage.Open(exe));
        var kinds = ItemRulesReader.Read(items);
        Assert.Equal(ItemExeTables.Icons, icons.Count);
        for (var id = 1; id < kinds.Count && kinds[id].Name[0] != 0; id++)
        {
            var size = icons[kinds[id].Icon];
            Assert.True(size.Width is >= 1 and <= PackGrid.Columns && size.Height is >= 1 and <= PackGrid.Rows, $"item {id} icon {kinds[id].Icon}: {size}");
        }
    }

    [Fact]
    public void SpellPlacesNameEachSpellOnce()
    {
        if (File1("deep6.exe") is not { } exe)
        {
            return;
        }
        var places = ItemExeTables.SpellPlaces(GameExeTables.Read(exe).Spells);
        Assert.Equal(105, places.Count);
        Assert.Equal(Enumerable.Range(1, 105), places.Select(p => (int)p.Id).Order());
        Assert.All(places, p => Assert.True(p.Mana > 0, $"spell {p.Id}"));
    }

    [Fact]
    public void TreasureEntriesNameListsAndKindsThatExist()
    {
        if (File1("D6TREAS.DAT") is not { } treasure || File1("D6TRLIST.DAT") is not { } lists || File1("D6ITEM.DAT") is not { } items)
        {
            return;
        }
        var records = TreasureTables.Records(treasure);
        var all = TreasureTables.Lists(lists);
        var count = ItemDatabase.Parse(items).Records.Count;
        foreach (var list in all)
        {
            for (var r = 0; r < TreasureList.Ranges; r++)
            {
                Assert.True(list.First[r] <= count && list.Last[r] <= count, $"a range past the {count} kinds: {list.First[r]}..{list.Last[r]}");
            }
        }
        var fromLists = 0;
        foreach (var record in records.Skip(1))
        {
            foreach (var e in record!.Where(e => e.Kind == WW.Core.Items.TreasureEntry.FromLists))
            {
                fromLists++;
                Assert.True(e.Values.All(v => v >= 0 && v < all.Count), $"list numbers {string.Join(",", e.Values)} of {all.Count}");
            }
        }
        Assert.True(fromLists > 0, "no entry draws from the lists");
    }
}
