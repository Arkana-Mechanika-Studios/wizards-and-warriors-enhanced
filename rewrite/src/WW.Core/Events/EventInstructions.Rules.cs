namespace WW.Core.Events;

// The event instructions under the game's rules: switches 1.1.18a (EFXATPC) and 8.19a (LadderClimb_, in EventEffects)
// new: the rules' half of EventInstructions
public sealed partial class EventInstructions
{
    /// <summary>The rules the game plays with: switches 1.1.18a and 8.19a (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get => _effects.GameRules; init => _effects.GameRules = value; }

    /// <summary>EFXATPC's effect from a place to a living creature: Classic lifts the creature by three quarters of its height each time, Fixed (1.1.18a) leaves it.</summary>
    // orig: ExecuteEventCode_ (events.c); its EventSpell_ call with the creature's own position as the goal
    public void EffectAtCreature(int effect, int sound, int spell, Vec3 from, int who)
    {
        var c = _w.Creatures[who];
        var goal = _effects.Spell(effect, sound, spell, from, who, c.Position, false);
        if (!GameRules.IsOn(RuleSets.RuleSwitches.EventEffectHeight))
        {
            c.Position = goal;   // the original: the lifted goal is written back into the creature's place
        }
    }
}
