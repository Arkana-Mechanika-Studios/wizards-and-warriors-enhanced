namespace WW.Content.Records;

/// <summary>
/// A dice expression the way the databases store it: <c>Count</c> dice with <c>Sides</c> sides plus <c>Bonus</c>.
/// Hit points, damage, durability, charges and group sizes all use it.
/// </summary>
/// <param name="Count">Number of dice (for monster hit points this is also the monster's level).</param>
/// <param name="Sides">Sides per die.</param>
/// <param name="Bonus">Flat amount added to the sum.</param>
// orig: DiceRoll_ (the three ints its callers pass); new: groups them as one value
public readonly record struct DiceRoll(int Count, int Sides, int Bonus)
{
    /// <summary>Lowest possible result (every die shows 1).</summary>
    public int Minimum => Count + Bonus;

    /// <summary>Highest possible result (every die shows its top face).</summary>
    public int Maximum => Count * Sides + Bonus;
}
