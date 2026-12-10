using WW.Content.Text;
using WW.Core.Fight;
using WW.Core.Text;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The item box's lines (ShopBoxText_, ItemBoxText_ as the original behaves) over the game's string table: an owned stack of darts as the original's sell box shows it,
/// the same not identified, a worn cursed armour the member may not use, a scroll's charges only with its spell, a bag of gold, and a stock item's toughness.
/// </summary>
// new: no original counterpart; the expected lines are the original's capture (the dart) and the original's rules (scratch spec)
public sealed class ItemBoxLinesTests
{
    private const short Heal = 2, Scroll = 6;

    private static ItemBoxLines? Lines()
    {
        if (WalkGameTests.GameFolder() is not { } game || !File.Exists(Path.Combine(game, "D6STRING.DAT")))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the item box's lines need WW_GAME_DIR");
            return null;
        }
        var strings = TextReaders.ReadStrings(File.ReadAllBytes(Path.Combine(game, "D6STRING.DAT")));
        return new ItemBoxLines(strings, [new SpellFacts(1, 1, 0), new SpellFacts(Heal, 1, 0)]);
    }

    private static ItemKind Dart() => new()
    {
        Category = ItemKind.Weapon, WeaponKind = ItemKind.ThrownWeapon, Skill = 7, StrengthNeeded = 2, Damage = new Dice(1, 2, 1), Flags = ItemKind.Stacks, Weight = 1,
    };

    private static InventoryItem Owned(ItemKind k, byte flags, int charges) => new() { Id = 1, Flags = flags, Charges = charges, Damage = k.Damage, ArmorClass = k.ArmorClass };

    /// <summary>The sell box of five feather darts: the original's capture h02_sell_1's lines.</summary>
    [Fact]
    public void AnOwnedStackShowsTheLinesOfTheOriginalsSellBox()
    {
        if (Lines() is not { } lines)
        {
            return;
        }
        var (warning, shown) = lines.OfOwned(Owned(Dart(), InventoryItem.Identified, 5), Dart(), usable: true);
        Assert.Equal("", warning);
        Assert.Equal(["Throwing Weapon", "Throwing Skill", "Minimum Strength 2", "Damage 2-3", "5 Quantity", "0.5 Lbs"], shown.Where(l => l.Length > 0));
    }

    /// <summary>Not identified: the kind, "UNIDENTIFIED", a stack's quantity and the weight only.</summary>
    [Fact]
    public void AnItemNotIdentifiedHidesItsSkillDamageAndBonuses()
    {
        if (Lines() is not { } lines)
        {
            return;
        }
        var item = Owned(Dart(), 0, 5);
        item.Heft = 2;
        var (_, shown) = lines.OfOwned(item, Dart(), usable: true);
        Assert.Equal(["Throwing Weapon", "UNIDENTIFIED", "5 Quantity", "0.5 Lbs"], shown.Where(l => l.Length > 0));
    }

    /// <summary>A worn, cursed body armour one better than its kind, the member not allowed it: both marks, its rating, the difference, the wear lost.</summary>
    [Fact]
    public void AWornCursedArmourShowsItsMarksRatingDifferenceAndWear()
    {
        if (Lines() is not { } lines)
        {
            return;
        }
        var k = new ItemKind { Category = ItemKind.Armor, WeaponKind = 0, ArmorClass = 5, Durability = new Dice(10, 1, 0), Weight = 150 };
        var item = Owned(k, InventoryItem.Identified | InventoryItem.CursedWorn, 0);
        (item.ArmorClass, item.Condition) = (6, 7);
        var (warning, shown) = lines.OfOwned(item, k, usable: false);
        Assert.Equal("*Cursed* *Restricted*", warning);
        Assert.Equal(["Body Armor", "AC Rating 2.40", "AC+1", "Repair Damage 30%", "15.0 Lbs"], shown.Where(l => l.Length > 0));
    }

    /// <summary>A scroll's charges are listed only with its spell; the spell line names it.</summary>
    [Fact]
    public void AnItemsChargesComeWithItsSpellOnly()
    {
        if (Lines() is not { } lines)
        {
            return;
        }
        var k = new ItemKind { Category = Scroll, Weight = 5 };
        var item = Owned(k, InventoryItem.Identified, 3);
        Assert.DoesNotContain(lines.OfOwned(item, k, true).Lines, l => l.Contains("Charge", StringComparison.Ordinal));
        item.Spell = Heal;
        Assert.Equal(["Scroll", "Heal Spell", "3 Charges", "0.5 Lbs"], lines.OfOwned(item, k, true).Lines.Where(l => l.Length > 0));
    }

    /// <summary>A bag of gold: its coins, no weight.</summary>
    [Fact]
    public void ABagOfGoldShowsItsCoins()
    {
        if (Lines() is not { } lines)
        {
            return;
        }
        var k = new ItemKind { Category = ItemKind.Gold, Weight = 1 };
        Assert.Equal(["1200 Gold"], lines.OfOwned(Owned(k, InventoryItem.Identified, 1200), k, true).Lines.Where(l => l.Length > 0));
    }

    /// <summary>A stock item: its toughness and regeneration on one line; charges without a spell are not listed.</summary>
    [Fact]
    public void AStockItemShowsItsToughnessAndNoChargesWithoutASpell()
    {
        if (Lines() is not { } lines)
        {
            return;
        }
        var k = new ItemKind { Category = 0, Toughness = 20, Regeneration = 1, Charges = new Dice(1, 1, 2), Weight = 10 };
        Assert.Equal(["Special", "Tough:20% Regen+1", "1.0 Lbs"], lines.OfKind(k).Where(l => l.Length > 0));
    }

    /// <summary>
    /// The worn share of a protection (8.13, both modes): boots (the feet's 15%) with Fire 20 show "(worn 3%)", the same on a ring (counted whole) shows no
    /// note, on a shield (not counted) "(worn 0%)"; the stock box shows it as the owned one does.
    /// </summary>
    [Fact]
    public void AProtectionShowsWhatItGivesWornBeside()
    {
        if (Lines() is not { } lines)
        {
            return;
        }
        const int Fire = 0;
        string Protection(ItemKind k, bool owned)
        {
            k.Resistances[Fire] = 20;
            var item = Owned(k, InventoryItem.Identified, 0);
            item.Resistances[Fire] = 20;
            var shown = owned ? lines.OfOwned(item, k, true).Lines : lines.OfKind(k);
            return Assert.Single(shown, l => l.StartsWith("Protect ", StringComparison.Ordinal));
        }
        var boots = new ItemKind { Category = ItemKind.Armor, WeaponKind = 4, Weight = 10 };
        Assert.EndsWith(":20% (worn 3%)", Protection(boots, owned: true), StringComparison.Ordinal);
        Assert.EndsWith(":20% (worn 3%)", Protection(boots, owned: false), StringComparison.Ordinal);
        Assert.EndsWith(":20%", Protection(new ItemKind { Category = ItemKind.Jewelry, Weight = 1 }, owned: true), StringComparison.Ordinal);
        Assert.EndsWith(":20% (worn 0%)", Protection(new ItemKind { Category = ItemKind.Shield, Weight = 50 }, owned: true), StringComparison.Ordinal);
    }
}
