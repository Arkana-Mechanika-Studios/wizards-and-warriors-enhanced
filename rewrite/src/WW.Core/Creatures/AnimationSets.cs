using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>
/// The animation sets of the creatures' bodies: the loaded bits, the movers' choosers (<see cref="AnimationChoices"/>), the deeds' choosers (<see cref="ActionChoices"/>)
/// and the variant by chance are ported; the queue (IntrMonsterAnimSet_, NextMonsterAnimSet_) as the original behaves.
/// </summary>
// new: the one IAnimationSets of the game, over the creature table and the bodies' models
public sealed class AnimationSets(CreatureTable table, ObjectWorld world, GameRandom random) : IAnimationSets
{
    private const short NoSequence = -1;

    /// <summary>Whether the body's model has the sequence loaded (model +1748, set by the model's load); a body without a model has none.</summary>
    // orig: ASetLoaded_ (asets.c); C# (ModelAnimations.IsLoaded)
    public bool HasAnimation(int mon, int sequence) => Model(mon)?.IsLoaded(sequence) ?? false;

    /// <inheritdoc/>
    // orig: Anim_Ready_ (asets.c); C# (AnimationChoices.Ready)
    public int ReadyAnimation(int mon, int sequence) => AnimationChoices.Ready(table[mon], Model(mon), sequence);

    // the body's model's animation sets (the object's +0x68), null without a model
    private ModelAnimations? Model(int mon) => world.CreatureObjects[mon].Animations;

    /// <inheritdoc/>
    // orig: Anim_SwordSwing_ (asets.c); C# (ActionChoices.Swing)
    public int SwingAnimation(int mon, int sequence) => ActionChoices.Swing(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    // orig: Anim_Throw_ (asets.c); C# (ActionChoices.Throw)
    public int ThrowAnimation(int mon, int sequence) => ActionChoices.Throw(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    // orig: Anim_LBow_ (asets.c); C# (ActionChoices.Bow)
    public int BowAnimation(int mon, int sequence) => ActionChoices.Bow(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    // orig: Anim_Death_ (asets.c); C# (ActionChoices.Death)
    public int DeathAnimation(int mon, int sequence) => ActionChoices.Death(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    // orig: Anim_DeadDown_ (asets.c); C# (ActionChoices.DeadDown)
    public int DeadDownAnimation(int mon, int sequence) => ActionChoices.DeadDown(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    // orig: Anim_Wound_ (asets.c); C# (ActionChoices.Wound)
    public int WoundAnimation(int mon, int sequence) => ActionChoices.Wound(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    // orig: Anim_Block_ (asets.c); C# (ActionChoices.Block)
    public int BlockAnimation(int mon, int sequence) => ActionChoices.Block(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    // orig: Anim_Steal_ (asets.c); C# (ActionChoices.Steal)
    public int StealAnimation(int mon, int sequence) => ActionChoices.Steal(table[mon], sequence);

    /// <inheritdoc/>
    // orig: Anim_Useitem_ (asets.c); C# (ActionChoices.UseItem)
    public int UseAnimation(int mon, int sequence) => ActionChoices.UseItem(table[mon], Model(mon), sequence);

    /// <inheritdoc/>
    /// <remarks>A rider's is always the first. A draw below the count (1 at least) picks where the search starts; the first variant the model has, going round, answers; 0 when it has none.</remarks>
    // orig: ASetRandom_ (asets.c); as the original behaves; tests: WW.FunctionTests AttachedObjectAdapters
    public int AnimationVariant(int mon, int first, int count)
    {
        if ((table[mon].AiFlags & CreatureFlags.Rider) != 0)
        {
            return 0;
        }
        count = count < 1 ? 1 : count;
        var variant = random.Next(count);
        for (var tried = 0; tried < count; tried++)
        {
            if (HasAnimation(mon, first + variant))
            {
                return variant;
            }
            variant = (variant + 1) % count;
        }
        return 0;
    }

    /// <inheritdoc/>
    // orig: Anim_Walk_ (asets.c) asked for 6; C# (AnimationChoices.WalkSequence)
    public int WalkSequence(int mon) => AnimationChoices.WalkSequence(table[mon], Model(mon), AnimationChoices.Walk);

    /// <inheritdoc/>
    // orig: Anim_Run_ (asets.c) asked for 11; C# (AnimationChoices.RunSequence)
    public int RunSequence(int mon) => AnimationChoices.RunSequence(table[mon], Model(mon), AnimationChoices.Run);

    /// <inheritdoc/>
    // orig: Anim_TakeOff_ (asets.c); C# (AnimationChoices.TakeOffSequence)
    public int TakeOffSequence(int mon) => AnimationChoices.TakeOffSequence(table[mon], Model(mon));

    /// <inheritdoc/>
    // orig: Anim_Landing_ (asets.c); C# (AnimationChoices.LandingSequence)
    public int LandingSequence(int mon) => AnimationChoices.LandingSequence(table[mon], Model(mon));

    /// <inheritdoc/>
    // orig: Anim_ISReady_ (asets.c); C# (AnimationChoices.IsReadyStance); tests: WW.FunctionTests Window5Adapters
    public bool IsReadyStance(int sequence) => AnimationChoices.IsReadyStance(sequence);

    /// <inheritdoc/>
    // orig: EndWalk_ (monster.c); as the original behaves (Anim_Ready_ with 0, then IntrMonsterAnimSet_ with -1 after it)
    public void EndWalk(int mon) => PlayAnimation(mon, ReadyAnimation(mon, 0), -1, -1, -1);

    /// <inheritdoc/>
    // orig: IntrMonsterAnimSet_ (monster.c)
    // as the original behaves (not function-tested): the sequence plays from its first frame, the loaded ones queue after it
    public void PlayAnimation(int mon, int sequence, int next, int third, int fourth)
    {
        var c = table[mon];
        var body = world.CreatureObjects[mon];
        if (HasAnimation(mon, sequence))
        {
            c.AnimSeq = (short)sequence;
            body.Frame = body.Sequences[sequence].First;
        }
        c.AnimSeqBack = c.LaterSequences[0] = c.LaterSequences[1] = c.LaterSequences[2] = NoSequence;
        var n = 0;
        Queue(mon, c, next, ref n);
        Queue(mon, c, third, ref n);
        Queue(mon, c, fourth, ref n);
    }

    /// <inheritdoc/>
    // orig: NextMonsterAnimSet_ (monster.c); as the original behaves: IntrMonsterAnimSet_'s queue without the sequence itself
    public void QueueAnimations(int mon, int second, int third, int fourth, int fifth)
    {
        var c = table[mon];
        c.AnimSeqBack = c.LaterSequences[0] = c.LaterSequences[1] = c.LaterSequences[2] = NoSequence;
        var n = 0;
        Queue(mon, c, second, ref n);
        Queue(mon, c, third, ref n);
        Queue(mon, c, fourth, ref n);
        Queue(mon, c, fifth, ref n);
    }

    // the next loaded sequence goes to the queue's next free place: the second sequence, then the three after it
    private void Queue(int mon, Creature c, int sequence, ref int n)
    {
        if (sequence == NoSequence || !HasAnimation(mon, sequence))
        {
            return;
        }
        if (n == 0)
        {
            c.AnimSeqBack = (short)sequence;
        }
        else
        {
            c.LaterSequences[n - 1] = (short)sequence;
        }
        n++;
    }
}
