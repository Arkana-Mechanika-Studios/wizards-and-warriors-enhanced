using WW.Core.Characters;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Core.Scripts;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

// The rules the town plays with and the shops' shared rules: the prices, the buying, the guilds' joining by them
// new: the town's half of the rules; the shops' rules are ShopTrade's
public sealed partial class TownGame
{
    /// <summary>
    /// The rules the game plays with, as they are now (Classic unless the game says otherwise, as the original's recordings play): the shops and the temple
    /// ask their switches. A new game's are the settings' (<see cref="NewGame.Rules"/>), a walk's its world's.
    /// </summary>
    public Func<Core.RuleSets.GameRules> Rules { get; set; } = () => Core.RuleSets.GameRules.Classic;

    // the members' spare rounds of guild training (switch 8.10, Fixed; Classic: none)
    private TrainingRounds? Rounds() => Rules().IsOn(Core.RuleSets.RuleSwitches.UntrainedLevelsCounted) ? new TrainingRounds(Folder.Extras) : null;

    // the quest items the shops sell back to any member (switch S3), read from the scripts at the first shop
    private QuestKinds? _questItems;

    /// <summary>The open building's shop rules (its prices, use rules, guilds), null before a shop opens: its screens' lines read them.</summary>
    public ShopTrade? OpenTrade { get; private set; }

    // the shops' shared rules: the prices, the buying, the guilds' specials and their joining over the building's party (the guildmaster answers)
    private ShopTrade Trade(BuildingContent content)
    {
        var (equipment, _) = _content.Items(Random);
        var prices = new ShopPrices(_content.ItemKinds, content.ArmourShares) { GameRules = Rules() };
        var buying = new ShopBuying(prices, equipment, _content.ItemKinds) { QuestItems = _questItems ??= LevelLoader.QuestItems(Files, _content.ItemKinds) };
        return OpenTrade = new ShopTrade(prices, buying, _content.ItemKinds, equipment, content.GuildSpecials,
            b => new Training(b.Party.Records, _content.Characters, b.Inventory, _content.Levels(Random), new GuildAnswers(b)) { GameRules = Rules(), Rounds = Rounds() })
        {
            Enchanting = new Enchanting(_content.ItemKinds, _content.Levels(Random), content.ArmourShares),
        };
    }
}
