using WW.Core.Fight;
using WW.Core.Physics;

namespace WW.Core.Items;

/// <summary>A treasure list: up to ten ranges of item kinds; a range whose first kind is 0 or below is empty.</summary>
/// <param name="First">The first kind of each range (list +0x14 + 4 n).</param>
/// <param name="Last">The last kind of each range (list +0x16 + 4 n).</param>
// orig: _gTreasureList (treasure.c); the records LoadTreasureLists_ (treasure.c) reads from D6TRLIST.DAT
public sealed record TreasureList(short[] First, short[] Last)
{
    /// <summary>The ranges of a list.</summary>
    public const int Ranges = 10;
}

/// <summary>
/// One entry of a treasure record (20 bytes): what it gives, its chance, the dice or the three list numbers, and the chances of the first two lists. The
/// list numbers are changed when the rule fills in an empty second or third list, so the entry is the original's memory, not a copy.
/// </summary>
// orig: MakeMonInventory_ (monster.c); the 20-byte entries of a D6TREAS.DAT record (the creature type's +0xA8 and +0xAC point at two)
public sealed class TreasureEntry
{
    /// <summary>The kinds of entry (+0).</summary>
    public const short Dice1 = 1, Dice2 = 2, FromLists = 3;

    /// <summary>What it gives (+0): 1 or 2 an item rolled as dice, 3 from the lists, 4 experience (chests only).</summary>
    public short Kind;
    /// <summary>The chance it is used, percent (+2).</summary>
    public short Chance;
    /// <summary>The dice, or the three list numbers (+4, +8, +0xC).</summary>
    public int[] Values { get; } = new int[3];
    /// <summary>The chances of the first and the second list, percent (+0x10, +0x12).</summary>
    public short ChanceFirst, ChanceSecond;
}

/// <summary>Rolling treasure: an item kind from a treasure list's entry, and the loot a creature is made with.</summary>
// orig: GetTreasureListItem_ (treasure.c), MakeMonInventory_ (monster.c); as the original behaves; tests: WW.FunctionTests ItemAdapters
public sealed class TreasureRules(IReadOnlyList<TreasureList> lists, ItemMaker maker, GameRandom random)
{
    private const int Entries = 10, LootSlots = 4, Percent = 100;

    /// <summary>
    /// A kind from the lists an entry names: an empty second or third list number takes the one before it (written into the entry); a first of 0 gives
    /// 0. The list is the first below its chance, the second below both chances, else the third; then one of its non-empty ranges, then a kind in it.
    /// </summary>
    // orig: GetTreasureListItem_ (treasure.c); as the original behaves; C: a range whose last is not above its first gives its first without a draw
    public int FromLists(int[] listNumbers, short chanceFirst, short chanceSecond)
    {
        if (listNumbers[1] == 0)
        {
            listNumbers[1] = listNumbers[0];
        }
        if (listNumbers[2] == 0)
        {
            listNumbers[2] = listNumbers[1];
        }
        if (listNumbers[0] == 0)
        {
            return 0;
        }
        var roll = random.Next(Percent);
        var list = lists[roll < chanceFirst ? listNumbers[0] : roll < chanceFirst + chanceSecond ? listNumbers[1] : listNumbers[2]];
        var ranges = new List<int>();
        for (var r = 0; r < TreasureList.Ranges; r++)
        {
            if (list.First[r] > 0)
            {
                ranges.Add(r);
            }
        }
        if (ranges.Count == 0)
        {
            return 0;
        }
        var pick = ranges[random.Next(ranges.Count)];
        var first = list.First[pick];
        var span = list.Last[pick] - first;
        return span > 0 ? first + random.Next(span + 1) : first;
    }

    /// <summary>
    /// A creature's loot, up to four kinds: the first record's entries that pass their chance give kinds, then the second record's give sizes (kept
    /// negative). Entries of other kinds take no place.
    /// </summary>
    // orig: MakeMonInventory_ (monster.c); as the original behaves; the records are the creature type's (+0xA8, +0xAC), either may be none
    public void MakeLoot(Creature creature, IReadOnlyList<TreasureEntry>? kinds, IReadOnlyList<TreasureEntry>? sizes)
    {
        Array.Clear(creature.Loot);
        var count = Fill(creature, kinds, 0, 1);
        if (count < LootSlots)
        {
            Fill(creature, sizes, count, -1);
        }
    }

    private int Fill(Creature creature, IReadOnlyList<TreasureEntry>? record, int count, int sign)
    {
        if (record is null)
        {
            return count;
        }
        for (var e = 0; e < Entries && count < LootSlots; e++)
        {
            var entry = record[e];
            if (entry.Kind == 0 || random.Next(Percent) >= entry.Chance)
            {
                continue;
            }
            int value;
            switch (entry.Kind)
            {
                case TreasureEntry.Dice1 or TreasureEntry.Dice2:
                    value = maker.Roll(new Dice(entry.Values[0], entry.Values[1], entry.Values[2]));
                    break;
                case TreasureEntry.FromLists:
                    value = FromLists(entry.Values, entry.ChanceFirst, entry.ChanceSecond);
                    break;
                default:
                    continue;
            }
            creature.Loot[count++] = (short)(sign * value);
        }
        return count;
    }
}
