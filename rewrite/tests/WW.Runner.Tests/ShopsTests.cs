using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;
using static WW.Runner.Tests.BuildingTests;

namespace WW.Runner.Tests;

/// <summary>
/// The armory, the magic shop and the temple played as a host plays them over the creation tour's roster: the armory repairs a worn sword and
/// identifies an unknown one; the magic shop makes its stock file and recharges an enchanted sword (the enchantment screen, its price, the naming request);
/// the temple's rites heal a wounded member and a dead one outside the party (its roster record), its donation is given once, its uncursing frees a worn
/// item; each building's guild is entered.
/// </summary>
public sealed class ShopsTests
{
    private const short LongSword = 24;

    // the item kinds of the town open
    private static IReadOnlyList<ItemKind>? Kinds;

    // a free pack slot of the member
    private static int FreeSlot(PartyMember member) => Enumerable.Range(1, 55).First(s => member.Items[s].Id == 0);

    // a long sword laid in a free pack slot, identified, at the condition given
    private static int Sword(PartyMember member, short condition, byte flags = InventoryItem.Identified)
    {
        var slot = FreeSlot(member);
        var item = member.Items[slot];
        (item.Id, item.Condition, item.Flags, item.Charges) = (LongSword, condition, flags, 0);
        Array.Copy(Kinds![LongSword].Name, item.Name, InventoryItem.NameSize);
        return slot;
    }

