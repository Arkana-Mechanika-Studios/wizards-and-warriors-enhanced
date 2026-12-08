namespace WW.Core.Creatures;

/// <summary>
/// The animation sets (asets.c) and a creature's animation queue (monster.c): which sequence a creature plays for a deed, a move or a stance, and the
/// playing of it. One service for every rule that asks; a rule's seam interface hands it out as its <c>Animations</c>.
/// </summary>
// new: one face of asets.c and the queue of monster.c, in place of the per-caller seams that forwarded to it
public interface IAnimationSets
{
    /// <summary>Whether the creature's model has a sequence loaded.</summary>
    // orig: ASetLoaded_ (asets.c)
    bool HasAnimation(int mon, int sequence);

    /// <summary>The ready stance's sequence, asked <paramref name="sequence"/>.</summary>
    // orig: Anim_Ready_ (asets.c)
    int ReadyAnimation(int mon, int sequence);

    /// <summary>A swing's sequence.</summary>
    // orig: Anim_SwordSwing_ (asets.c)
    int SwingAnimation(int mon, int sequence);

    /// <summary>A throw's sequence.</summary>
    // orig: Anim_Throw_ (asets.c)
    int ThrowAnimation(int mon, int sequence);

    /// <summary>A bow shot's sequence.</summary>
    // orig: Anim_LBow_ (asets.c)
    int BowAnimation(int mon, int sequence);

    /// <summary>The dying animation's sequence.</summary>
    // orig: Anim_Death_ (asets.c)
    int DeathAnimation(int mon, int sequence);

    /// <summary>The fallen body's sequence.</summary>
    // orig: Anim_DeadDown_ (asets.c)
    int DeadDownAnimation(int mon, int sequence);

    /// <summary>A wound's sequence.</summary>
    // orig: Anim_Wound_ (asets.c)
    int WoundAnimation(int mon, int sequence);

    /// <summary>A block's sequence.</summary>
    // orig: Anim_Block_ (asets.c)
    int BlockAnimation(int mon, int sequence);

    /// <summary>A theft's sequence.</summary>
    // orig: Anim_Steal_ (asets.c)
    int StealAnimation(int mon, int sequence);

    /// <summary>An item's use's sequence.</summary>
    // orig: Anim_Useitem_ (asets.c)
    int UseAnimation(int mon, int sequence);

    /// <summary>One of a few numbered sequences the model has, by chance: the offset from <paramref name="first"/>.</summary>
    // orig: ASetRandom_ (asets.c)
    int AnimationVariant(int mon, int first, int count);

    /// <summary>The walk's sequence (asked 6).</summary>
    // orig: Anim_Walk_ (asets.c)
    int WalkSequence(int mon);

    /// <summary>The run's sequence (asked 11).</summary>
    // orig: Anim_Run_ (asets.c)
    int RunSequence(int mon);

    /// <summary>The take-off's sequence.</summary>
    // orig: Anim_TakeOff_ (asets.c)
    int TakeOffSequence(int mon);

    /// <summary>The landing's sequence.</summary>
    // orig: Anim_Landing_ (asets.c)
    int LandingSequence(int mon);

    /// <summary>Whether a sequence number is a ready stance: a creature in one may start to walk.</summary>
    // orig: Anim_ISReady_ (asets.c)
    bool IsReadyStance(int sequence);

    /// <summary>The creature plays a sequence, the loaded ones of the next three queued after it.</summary>
    // orig: IntrMonsterAnimSet_ (monster.c)
    void PlayAnimation(int mon, int sequence, int next, int third, int fourth);

    /// <summary>The loaded ones of four sequences are queued after the one playing; the rest of the queue is emptied.</summary>
    // orig: NextMonsterAnimSet_ (monster.c)
    void QueueAnimations(int mon, int second, int third, int fourth, int fifth);

    /// <summary>A walk ends: the creature plays its ready animation (asked 0), nothing queued after it.</summary>
    // orig: EndWalk_ (monster.c)
    void EndWalk(int mon);
}
