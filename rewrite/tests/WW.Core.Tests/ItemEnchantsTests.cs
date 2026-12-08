using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// An item's enchantments and their worth (<c>CountItemEnchants_</c>, <c>CalcEnchantItemValue_</c>) on hand-made items: the counts by kind, the
/// doubling series, the armour's share of the resistances' worth, and none for a plain item. The function tests compare them with the original's.
/// </summary>
public sealed class ItemEnchantsTests
{
    private static (PartyMember Member, ItemKind Kind) Sword()
    {
        var kind = new ItemKind { Category = ItemKind.Weapon, Price = 100, Toughness = 10 };
        var member = new PartyMember();
        member.Items[0].Id = 1;
        member.Items[0].Toughness = 10;
        return (member, kind);
    }

    [Fact]
    public void APlainItemHasNoEnchantmentAndNoWorth()
    {
        var (member, kind) = Sword();
        var counts = new int[ItemEnchants.Kinds];
        Assert.Equal(0, ItemEnchants.Count(member, kind, 0, counts));
        Assert.All(counts, c => Assert.Equal(0, c));
        Assert.Equal(0, ItemEnchants.Value(member, kind, 0, new short[ItemEnchants.BodyParts]));
        Assert.Equal(0, ItemEnchants.Value(member, kind, -1, new short[ItemEnchants.BodyParts]));
    }

    [Fact]
    public void EachMoreOfAKindDoublesItsWorth()
    {
        var (member, kind) = Sword();
        var item = member.Items[0];
        item.Resistances[1] = 45;        // fire by twenties: 2
        item.Heft = 3;                   // 3
        item.Toughness = 35;             // 25 above the kind's: 2 (a part twenty counts)
        var counts = new int[ItemEnchants.Kinds];
        Assert.Equal(7, ItemEnchants.Count(member, kind, 0, counts));
        Assert.Equal(2, counts[ItemEnchants.FirstResistance]);
        Assert.Equal(3, counts[ItemEnchants.Heft]);
        Assert.Equal(2, counts[ItemEnchants.Toughness]);
        // resistances 2,500 + 5,000; heft 1,000 + 2,000 + 4,000; toughness the price times the total and one (800) + 1,600
        Assert.Equal(7500 + 7000 + 2400, ItemEnchants.Value(member, kind, 0, new short[ItemEnchants.BodyParts]));
    }

    [Fact]
    public void AnArmoursResistancesAreWorthItsBodyPartsShare()
    {
        var (member, kind) = Sword();
        kind.Category = ItemKind.Armor;
        kind.WeaponKind = 1;
        member.Items[0].Resistances[0] = 20;
        short[] shares = [40, 30, 20, 15, 15, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0];
        Assert.Equal(30 * 2500 / 100, ItemEnchants.Value(member, kind, 0, shares));
        // part 5 reads part 2's share
        kind.WeaponKind = 5;
        Assert.Equal(20 * 2500 / 100, ItemEnchants.Value(member, kind, 0, shares));
    }
}
