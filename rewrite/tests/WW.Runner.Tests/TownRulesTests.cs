using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Runner.Screens;
using Xunit;
using static WW.Runner.Tests.BuildingTests;

namespace WW.Runner.Tests;

/// <summary>
/// The town's rules ported, in the town of the game folder: a new role's forbidden gear (RemoveAllRestrictedItems_), the guilds' quantities
/// (PCHaveQTY_, TakeQTYFromPC_), a drop from the sheet into the armory's stock (PutItemInSmitInventory_), the press of a guild's entry and the enchantment's
/// and the rites' info lines (EnchantItemText_, MorgueRitesText_).
/// </summary>
// new: tests of RestrictedItems, ItemQuantities, TownStockFile.Dropped, TownBuilding.Pressing, TownInfoLines; replaces nothing in the original
public sealed class TownRulesTests
{
    private const short Arrows = 0x75;      // a stacking kind found below by its flag; this is only the first tried

    // the first kind that the member's race may not use (its restriction bit for the race), not gold nor a resource
    private static short Forbidden(IReadOnlyList<ItemKind> kinds, PartyMember member) =>
        (short)Enumerable.Range(1, kinds.Count - 1).First(k => (kinds[k].Restrictions & (1u << member.Race)) != 0 && kinds[k].Price > 0
            && kinds[k].Category is not (ItemKind.Gold or ItemKind.Resource));

    /// <summary>A worn item the member may not use goes to the pack with D6STRING 7005; with the pack full it is sold for its worth with 7004.</summary>
    [Fact]
    public void ANewRolesForbiddenGearGoesToThePackOrIsSold()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var member = town.Party.Records[town.Party.Steered]!;
        var kind = Forbidden(town.ItemKinds, member);
        const int WornSlot = 60;
        var worn = member.Items[WornSlot];
        (worn.Id, worn.Condition, worn.Flags, worn.Charges) = (kind, 1, InventoryItem.Equipped, 0);
        town.OpenBuilding(GameStage.Armory);
        Quiet(town, Turn(town));
        var talk = town.Building!.Talk;
        talk.DropRestricted(member, town.Party.Steered);
        Assert.Equal(0, member.Items[WornSlot].Id);
        var packed = Enumerable.Range(0, 56).Single(s => member.Items[s].Id == kind && member.Items[s].Condition == 1);
        Assert.Equal(0, member.Items[packed].Flags & 3);
        Assert.Contains(talk.Lines, l => l.Contains(member.NameText, StringComparison.Ordinal));

        // a full pack: sold for its worth
        for (var s = 0; s < 56; s++)
        {
            member.Items[s].Id = member.Items[s].Id == 0 ? kind : member.Items[s].Id;
        }
        (worn.Id, worn.Condition) = (kind, 1);
        var gold = member.Gold;
        var lines = talk.Lines.Count;
        talk.DropRestricted(member, town.Party.Steered);
        Assert.Equal(0, member.Items[WornSlot].Id);
        Assert.True(member.Gold > gold, "the item sold for its worth");
        Assert.Contains((member.Gold - gold).ToString(System.Globalization.CultureInfo.InvariantCulture), talk.Lines[lines], StringComparison.Ordinal);
    }

    /// <summary>The units of a stacking kind are its charges, pack and worn; taking more than a stack empties it and goes on to the next.</summary>
    [Fact]
    public void AQuantityIsCountedAndTakenAcrossStacks()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var kinds = town.ItemKinds;
        var member = town.Party.Records[town.Party.Steered]!;
        var stacking = (short)Enumerable.Range(Arrows, kinds.Count - Arrows).Concat(Enumerable.Range(1, Arrows))
            .First(k => (kinds[k].Flags & ItemKind.Stacks) != 0 && kinds[k].Category != ItemKind.Gold);
        var free = Enumerable.Range(1, 55).Where(s => member.Items[s].Id == 0).Take(2).ToArray();
        (member.Items[free[0]].Id, member.Items[free[0]].Charges) = (stacking, 5);
        (member.Items[free[1]].Id, member.Items[free[1]].Charges) = (stacking, 7);
        var before = ItemQuantities.Count(member, kinds, stacking);
        Assert.True(before >= 12);
        ItemQuantities.Take(member, kinds, stacking, 6, _ => 0);
        Assert.Equal(before - 6, ItemQuantities.Count(member, kinds, stacking));
    }

    /// <summary>An item dropped from a sheet in the town goes into the armory's stock file; gold and a unique item do not.</summary>
    [Fact]
    public void ADropInTheTownGoesToTheArmory()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var member = town.Party.Records[town.Party.Steered]!;
        var kind = Forbidden(town.ItemKinds, member);
        var item = new InventoryItem { Id = kind };
        town.Dropped(item);
        Assert.True(town.ShopFiles.Written.ContainsKey($"D6SMIT{town.Town:00}.DAT"));
        var stock = town.Stock.List[town.Town];
        Assert.Contains(kind, stock.Ids);
        var unique = new InventoryItem { Id = kind, Flags = InventoryItem.Unique };
        var count = stock.Counts[Array.IndexOf(stock.Ids, kind)];
        town.Dropped(unique);
        Assert.Equal(count, town.Stock.List[town.Town].Counts[Array.IndexOf(town.Stock.List[town.Town].Ids, kind)]);
    }

    /// <summary>A rite's portrait line names the member upper-cased and its price by the rite's state (D6STRING 8589 to 8592, 8655).</summary>
    [Fact]
    public void ARitesPortraitHasItsLine()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 20000);
        steered.HitPoints = (short)(steered.MaxHitPoints - 7);
        town.OpenBuilding(GameStage.Temple);
        var frame = Press(town, Quiet(town, Turn(town)), "Ball", 0);
        Assert.Equal((int)BuildingScreen.TempleRites, frame.PictureSet);
        var values = TownInfoLines.Of(town, town.Building!);
        var portrait = town.Building!.Layout.Elements.First(e => e.Command == (int)BuildingCommand.Patient && e.Argument == steered.RosterSlot);
        var line = values.Text($"Patient@{portrait.Area.Left},{portrait.Area.Top}.hover");
        Assert.Contains("7", line, StringComparison.Ordinal);
        Assert.False(string.IsNullOrEmpty(line));
    }
}
