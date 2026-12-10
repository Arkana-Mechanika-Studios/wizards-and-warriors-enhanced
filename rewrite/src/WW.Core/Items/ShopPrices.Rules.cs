namespace WW.Core.Items;

// the rules the shops' prices play with
// new: switches X2 and 1.1.21i reach ItemEnchants.Value through the prices
public sealed partial class ShopPrices
{
    /// <summary>The rules the game plays with (Classic when none is given): the enchantments' worth asks switches X2 and 1.1.21i.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;
}
