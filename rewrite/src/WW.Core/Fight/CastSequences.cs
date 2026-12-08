using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>The caster's model sequence, from the spell row or monster ability and the animation sets its body has loaded.</summary>
// orig: SpellAnimSeq_, FindSpellAnimSeq_ (combat.c)
public static class CastSequences
{
    private const int Cast = 100, RaisedCast = 102, LowCast = 103, Breath = 150, OtherBreath = 115, Ready = 47;

    /// <summary>The requested set for a spell row, or the ability's own breath or gesture.</summary>
    // orig: SpellAnimSeq_ (combat.c); jump table
    public static int Requested(Creature caster, ModelAnimations? model, int spell, IReadOnlyList<SpellFacts> spells) => spell switch
    {
        < 1000 => spells[spell].CastAnimation,
        1000 or 1001 or 1003 or 1004 or 1006 or 1015 or 1018 or 1021 or 1022 or 1023 or 1024 or 1028 or 1029 or 1032 or 1035 => Pose(caster, model, Breath, true),
        1002 or 1025 or 1036 => Pose(caster, model, OtherBreath, true),
        1010 or 1011 => 0,
        1013 or 1045 => RaisedCast,
        1034 => Pose(caster, model, caster.CorpseTurn switch { 2 => 225, 1 => 220, _ => Breath }, true),
        _ => Cast,
    };

    /// <summary>Tries the requested set, its alternatives and ordinary casting sets in the order used by the fight.</summary>
    // orig: FindSpellAnimSeq_ (combat.c)
    public static int Find(Creature caster, ModelAnimations? model, int asked)
    {
        if (model?.IsLoaded(asked) == true)
        {
            return Pose(caster, model, asked, false);
        }
        ReadOnlySpan<int> alternatives = asked switch
        {
            Cast => [Breath, OtherBreath],
            101 or RaisedCast => [LowCast],
            LowCast => [RaisedCast],
            Breath => [OtherBreath],
            OtherBreath => [Breath],
            _ => [],
        };
        foreach (var candidate in alternatives)
        {
            if (model?.IsLoaded(candidate) == true)
            {
                return Pose(caster, model, candidate, false);
            }
        }
        for (var candidate = Cast; candidate <= LowCast; candidate++)
        {
            if (model?.IsLoaded(candidate) == true)
            {
                return Pose(caster, model, candidate, false);
            }
        }
        return AnimationChoices.Ready(caster, model, Ready);
    }

    // orig: Anim_Spell_, Anim_Breath_ (asets.c)
    private static int Pose(Creature caster, ModelAnimations? model, int asked, bool breath)
    {
        if ((caster.AiFlags & CreatureFlags.Untargetable) != 0)
        {
            return 0;
        }
        if ((caster.AiFlags & CreatureFlags.Mount) != 0 && (caster.Flags & MoveFlags.Hover) != 0)
        {
            var mounted = breath ? 175 : 147;
            if (model?.IsLoaded(mounted) == true)
            {
                return mounted;
            }
            if (model?.IsLoaded(135) == true)
            {
                return 135;
            }
        }
        return !breath && (caster.AiFlags & CreatureFlags.Rider) != 0 ? 190 : asked;
    }
}
