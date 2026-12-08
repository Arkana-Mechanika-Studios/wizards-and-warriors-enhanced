using WW.Core.Creatures;
using WW.Core.Walking;

namespace WW.Core.Tests;

/// <summary>
/// A party member's turn is C#. The stream's R_PTURN opens it like R_MTURN; R_MSEAM names each call to code not ported, with what it wrote. In a built state (D6PLAT_TURNORACLE_BUILT) the chains the C#
/// runs in play are jumped over with chosen answers and the rest of the turn is compared field by field.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private sealed partial class Replay : IMemberTurnSeams
    {
        private PartyMemberTurn? _member;
        private PartyMemberTurn Member => _member ??= new PartyMemberTurn(_table, _world, _motion, Decisions, Turn, _walkRandom, this);
        private bool _builtMemberNow;
        private NpcTimers? _timers;
        private NpcTimers Timers => _timers ??= new NpcTimers(_table, _world);

        private void Expect(byte record, string name)
        {
            while (_in.Peek == RecordCWrite)
            {
                CWrite();
            }
            if (_in.Peek != record)
            {
                throw new Mismatch($"member's turn order: the C# called {name}, the original has record {_in.Peek}" + (_in.Peek == RecordMSeam ? " seam " + (MS)_in.Raw(_in.At + 1) : ""));
            }
        }

        // the deeds are C# (FightTurnSeams with FightDeeds), outside a built state
        void IMemberTurnSeams.ReQuiver(int member)
        {
            if (!_builtMemberNow)
            {
                Wired(() => FightTurn.ReQuiver(member));
                return;
            }
            MSeam(MS.ReQuiver, "PCReQuiver_");
        }
        void IMemberWorldSeams.CharacterUpkeep(int member) => MSeam(MS.Upkeep, "the character sheet's block");
        void IMemberWorldSeams.LatchTold(int member) => MSeam(MS.Latch, "NetMsg_PCLATCH_");

        bool IMemberWorldSeams.March(int member)
        {
            if (_builtMemberNow)
            {
                MSeam(MS.BuiltMarch, "the marching block (built)");
                return false;
            }
            Expect(RecordMarch, "the marching block");
            MarchCall();
            return _marched;
        }

        void IMemberWorldSeams.ExecuteOrders(int member)
        {
            if (_builtMemberNow)
            {
                MSeam(MS.BuiltOrders, "ExecutePCOrders_ (built)");
                return;
            }
            Expect(RecordOrder, "ExecutePCOrders_");
            OrderCall();
        }

        void IMemberWorldSeams.FollowOrders(int member)
        {
            if (_builtMemberNow)
            {
                MSeam(MS.BuiltFollow, "FollowPCOrders_ (built)");
                return;
            }
            Expect(RecordFollow, "FollowPCOrders_");
            OrderCall();
        }

        WalkMove? IMemberWorldSeams.WalkOrdered(int member, int sub, bool headChanged)
        {
            if (_builtMemberNow)
            {
                MSeam(MS.BuiltWalk, "the order walk (built)");
                return null;
            }
            _turnSub = sub;
            Expect(RecordWalk, "the order walk");
            WalkCall();
            return _walkRequest;
        }

        int IMemberWorldSeams.MoveOrdered(WalkMove move) => ((ICreatureTurnSeams)this).Move(move).WallHit;

        void IMemberTurnSeams.Hurt(int member, int amount, int sound)
        {
            if (!_builtMemberNow)
            {
                Wired(() => FightTurn.Hurt(member, amount, sound));
                return;
            }
            var (a, b, _) = MSeam(MS.Hurt, "DamageMonster_");
            MArg(member, a, "damage member");
            MArg(amount, b, "damage amount");
        }

        int IMemberWorldSeams.PlayerIndex(int member) => MSeam(MS.PlayerIndex, "PlayerIndex_").Result;
        bool IMemberWorldSeams.ActionInvalid(int member) => MSeam(MS.Invalid, "InvalidAction_").Result != 0;

        void IMemberTurnSeams.Use(int member, int target)
        {
            if (!_builtMemberNow)
            {
                Wired(() => FightTurn.Use(member, target));
                return;
            }
            var (a, b, _) = MSeam(MS.Use, "OpUse_");
            MArg(member, a, "use member");
            MArg(target, b, "use target");
        }

        void IMemberTurnSeams.Bite(int member, int target)
        {
            if (!_builtMemberNow)
            {
                Wired(() => FightTurn.Bite(member, target));
                return;
            }
            var (a, b, _) = MSeam(MS.Bite, "OpBite_");
            MArg(member, a, "bite member");
            MArg(target, b, "bite target");
        }

        void IMemberTurnSeams.Hide(int member)
        {
            if (!_builtMemberNow)
            {
                Wired(() => FightTurn.Hide(member));
                return;
            }
            MSeam(MS.Hide, "OpHide_");
        }

        void IMemberTurnSeams.SpecialDeed(int member, int target, int argument)
        {
            if (!_builtMemberNow)
            {
                Wired(() => FightTurn.SpecialDeed(member, target, argument));
                return;
            }
            var (a, b, _) = MSeam(MS.Special, "OpSpecOp_");
            MArg(member, a, "special deed member");
            MArg(target, b, "special deed target");
        }

        void IMemberWorldSeams.DeedTold(int member, DeedAck ack) => MSeam(ack switch
        {
            DeedAck.Spell => MS.AckSpell,
            DeedAck.Use => MS.AckUse,
            DeedAck.Steal => MS.AckSteal,
            _ => MS.AckFight,
        }, "the deed's acknowledgement");

        void IMemberWorldSeams.ReadyIdle(int member) => MSeam(MS.ReadyIdle, "the ready idle");

        void IMemberWorldSeams.DragProp(int member, int prop)
        {
            var (a, b, _) = MSeam(MS.Drag, "DragLatchedProp_");
            MArg(member, a, "drag member");
            MArg(prop, b, "drag prop");
        }

        void IMemberWorldSeams.OrdersCleared(int member) => Count("member: an order cleared (seam, the network)");
        void IMemberWorldSeams.NpcsNotice(int member) => MSeam(MS.NpcNotice, "NpcRadiusMove_");
        void IMemberWorldSeams.HoldTrigger(int member) => MSeam(MS.Hold, "CheckHoldTrigger_");
    }
}