    [Fact]
    public void TheArmoryRepairsAndIdentifiesAndItsGuildTakesAMember()
    {
        if (Open() is not { } town)
        {
            return;
        }
        Kinds = town.ItemKinds;
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 5000);
        var worn = Sword(steered, 1);
        var unknown = Sword(steered, 5, 0);
        town.OpenBuilding(GameStage.Armory);
        var frame = Quiet(town, Turn(town));
        Assert.Equal((int)BuildingScreen.Armory, frame.PictureSet);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], Balls(frame));
        var shop = (ModeShop)town.Building!.Rules;
        // the game folder's armory file (a played copy) is read, not made
        Assert.False(town.ShopFiles.Written.ContainsKey("D6SMIT00.DAT"));
        Assert.True(shop.Stock.LastPage() > 0);

        // the repair screen lists the worn sword (and the unknown one, below its full condition); a click makes it whole for its price
        frame = Press(town, frame, "Ball", 2);
        Assert.Equal((int)BuildingScreen.ArmoryList, frame.PictureSet);
        Assert.Equal([2, 4, 6, 7], Balls(frame));
        var list = town.Stock.List[ShopStock.Scratch];
        var entry = Array.IndexOf(town.Stock.Slots, worn);
        Assert.True(entry >= 0 && list.Ids[entry] == LongSword);
        var gold = steered.Gold;
        frame = Press(town, frame, "Item", entry);
        Assert.True(steered.Items[worn].Condition > 1);
        Assert.True(steered.Gold < gold);
        frame = Press(town, frame, "Ball", 7);

        // the identify screen: the unknown sword known
        frame = Press(town, frame, "Ball", 3);
        entry = Array.IndexOf(town.Stock.Slots, unknown);
        Assert.True(entry >= 0);
        frame = Press(town, frame, "Item", entry);
        Assert.NotEqual(0, steered.Items[unknown].Flags & InventoryItem.Identified);
        frame = Press(town, frame, "Ball", 7);

        // the guild: a member of the guild enters its menu
        steered.GuildRanks[Training.Smith] = 1;
        frame = Press(town, frame, "Ball", 5);
        Assert.Equal((int)BuildingScreen.ArmoryGuild, frame.PictureSet);
    }

    [Fact]
    public void TheMagicShopRechargesAnEnchantedSwordAndNamesIt()
    {
        if (Open() is not { } town)
        {
            return;
        }
        Kinds = town.ItemKinds;
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 20000);
        // the enchanting skill (26) at level 3; a sword with Flamestrike (24) spent
        steered.SkillPoints[(int)Skill.Enchants] = 400;
        var level = steered.BaseSkillLevel((int)Skill.Enchants);
        Assert.True(level >= 2);
        var slot = Sword(steered, 10);
        steered.Items[slot].Spell = 24;
        town.OpenBuilding(GameStage.MagicShop);
        var frame = Quiet(town, Turn(town));
        Assert.Equal((int)BuildingScreen.MagicShop, frame.PictureSet);
        Assert.True(town.ShopFiles.Written.ContainsKey("D6MAGE00.DAT"));

        // the enchant list; the sword chosen opens the enchantment screen after the press: the recharge offered at 300 a level
        frame = Press(town, frame, "Ball", 2);
        Assert.Equal((int)BuildingScreen.MageList, frame.PictureSet);
        var entry = Array.IndexOf(town.Stock.Slots, slot);
        Assert.True(entry >= 0);
        frame = Press(town, frame, "Item", entry);
        Assert.Equal((int)BuildingScreen.MageEnchant, frame.PictureSet);
        var screen = (EnchantScreen)town.Building!.Rules;
        Assert.Equal([Enchanting.Recharge], screen.Offers);
        var gold = steered.Gold;

        // bought: the price taken, the charges the skill's level, the naming request over the building; Enter keeps the name, raised
        var e = frame.ElementSpan.ToArray().First(x => ScreenCommandNames.Of(frame.Kind, x.Command) == "Item");
        Turn(town, (short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2), PointerButtons.LeftPressed | PointerButtons.LeftHeld);
        Assert.Equal(gold - (300 * level), steered.Gold);
        Assert.Equal(level, steered.Items[slot].Charges);
        Assert.NotNull(town.Request);
        town.Turn(0, 0, PointerButtons.None, 45, [0x0D]);
        Assert.Null(town.Request);
        Assert.StartsWith("Long Sword", System.Text.Encoding.Latin1.GetString(steered.Items[slot].Name));
        // nothing left to add: the screen closes by itself
        frame = Quiet(town, Turn(town));
        for (var n = 0; n < 10; n++)
        {
            frame = Turn(town);
        }
        Assert.Equal((int)BuildingScreen.MageList, frame.PictureSet);
    }

    [Fact]
    public void TheTemplesRitesHealAWoundedMemberAndADeadOneOutsideTheParty()
    {
        if (Open() is not { } town)
        {
            return;
        }
        Kinds = town.ItemKinds;
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 20000);
        steered.HitPoints = (short)(steered.MaxHitPoints - 7);
        // a member of the roster outside the party, dead
        var inParty = town.Party.Order.Select(m => town.Party.Records[m]!.RosterSlot).ToHashSet();
        var outside = Enumerable.Range(0, RosterRules.Slots).FirstOrDefault(s => town.Roster.Places[s] != 0 && town.Roster.Values[s] == 0 && !inParty.Contains(s), -1);
        if (outside >= 0)
        {
            var dead = town.Roster.Read(outside);
            dead.Petrified = TempleRites.Dead;
            town.Roster.Write(outside, dead, town.Roster.Values[outside]);
        }
        town.OpenBuilding(GameStage.Temple);
        var frame = Quiet(town, Turn(town));
        Assert.Equal((int)BuildingScreen.Temple, frame.PictureSet);
        Assert.Equal([0, 1, 2, 3, 4, 5, 6, 7], Balls(frame));

        // the rites: the wounded member listed at its price (7) by its roster slot, healed
        frame = Press(town, frame, "Ball", 0);
        Assert.Equal((int)BuildingScreen.TempleRites, frame.PictureSet);
        var rites = (RitesScreen)town.Building!.Rules;
        Assert.Equal(7, rites.Prices[steered.RosterSlot]);
        var gold = steered.Gold;
        frame = Press(town, frame, "Patient", steered.RosterSlot);
        Assert.Equal(steered.MaxHitPoints, steered.HitPoints);
        Assert.Equal(gold - 7, steered.Gold);
        // the rite's news waits its turn in the dialog queue, behind the guildmaster's greeting
        for (var turns = 0; turns < 1000 && !town.Building!.Talk.Lines.Any(l => l.EndsWith(" is healed!", StringComparison.Ordinal)); turns++)
        {
            frame = Turn(town);
        }
        var talk = town.Building!.Talk;
        Assert.True(talk.Lines.Any(l => l.EndsWith(" is healed!", StringComparison.Ordinal)), $"queued {talk.Queued}, showing {talk.Showing}, replies {talk.Replies.Count(r => r is not null)}, lines {string.Join(" | ", talk.Lines)}");
        if (outside >= 0)
        {
            Assert.True(rites.Prices[outside] > 0);
            frame = Press(town, frame, "Patient", outside);
            Assert.Equal(0, town.Roster.Read(outside).Petrified);
        }
        frame = Press(town, frame, "Ball", 7);

        // the donation: given once (the seventh ability and the willpower up), refused the second time
        var (ability, will) = (steered.Abilities[7], steered.Willpower);
        frame = Press(town, frame, "Ball", 2);
        Assert.Equal(Math.Min(ability + 1, 18), steered.Abilities[7]);
        Assert.Equal(Math.Min(will + 10, 100), steered.Willpower);
        gold = steered.Gold;
        frame = Press(town, frame, "Ball", 2);
        Assert.Equal(gold, steered.Gold);

        // the guild
        steered.GuildRanks[Training.Temple] = 1;
        frame = Press(town, frame, "Ball", 5);
        Assert.Equal((int)BuildingScreen.TempleGuild, frame.PictureSet);
    }
}
