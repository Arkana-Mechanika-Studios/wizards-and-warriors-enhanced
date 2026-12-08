using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.PartyMovement;
using WW.Core.Scripts;

namespace WW.Core.Tests;

public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay
    {
        private FightAnimations? _fightAnimations;
        private PartyAnimations? _partyAnimations;
        private ScriptAnimations? _scriptAnimations;

        // the fight and the deeds: each answered by the original's callee, in its order
        IAnimationSets IFightWorldSeams.Animations => _fightAnimations ??= new FightAnimations(this);
        IAnimationSets IFightDeedWorldSeams.Animations => _fightAnimations ??= new FightAnimations(this);

        // the party's steering: the plain walk, run and ready stance; the playing is counted
        IAnimationSets IPartySeams.Animations => _partyAnimations ??= new PartyAnimations(this);

        // the NPCs' scripts: asked of the recorded calls
        IAnimationSets INpcScriptSeams.Animations => _scriptAnimations ??= new ScriptAnimations(this);

        // what a caller does not ask of the animation sets
        private abstract class OracleAnimations : IAnimationSets
        {
            private static NotSupportedException NotAsked(string name) => new($"harness: {name} is not an animation seam of this caller");

            public virtual bool HasAnimation(int mon, int sequence) => throw NotAsked(nameof(HasAnimation));
            public virtual int ReadyAnimation(int mon, int sequence) => throw NotAsked(nameof(ReadyAnimation));
            public virtual int SwingAnimation(int mon, int sequence) => throw NotAsked(nameof(SwingAnimation));
            public virtual int ThrowAnimation(int mon, int sequence) => throw NotAsked(nameof(ThrowAnimation));
            public virtual int BowAnimation(int mon, int sequence) => throw NotAsked(nameof(BowAnimation));
            public virtual int DeathAnimation(int mon, int sequence) => throw NotAsked(nameof(DeathAnimation));
            public virtual int DeadDownAnimation(int mon, int sequence) => throw NotAsked(nameof(DeadDownAnimation));
            public virtual int WoundAnimation(int mon, int sequence) => throw NotAsked(nameof(WoundAnimation));
            public virtual int BlockAnimation(int mon, int sequence) => throw NotAsked(nameof(BlockAnimation));
            public virtual int StealAnimation(int mon, int sequence) => throw NotAsked(nameof(StealAnimation));
            public virtual int UseAnimation(int mon, int sequence) => throw NotAsked(nameof(UseAnimation));
            public virtual int AnimationVariant(int mon, int first, int count) => throw NotAsked(nameof(AnimationVariant));
            public virtual int WalkSequence(int mon) => throw NotAsked(nameof(WalkSequence));
            public virtual int RunSequence(int mon) => throw NotAsked(nameof(RunSequence));
            public virtual int TakeOffSequence(int mon) => throw NotAsked(nameof(TakeOffSequence));
            public virtual int LandingSequence(int mon) => throw NotAsked(nameof(LandingSequence));
            public virtual bool IsReadyStance(int sequence) => throw NotAsked(nameof(IsReadyStance));
            public virtual void PlayAnimation(int mon, int sequence, int next, int third, int fourth) => throw NotAsked(nameof(PlayAnimation));
            public virtual void QueueAnimations(int mon, int second, int third, int fourth, int fifth) => throw NotAsked(nameof(QueueAnimations));
            public virtual void EndWalk(int mon) => throw NotAsked(nameof(EndWalk));
        }

        private sealed class FightAnimations(Replay r) : OracleAnimations
        {
            public override int DeathAnimation(int mon, int sequence) => r.Answer("Anim_Death_", "DeathAnimation", mon, sequence);
            public override int DeadDownAnimation(int mon, int sequence) => r.Answer("Anim_DeadDown_", "DeadDownAnimation", mon, sequence);
            public override int ReadyAnimation(int mon, int sequence) => r.Answer("Anim_Ready_", "ReadyAnimation", mon, sequence);
            public override int SwingAnimation(int mon, int sequence) => r.Answer("Anim_SwordSwing_", "SwingAnimation", mon, sequence);
            public override int ThrowAnimation(int mon, int sequence) => r.Answer("Anim_Throw_", "ThrowAnimation", mon, sequence);
            public override int BowAnimation(int mon, int sequence) => r.Answer("Anim_LBow_", "BowAnimation", mon, sequence);
            public override int AnimationVariant(int mon, int first, int count) => r.Answer("ASetRandom_", "AnimationVariant", mon);
            // ASetLoaded_ takes the creature's object, not its slot
            public override bool HasAnimation(int mon, int sequence) =>
                r.Answer("ASetLoaded_", "HasAnimation", (int)r.AddressOf(r._world.CreatureObjects.GetValueOrDefault(mon)), sequence) != 0;
            public override void PlayAnimation(int mon, int sequence, int next, int third, int fourth) => r.Answer("IntrMonsterAnimSet_", "PlayAnimation", mon, sequence);
            public override int BlockAnimation(int mon, int sequence) => r.Answer("Anim_Block_", "BlockAnimation", mon, sequence);
            public override int WoundAnimation(int mon, int sequence) => r.Answer("Anim_Wound_", "WoundAnimation", mon, sequence);
            public override void EndWalk(int mon) => r.Answer("EndWalk_", "EndWalk", mon);
            public override int StealAnimation(int mon, int sequence) => r.Answer("Anim_Steal_", "StealAnimation", mon, sequence);
            public override int UseAnimation(int mon, int sequence) => r.Answer("Anim_Useitem_", "UseAnimation", mon, sequence);
        }

        private sealed class PartyAnimations(Replay r) : OracleAnimations
        {
            public override int WalkSequence(int host) => AnimationChoices.Walk;
            public override int RunSequence(int host) => AnimationChoices.Run;
            public override int ReadyAnimation(int host, int sequence) => 0;
            public override void PlayAnimation(int host, int sequence, int next, int third, int fourth) => r.Count("party: animation " + sequence);
        }

        private sealed class ScriptAnimations(Replay r) : OracleAnimations
        {
            public override int ReadyAnimation(int slot, int sequence) => r.Ask("Anim_Ready_", "AnimReady", slot);
            public override bool HasAnimation(int slot, int set) => r.Ask("ASetLoaded_", "AnimLoaded") != 0;
            public override void QueueAnimations(int slot, int set, int ready, int fourth, int fifth) => r.Call("NextMonsterAnimSet_", "NextAnimSet", slot, set);
        }
    }
}
