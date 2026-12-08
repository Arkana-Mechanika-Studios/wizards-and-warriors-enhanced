using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>
/// The choosers of the sequence a creature plays for a move: a creature held still plays none (or its plain walk or run); a mount carrying a flier, a seated
/// rider, a swimmer and a flier play their own variant when their model has it loaded; else the sequence asked, when loaded, else 0. The take-off and the
/// landing have their own sequences, a mount's and a creature's on foot, else the walk or the ready one.
/// </summary>
// orig: Anim_Ready_, Anim_Walk_, Anim_Run_, Anim_TakeOff_, Anim_Landing_ (asets.c); checked against the original
// against the original; tests: fq_cs_specs_replay6 (Replay6Adapters)
public static class AnimationChoices
{
    // the AI flags (+0xC): 0x20000000 held still (no animation), 0x04000000 a mount, 8 dead

    /// <summary>The walk's own sequence (6) and the run's (11).</summary>
    public const int Walk = 6, Run = 11;

    // the variants: a mount carrying a flier, a seated rider, a swimmer, a flier
    private const int MountedReady = 135, DeadReady = 181, SwimReady = 195, FlyReady = 33;
    private const int MountedMove = 31, DeadWalk = 193, DeadRun = 194, SwimWalk = 196, SwimRun = 197, FlyMove = 31;
    private const int TakeOff = 30, MountTakeOff = 130, Landing = 32, MountLanding = 131, LateLanding = 159, LandingReady = 47;

    /// <summary>Whether a sequence number (the whole register) is a ready stance (0, 2, 47, 195, 181, 135, 33): a creature in one may start to walk.</summary>
    // orig: Anim_ISReady_ (asets.c); as the original behaves: eax compared with 0, 2, 0x2F, 0xC3, 0xB5, 0x87, 0x21; tests: WW.FunctionTests Window5Adapters
    public static bool IsReadyStance(int sequence) => sequence is 0 or 2 or LandingReady or SwimReady or DeadReady or MountedReady or FlyReady;

    /// <summary>The sequence of standing ready, asked <paramref name="asked"/>.</summary>
    // orig: Anim_Ready_ (asets.c); as the original behaves
    public static int Ready(Creature c, ModelAnimations? model, int asked) =>
        (c.AiFlags & CreatureFlags.Untargetable) != 0 ? 0 : Variant(c, model, MountedReady, DeadReady, SwimReady, FlyReady) ?? Loaded(model, asked);

    /// <summary>The walk's sequence, asked <paramref name="asked"/> (the callers ask 6).</summary>
    // orig: Anim_Walk_ (asets.c); as the original behaves
    public static int WalkSequence(Creature c, ModelAnimations? model, int asked) =>
        (c.AiFlags & CreatureFlags.Untargetable) != 0 ? Walk : Variant(c, model, MountedMove, DeadWalk, SwimWalk, FlyMove) ?? Loaded(model, asked);

    /// <summary>The run's sequence, asked <paramref name="asked"/> (the callers ask 11).</summary>
    // orig: Anim_Run_ (asets.c); as the original behaves
    public static int RunSequence(Creature c, ModelAnimations? model, int asked) =>
        (c.AiFlags & CreatureFlags.Untargetable) != 0 ? Run : Variant(c, model, MountedMove, DeadRun, SwimRun, FlyMove) ?? Loaded(model, asked);

    /// <summary>The take-off's sequence: a mount's (130) or one on foot's (30) when loaded, else the walk's.</summary>
    // orig: Anim_TakeOff_ (asets.c); as the original behaves (its second argument is not read)
    public static int TakeOffSequence(Creature c, ModelAnimations? model)
    {
        if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
        {
            return 0;
        }
        var own = (c.AiFlags & CreatureFlags.Mount) != 0 ? MountTakeOff : TakeOff;
        return Has(model, own) ? own : WalkSequence(c, model, Walk);
    }

    /// <summary>The landing's sequence: a mount's (131) or one on foot's (32) when loaded, else 159 when loaded, else the ready one asked 47.</summary>
    // orig: Anim_Landing_ (asets.c); as the original behaves (its second argument is not read)
    public static int LandingSequence(Creature c, ModelAnimations? model)
    {
        if ((c.AiFlags & CreatureFlags.Untargetable) != 0)
        {
            return 0;
        }
        var own = (c.AiFlags & CreatureFlags.Mount) != 0 ? MountLanding : Landing;
        return Has(model, own) ? own : Has(model, LateLanding) ? LateLanding : Ready(c, model, LandingReady);
    }

    // the first rules of the three movers: a mount carrying a flier (its +0x270 bit 0x20); a seated rider (+0xC bit 8); else a swimmer with its head under (bit 8), else a flier
    // (bit 0x20); each only when the model has its variant loaded, else the asked one is looked at
    private static int? Variant(Creature c, ModelAnimations? model, int mounted, int dead, int swimming, int flying)
    {
        if ((c.AiFlags & CreatureFlags.Mount) != 0 && (c.Flags & MoveFlags.Hover) != 0 && Has(model, mounted))
        {
            return mounted;
        }
        if ((c.AiFlags & CreatureFlags.Rider) != 0)
        {
            return Has(model, dead) ? dead : null;
        }
        if ((c.Flags & MoveFlags.HeadUnder) != 0)
        {
            return Has(model, swimming) ? swimming : null;
        }
        return (c.Flags & MoveFlags.Hover) != 0 && Has(model, flying) ? flying : null;
    }

    // the asked sequence when loaded, else 0
    private static int Loaded(ModelAnimations? model, int asked) => Has(model, asked) ? asked : 0;

    // orig: ASetLoaded_ (asets.c); C# (ModelAnimations.IsLoaded); inlined by each chooser on the creature's object's model (+4, then +0x68)
    private static bool Has(ModelAnimations? model, int seq) => model?.IsLoaded(seq) ?? false;
}
