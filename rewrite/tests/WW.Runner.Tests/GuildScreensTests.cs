using WW.Core.Characters;
using WW.Core.Screens;
using WW.Runner.Screens;
using Xunit;
using static WW.Runner.Tests.BuildingTests;

namespace WW.Runner.Tests;

/// <summary>
/// The guilds' role and training screens, played as a host plays them over the creation tour's roster: a member of the guild enters its menu,
/// its training screen lists what the guild offers at its rank (the first, the guild's own ability) and trains it once a level for its price; its role
/// screen lists the roles the guild offers with their states; DONE goes back to the guild's menu. Each field has its role icon and name as values.
/// </summary>
public sealed class GuildScreensTests
{
    // the five guilds: their loops are one code (the original differs only in the guild number, strings and pictures); the guild's ball in its building
    [Theory]
    [InlineData(GameStage.Dojo, Training.Dojo, 3, BuildingScreen.DojoGuild, BuildingScreen.DojoTraining, BuildingScreen.DojoRoles)]
    [InlineData(GameStage.PawnShop, Training.Pawn, 3, BuildingScreen.PawnGuild, BuildingScreen.PawnTraining, BuildingScreen.PawnRoles)]
    [InlineData(GameStage.MagicShop, Training.Mage, 5, BuildingScreen.MageGuild, BuildingScreen.MageTraining, BuildingScreen.MageRoles)]
    [InlineData(GameStage.Temple, Training.Temple, 5, BuildingScreen.TempleGuild, BuildingScreen.TempleTraining, BuildingScreen.TempleRoles)]
    [InlineData(GameStage.Armory, Training.Smith, 5, BuildingScreen.ArmoryGuild, BuildingScreen.ArmoryTraining, BuildingScreen.ArmoryRoles)]
    public void AGuildTrainsItsAbilityOnceALevelAndListsItsRoles(GameStage stage, int guild, int guildBall, BuildingScreen menu, BuildingScreen training,
        BuildingScreen roles)
    {
        if (Open() is not { } town)
        {
            return;
        }
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 20000);
        steered.GuildRanks[guild] = 1;
        town.OpenBuilding(stage);
        var frame = Quiet(town, Turn(town));
        frame = Press(town, frame, "Ball", guildBall);
        Assert.Equal((int)menu, frame.PictureSet);

        // the training screen: the guild's own ability first (GetTrainFlags_), trained once for its price (GetTrainAbilPrice_), then refused this level
        frame = Press(town, frame, "Ball", 1);
        Assert.Equal((int)training, frame.PictureSet);
        Assert.Equal([1, 4, 5, 6], Balls(frame));
        var screen = (GuildTrainingScreen)town.Building!.Rules;
        var first = screen.Training.Offers[0];
        Assert.Equal(Training.AbilityOffer, first.Kind);
        Assert.Equal(guild, first.Value);                   // the guild's own ability (GetTrainFlags_: smith 0 ... dojo 4)
        var values = ScreenValues.Town(town);
        Assert.Equal(ScreenValues.RoleButtons, values.Pictures["Item:0"][0].Set);
        Assert.Contains(values.Texts, t => t.Key.StartsWith("Item@156,307", StringComparison.Ordinal) && t.Value.Length > 0 && t.Value == t.Value.ToLowerInvariant());
        var ability = steered.Abilities[first.Value];
        var price = screen.Training.AbilityPrice(town.Party.Steered, first.Value);
        var gold = steered.Gold;
        frame = Press(town, frame, "Item", 0);
        Assert.Equal(ability + 1, steered.Abilities[first.Value]);
        Assert.Equal(gold - price, steered.Gold);
        frame = Press(town, frame, "Item", 0);
        Assert.Equal(ability + 1, steered.Abilities[first.Value]);
        frame = Press(town, frame, "Ball", 6);
        Assert.Equal((int)menu, frame.PictureSet);

        // the role screen: the roles offered (roleok above 0) shown, each a field with its role icon; DONE back to the menu
        frame = Press(town, frame, "Ball", 0);
        Assert.Equal((int)roles, frame.PictureSet);
        Assert.Equal([0, 4, 5, 6], Balls(frame));
        var roleScreen = (GuildRolesScreen)town.Building!.Rules;
        var offered = roleScreen.Offered().ToList();
        Assert.NotEmpty(offered);
        var items = frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Item").Select(e => e.Argument).ToList();
        Assert.Equal(offered.Take(5), items);
        values = ScreenValues.Town(town);
        Assert.Equal(offered[0], values.Pictures[$"Item:{offered[0]}"][0].Number);
        frame = Press(town, frame, "Ball", 6);
        Assert.Equal((int)menu, frame.PictureSet);
    }
}
