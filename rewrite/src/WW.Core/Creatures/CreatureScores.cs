using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>A creature's eight scores at +0x1CC, a word each, under the names the C# gives them.</summary>
// orig: _gMonster (monster.c); the creature's scores at +0x1CC: strength, spot, two unnamed, sleight, sneak, one unnamed, composure, level
public static class CreatureScores
{
    /// <summary>The number of the scores.</summary>
    public const int Count = 8;

    /// <summary>Sets the score <paramref name="n"/> (0 to 7) of the creature.</summary>
    public static void Set(Creature c, int n, short value)
    {
        switch (n)
        {
            case 0: c.Strength = value; break;
            case 1: c.Spot = value; break;
            case 2: c.OtherAbilities[0] = value; break;
            case 3: c.OtherAbilities[1] = c.Sleight = value; break;
            case 4: c.Sneak = value; break;
            case 5: c.OtherAbilities[2] = value; break;
            case 6: c.OtherAbilities[3] = c.Composure = value; break;
            case 7: c.Level = value; break;
        }
    }
}
