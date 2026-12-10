using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;

namespace WW.Core.Tests;

/// <summary>
/// A pouch given by an NPC (a category-13 kind, the Pouch 95 the only one) goes into a free pack slot in both presets (switch 1.1.21g, data-protecting); the
/// original's <c>GiveItemToPC_</c> leaves it in slot 56, the fist's, where it never shows and is lost at the next change of equipment.
/// </summary>
// new: tests Inventory.Give against GiveItemToPC_ (townsmit.c)
public sealed class PouchGivenTests
{
    private const int Pouch = 1, Fist = Equipment.FirstNatural;

    private static (Inventory Inventory, PartyMember Member) Make(GameRules rules)
    {
        var member = new PartyMember();
        ItemKind[] kinds = [new(), new() { Category = ItemKind.Resource, Weight = 1 }];
        IconSize[] icons = [new(1, 1)];
        var maker = new ItemMaker(kinds, _ => 0);
        var equipment = new Equipment(maker, icons, [], null, null);
        member.Items[0].Id = Pouch;                                 // the first pack slot taken: the pouch goes to the next
        return (new Inventory(maker, equipment, icons, [member], null, new GameRandom(1), null!) { GameRules = rules }, member);
    }

    [Theory]
    [InlineData(RulePreset.Classic)]
    [InlineData(RulePreset.Fixed)]
    public void APouchGoesIntoAFreePackSlotInBothPresets(RulePreset preset)
    {
        var (inventory, member) = Make(GameRules.Of(preset));
        var slot = inventory.Give(member, Inventory.None, Pouch, ItemSource.Whole, null, out _);
        Assert.Equal(1, slot);
        Assert.Equal(Pouch, member.Items[1].Id);
        Assert.Equal(0, member.Items[Fist].Id);
    }

    [Fact]
    public void WithTheSwitchOffThePouchTakesTheFistsSlotAsInTheOriginal()
    {
        var (inventory, member) = Make(GameRules.Classic.With(RuleSwitches.PouchFromNpcToPack, false));
        Assert.Equal(Fist, inventory.Give(member, Inventory.None, Pouch, ItemSource.Whole, null, out _));
        Assert.Equal(Pouch, member.Items[Fist].Id);
    }
}
