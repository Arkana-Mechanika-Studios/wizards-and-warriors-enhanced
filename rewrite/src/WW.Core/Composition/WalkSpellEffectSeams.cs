using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Sound;

namespace WW.Core.Composition;

/// <summary>
/// What a spell reaching its target leaves outside the C#, answered for the visible walk. The fight's deeds are
/// given the spells' helpers and line helpers (SpellEffects, SpellLines), and <see cref="PortedSpellEffects"/> answers every damage, affliction, cure, charm, raising,
/// shape and summoning call with them; this class answers the rest (the box, the minds, the creature table, a spell's visual through the effects, the network). The
/// lines go to <see cref="ICombatLog"/>. Every answer is labelled. Also the helpers' own seam (a sound at a place).
/// </summary>
// new: the walk's answers to ISpellWorldSeams and ISpellHelperWorldSeams, the parts PortedSpellEffects and PortedSpellHelperSeams pass on (spells.md)
public sealed class WalkSpellEffectSeams(ICombatLog reports, WorldSounds sounds) : ISpellWorldSeams, ISpellHelperWorldSeams
{
    /// <summary>The spells' effects: a spell's visual is made through them.</summary>
    public WalkEffects? Effects { get; set; }

    /// <inheritdoc/>
    /// <remarks>A box or trap is pried open (how 0) or disarmed (how 1: the careful way) with the skill.</remarks>
    // orig: PryTheBox_ (traps.c); C# (TrapRules.Pry)
    public void PryTheBox(int caster, int target, int skill, int how) => Items?.Rules.Pry(caster, target, skill, how != 0);

    /// <summary>Items part 2's rules over the walk, set once they are built; until then a box is not pried.</summary>
    public WalkItemsInWorld? Items { get; set; }

    /// <summary>The mind read (<see cref="Scripts.MindReading"/>), set by the walk; null: none.</summary>
    public Scripts.MindReading? Minds { get; set; }

    /// <inheritdoc/>
    // orig: NpcMindRead_ (npc.c); C# (MindReading.Read)
    public void ReadMind(int caster, int target) => Minds?.Read(caster, target);

    /// <inheritdoc/>
    // orig: WorldMonsterExists_ (monster.c); as the original behaves: the slots from 6 below gCreaturesN, one in use of the kind (word +0x0A), not dead for good
    // (+0x20A below 3) and not out of play (flag 2)
    public bool CreatureExists(int kind)
    {
        for (var i = CreatureTable.PartySlots; Creatures is { } table && i < table.Count; i++)
        {
            var c = table[i];
            if (c.InUse != 0 && c.Kind == kind && c.DeathState < 3 && (c.AiFlags & CreatureFlags.Gone) == 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The creature table (set by the world); null: no creature exists.</summary>
    public CreatureTable? Creatures { get; set; }

    /// <inheritdoc/>
    /// <remarks>The effects' C# (the AI part 1's).</remarks>
    // orig: StartSpellEFX_ (combat.c); C# (EffectMaking.Start)
    public void StartEffect(int caster, int target, int effect) => Effects?.Making.Start(caster, target, effect);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the sound at the place (type 4)
    public void SoundAt(int sound, Vec3 place) => sounds.Point(sound, place);

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_POLYMONS_): a creature's change of shape is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_POLYMONS_ (network.c) seam
    public void PolymorphTold(int mon, int kind, int effect)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_POLYCET_): a spirit joining is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_POLYCET_ (network.c) seam
    public void SpiritJoinTold(int mon)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_TORCHLIGHT_): a member's light is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_TORCHLIGHT_ (network.c) seam
    public void LightTold(int member)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_SPIRITEYE_): a member's spirit eye is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_SPIRITEYE_ (network.c) seam
    public void SpiritEyeTold(int member)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PCGOLD_): a member's gold is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_PCGOLD_ (network.c) seam
    public void GoldTold(int member, int amount)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PMAN_): a creature's state is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_PMAN_ (network.c) seam
    public void StateTold(int mon)
    {
    }

    /// <inheritdoc/>
    public ICombatLog Log => reports;
}
