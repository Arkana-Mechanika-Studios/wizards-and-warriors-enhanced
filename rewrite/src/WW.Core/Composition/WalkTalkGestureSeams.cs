using WW.Core.Creatures;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>The walk's answers to the talking gestures: the creatures' animation sets and the NPCs' pose (NpcActs).</summary>
// new: the composition of ITalkGestureSeams over the walk
public sealed class WalkTalkGestureSeams(IAnimationSets animations, Func<NpcActs?> acts) : ITalkGestureSeams
{
    /// <inheritdoc/>
    public IAnimationSets Animations => animations;

    /// <inheritdoc/>
    // orig: GetNPCModeAnim_ (npc.c); C# (NpcActs.PoseAnimation); without the NPCs' talk, the ready set
    public int PoseAnimation(int mon) => acts() is { } a ? a.PoseAnimation(mon) : animations.ReadyAnimation(mon, 0);
}
