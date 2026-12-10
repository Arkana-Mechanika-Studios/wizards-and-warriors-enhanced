using WW.Core.Physics;

namespace WW.Core.Creatures;

// The creature's turn under the game's rules: switch 1.1.4
// new: the rules' half of CreatureTurn
public sealed partial class CreatureTurn
{
    /// <summary>The rules the game plays with: switch 1.1.4 (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    // the fade's start level: Monster_SetFade_ passes the byte as signed, so a start of 128 or more is a negative level (one see-through frame); Fixed (1.1.4)
    // reads it unsigned, held at the most translucent
    // orig: Monster_SetFade_ (monster.c); GraphObj_SetTL_ gets the level as a signed byte
    private int FadeStart(Creature c) => GameRules.IsOn(RuleSets.RuleSwitches.FadeStartUnsigned) ? c.FadeLevel : (sbyte)c.FadeLevel;
}
