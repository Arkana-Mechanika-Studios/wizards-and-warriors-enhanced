using WW.Core.Creatures;

namespace WW.Core.Items;

/// <summary>A trapped box's creature starts: its sequence plays (the ready stance queued after it), and its action is set to "come out" (14).</summary>
// orig: InitTrapMonster_ (traps.c); as the original behaves (eax the creature, edx the sequence)
public sealed class TrapCreature(CreatureTable table, IAnimationSets animations)
{
    private const ushort ComeOut = 14;

    /// <summary>Creature <paramref name="mon"/> plays <paramref name="sequence"/> (250 or 251) and takes the action that follows it.</summary>
    // C: Anim_Ready_ is asked for sequence 0 with -1, -1; IntrMonsterAnimSet_ gets the ready stance next and the -1 left on the stack as its fourth
    public void Ready(int mon, int sequence)
    {
        animations.PlayAnimation(mon, sequence, animations.ReadyAnimation(mon, 0), -1, -1);
        var c = table[mon];
        c.Action = ComeOut;
        c.ActionArg = (short)ComeOut;
        c.Gait = 0;
        c.ActionAnimation = c.AnimSeq;
        c.PhaseClock = 0;
    }
}
