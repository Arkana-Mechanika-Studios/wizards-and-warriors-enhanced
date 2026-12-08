using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// A guild's specials list (<c>CreateGuildSpecials_</c>): any nonzero answer of <c>ItemIsRestricted_</c> leaves a special out, the -1 of a wand whose
/// spell the member knows too (the temple's crawl: the product offered such wands to a priest and its specials' second page showed five items, not one).
/// </summary>
public sealed class GuildSpecialsOfferTests
{
    private const short WandKind = 1, PlainKind = 2;
    private const int Guild = 2;

    private sealed class Spells : IItemSpellIndex, IItemSpellSeams
    {
        public int ItemSpell(int id) => 0;
        public int HighestSpellLevel(PartyMember member) => 9;
    }

    [Theory]
    [InlineData(true, new short[] { PlainKind })]
    [InlineData(false, new short[] { WandKind, PlainKind })]
    public void AWandOfAKnownSpellIsNotOffered(bool knowsTheSpell, short[] offered)
    {
        ItemKind[] kinds = [new(), new() { Category = ItemKind.Wand, InvokeKind = 4 }, new()];
        var spells = new Spells();
        var equipment = new Equipment(new ItemMaker(kinds, _ => 0), [new(1, 1)], [new SpellPlace(0, 0, 0, 1, 0)], spells, spells);
        var member = new PartyMember();
        if (knowsTheSpell)
        {
            member.SpellsKnown[0] |= 1;
        }
        var list = new ShopList();
        GuildSpecial[] specials = [new(WandKind, Guild, -1, 0), new(PlainKind, Guild, -1, 0)];

        var n = GuildMenuScreen.Offer(member, list, Guild, 0, specials, equipment);

        Assert.Equal(offered, list.Ids.Take(n).ToArray());
        Assert.Equal(offered.Length, list.Present().Count());
    }
}
