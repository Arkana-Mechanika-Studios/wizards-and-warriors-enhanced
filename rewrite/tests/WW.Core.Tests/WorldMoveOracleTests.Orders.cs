using WW.Core.Physics;
using WW.Core.PartyMovement;

namespace WW.Core.Tests;

/// <summary>
/// The party's orders are C# (<see cref="PartyOrders"/>). Stream version 9 gives three boundaries (orderoracle.c): R_ORDER around
/// <c>ExecutePCOrders_</c>, R_FOLLOW around <c>FollowPCOrders_</c>, R_GIVE around a giver; inside them R_OSEAM records each call outside the orders, in
/// order (a deed, a word spoken, the network told, <c>SetPCOrdersDest_</c>'s world queries with their answers). At each entry the C# takes the original's
/// state (free-running it counts every field that differs from its own as an outside write); at each exit the order, the walk goal, its distance and the AI
/// flags are compared bit for bit.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordOrder = 32, RecordOrderExit = 33, RecordFollow = 34, RecordFollowExit = 35, RecordGive = 36, RecordGiveExit = 37, RecordOrderSeam = 38;

    /// <summary>The seams of R_OSEAM (orderoracle.c's enum oseam).</summary>
    private enum OrderSeam : byte { Deed = 1, Talk, Told, Area, Open, Adjust, CameraHit, Attach }

    /// <summary>One member's <c>gPCOrders</c> record (20 bytes).</summary>
    private readonly record struct OrderRecord(short Type, byte Spoke, byte Item, uint Target, Vec3 Place)
    {
        public static OrderRecord Read(Stream s) => new(s.S16(), s.U8(), s.U8(), s.U32(), s.V());
    }

    /// <summary>An order's target as orderoracle.c's put_target writes it.</summary>
    private sealed record OrderTarget(int Kind, MemberRecord? Creature, int CreatureFlags, float Radius, byte Kind2, uint Address, Vec3 Position, float Lift, uint Tag, int PropNumber, PropKind? Prop)
    {
        public static OrderTarget Read(Stream s)
        {
            var kind = s.U8();
            if (kind == 1)
            {
                var m = MemberRecord.Read(s);
                return new OrderTarget(1, m, s.S32(), s.F32(), s.U8(), 0, default, 0f, 0, 0, null);
            }
            if (kind == 2)
            {
                var address = s.U32();
                var position = s.V();
                var lift = s.F32();
                var radius = s.F32();
                var tag = s.U32();
                var number = s.S32();
                var hasProp = s.U8() != 0;
                var prop = new PropKind(s.U8(), s.U8(), s.U32());
                return new OrderTarget(2, null, 0, radius, 0, address, position, lift, tag, number, hasProp ? prop : null);
            }
            return new OrderTarget(0, null, 0, 0f, 0, 0, default, 0f, 0, 0, null);
        }
    }

    /// <summary>What an order's boundary reads besides the order (orderoracle.c's put_entry).</summary>
    private sealed record OrderEntry(OrderFacts Facts, int LatchProp, (int Slot, int Item)[] Items, uint SpecialTag, MemberRecord Member, int MemberFlags, float Radius, Vec3 WalkGoal, int WalkDistance, OrderTarget Target)
    {
        public static OrderEntry Read(Stream s)
        {
            var owned = s.U8() != 0;
            var spoke = s.S32();
            var readyMode = s.S32();
            var readyData = s.S32();
            var follows = s.U8() != 0;
            var latch = s.S32();
            (int, int)[] items = [(s.S32(), s.S32()), (s.S32(), s.S32())];
            var special = s.U32();
            var member = MemberRecord.Read(s);
            var flags = s.S32();
            var radius = s.F32();
            var goal = s.V();
            var distance = s.S32();
            return new OrderEntry(new OrderFacts(owned, spoke, readyMode, readyData, follows), latch, items, special, member, flags, radius, goal, distance, OrderTarget.Read(s));
        }
    }

    private sealed partial class Replay : IOrderSeams
    {
        private PartyOrders? _orders;
        private OrderEntry? _orderEntry;

        private PartyOrders Orders => _orders ??= new PartyOrders(_world, _motion, this);

        /// <summary>One boundary of the orders: R_ORDER, R_FOLLOW or R_GIVE, with its calls outside and its exit.</summary>
        private void OrderCall()
        {
            var kind = _in.U8();
            var built = _in.U8() != 0;
            var frame = _in.U32();
            var member = _in.S32();
            var order = OrderRecord.Read(_in);
            var entry = kind != RecordOrder || order.Type != 0 ? OrderEntry.Read(_in) : null;
            var give = kind == RecordGive ? (Giver: _in.U8(), Target: _in.U32(), Place: _in.V()) : default;
            var exitKind = kind == RecordOrder ? RecordOrderExit : kind == RecordFollow ? RecordFollowExit : RecordGiveExit;
            var afterEntry = _in.At;
            if (built && _free)
            {
                // a built state runs per call only: free-running passes over it
                SkipOrderSeams();
                ReadOrderExit(exitKind);
                return;
            }
            var name = kind == RecordOrder ? "execute" : kind == RecordFollow ? "follow" : "give";
            var tag = $"frame {frame} orders {name} member {member}{(built ? " (built)" : "")}";
            var ok = true;
            try
            {
                _orderSeamsSeen.Clear();
                TakeOrder(member, order);
                _orderEntry = entry;
                if (entry is not null)
                {
                    TakeOrderEntry(member, entry);
                }
                Count($"orders: {name}{(built ? " (built)" : "")}" + (order.Type == 0 && kind != RecordGive ? ", no order" : $", type {(OrderType)order.Type}"));
                switch (kind)
                {
                    case RecordOrder:
                        Orders.Execute(member, entry?.Facts ?? new OrderFacts(true, 0, 0, 0, true));
                        break;
                    case RecordFollow:
                        Orders.Follow(member, entry!.Facts);
                        break;
                    default:
                        Give(member, give.Giver, give.Target, give.Place);
                        break;
                }
                if (_in.Peek != exitKind)
                {
                    throw new Mismatch("the original called something the C# did not: record " + _in.Peek + (_in.Peek == RecordOrderSeam ? " seam " + (OrderSeam)_in.Raw(_in.At + 1) : "")
                        + $" (type {(OrderType)order.Type}, target {order.Target:X8}, target kind {entry?.Target.Kind}; the C# called: {string.Join(", ", _orderSeamsSeen)}; the original: {OriginalSeams(afterEntry)})");
                }
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException)
            {
                ok = false;
                PartyMismatch(frame, "orders " + name, e);
                _in.At = afterEntry;
                SkipOrderSeams();
            }
            _orderEntry = null;
            var after = ReadOrderExit(exitKind);
            if (ok && entry is null)
            {
                // no order: ExecutePCOrders_ returned at once; the walk goal and the flags are the walk's and the AI's
                ok &= SameI(after.Order.Type, _motion.OrderType[member], "gPCOrders type", tag) & SameI(after.Order.Spoke, _motion.OrderSpoke[member], "gPCOrders spoke", tag);
            }
            else if (ok)
            {
                var c = _world.CreatureObjects[member].Creature!;
                ok &= SameI(after.Order.Type, _motion.OrderType[member], "gPCOrders type", tag) & SameI(after.Order.Spoke, _motion.OrderSpoke[member], "gPCOrders spoke", tag)
                    & SameI(after.Order.Target, _motion.OrderTarget[member], "gPCOrders target", tag) & SameV(after.Order.Place, _motion.OrderPlace[member], "gPCOrders dest", tag)
                    & SameV(after.Goal, c.WalkGoal, "walk goal", tag) & SameI(after.Distance, c.WalkDistance, "walk distance", tag) & SameI(after.Flags, c.AiFlags, "flags", tag);
            }
            PartyOutcome(frame, ok, built);
            if (!ok || built)
            {
                // a difference, or a built state the original put back: the C# takes the original's order again (per call the next entry does it anyway)
                TakeOrder(member, after.Order);
                if (_world.CreatureObjects.TryGetValue(member, out var o) && o.Creature is { } c)
                {
                    (c.WalkGoal, c.WalkDistance, c.AiFlags) = (after.Goal, after.Distance, after.Flags);
                }
            }
        }

        /// <summary>A debugging aid: the seams the original called in this boundary, with the interiors' answers.</summary>
        private string OriginalSeams(int from)
        {
            var at = _in.At;
            _in.At = from;
            var list = new List<string>();
            while (_in.Peek == RecordOrderSeam)
            {
                var where = _in.At;
                var (seam, body) = ReadOrderSeam();
                list.Add($"@{where} " + seam + (seam == OrderSeam.Area ? " " + BitConverter.ToInt32(body, 12) : seam == OrderSeam.Open ? " " + BitConverter.ToInt32(body, 0) : ""));
            }
            list.Add($"then record {_in.Peek} @{_in.At}");
            _in.At = at;
            return string.Join(", ", list);
        }

        private void SkipOrderSeams()
        {
            while (_in.Peek == RecordOrderSeam)
            {
                ReadOrderSeam();
            }
        }

        private (OrderRecord Order, Vec3 Goal, int Distance, int Flags) ReadOrderExit(byte exitKind)
        {
            if (_in.Peek != exitKind)
            {
                throw new InvalidDataException($"harness: an order boundary without its exit at {_in.At} (record {_in.Peek})");
            }
            _in.U8();
            return (OrderRecord.Read(_in), _in.V(), _in.S32(), _in.S32());
        }

        private void TakeOrder(int member, OrderRecord r)
        {
            _motion.OrderType[member] = InI(_motion.OrderType[member], r.Type, "gPCOrders type");
            _motion.OrderSpoke[member] = InI(_motion.OrderSpoke[member], r.Spoke, "gPCOrders spoke");
            _motion.OrderItem[member] = InI(_motion.OrderItem[member], r.Item, "gPCOrders item");
            _motion.OrderTarget[member] = InI(_motion.OrderTarget[member], r.Target, "gPCOrders target");
            _motion.OrderPlace[member] = In(_motion.OrderPlace[member], r.Place, "gPCOrders dest");
        }

        private void TakeOrderEntry(int member, OrderEntry e)
        {
            var o = TakeMember(e.Member, "ordered");
            var c = o.Creature!;
            c.AiFlags = InI(c.AiFlags, e.MemberFlags, "ordered flags");
            o.ModelRadius = e.Radius;
            c.WalkGoal = In(c.WalkGoal, e.WalkGoal, "ordered walk goal");
            c.WalkDistance = InI(c.WalkDistance, e.WalkDistance, "ordered walk distance");
            _motion.LatchedProp[member] = e.LatchProp;
            var target = e.Target;
            var slot = (int)(_motion.OrderTarget[member] & 0xFFFF);
            if (target.Kind == 1)
            {
                var t = TakeMember(target.Creature!, "order target");
                t.Creature!.AiFlags = target.CreatureFlags;
                t.ModelRadius = target.Radius;
                if (t.Creature.Type is { } type)
                {
                    t.Creature.Type = type with { KindFlags2 = target.Kind2 };
                }
            }
            else if (target.Kind == 2)
            {
                var thing = Mine(target.Address);
                _world.TerrainObjects[slot] = thing;
                thing.Position = In(thing.Position, target.Position, "order target position");
                thing.ModelLift = target.Lift;
                thing.ModelRadius = target.Radius;
                thing.ObjectTag = target.Tag;
            }
            else if ((_motion.OrderTarget[member] & 0x20000000) == 0)
            {
                // nothing in the slot: the original read a null pointer there
                _world.TerrainObjects.Remove(slot);
            }
        }

        private void Give(int member, byte giver, uint target, Vec3 place)
        {
            switch (giver)
            {
                case 1: Orders.GiveTake(member, target); break;
                case 2 or 3 or 10 or 11: Orders.GiveUse(member, (OrderType)giver, target); break;
                case 5: Orders.GiveMount(member, target); break;
                case 6: Orders.GiveLatchProp(member, target); break;
                case 8: Orders.GiveLatchBody(member, target); break;
                case 9: Orders.GiveMove(member, target, place); break;
                default: throw new Mismatch("harness: a giver the test does not know: " + giver);
            }
        }

        // ---- the seams: compare what the C# passes, answer from the recording ----

        private (OrderSeam Seam, byte[] Body) ReadOrderSeam()
        {
            _in.U8();
            var seam = (OrderSeam)_in.U8();
            var size = seam switch
            {
                OrderSeam.Deed => 16, OrderSeam.Talk => 8, OrderSeam.Told => 4, OrderSeam.Area => 16, OrderSeam.Open => 4,
                OrderSeam.Adjust => 28, OrderSeam.CameraHit => 36, OrderSeam.Attach => 12,
                _ => throw new InvalidDataException("harness: an order seam the test does not know at " + _in.At),
            };
            return (seam, _in.Bytes(size));
        }

        private readonly List<string> _orderSeamsSeen = [];

        private byte[] NextOrderSeam(OrderSeam seam, string name)
        {
            Count("orders seam " + name);
            _orderSeamsSeen.Add(name);
            if (_in.Peek != RecordOrderSeam || (OrderSeam)_in.Raw(_in.At + 1) != seam)
            {
                throw new Mismatch($"the C# called {name} where the original has record {_in.Peek}" + (_in.Peek == RecordOrderSeam ? " seam " + (OrderSeam)_in.Raw(_in.At + 1) : ""));
            }
            return ReadOrderSeam().Body;
        }

        private static Vec3 V(byte[] b, int at) => new(BitConverter.ToSingle(b, at), BitConverter.ToSingle(b, at + 4), BitConverter.ToSingle(b, at + 8));

        private void SameArg(Vec3 theirs, Vec3 mine, string name)
        {
            if (Bits(theirs) != Bits(mine))
            {
                throw new Mismatch($"{name}: original {theirs}, C# {mine}");
            }
        }

        private OrderEntry Entry => _orderEntry ?? throw new Mismatch("harness: an order seam asked outside a whole entry");

        int IOrderSeams.ItemInSlot(int member, int slot)
        {
            foreach (var (s, item) in Entry.Items)
            {
                if (s == slot)
                {
                    return item;
                }
            }
            throw new Mismatch($"harness: the C# asked for pack slot {slot}, the record has {Entry.Items[0].Slot} and {Entry.Items[1].Slot}");
        }

        (int Number, PropKind? Kind) IOrderSeams.Prop(int slot)
        {
            var t = Entry.Target;
            return t.Kind == 2 && (t.Tag & 0xFFFF) == slot ? (t.PropNumber, t.Prop) : throw new Mismatch($"harness: the C# asked for the prop of slot {slot}, not the order's target");
        }

        uint IOrderSeams.SpecialSwitchTag()
        {
            Count("orders: the special switch's tag asked");
            return Entry.SpecialTag;
        }

        void IOrderSeams.Do(OrderDeed deed, int member, uint target, int extra)
        {
            var b = NextOrderSeam(OrderSeam.Deed, "deed");
            ArgInt((int)deed, BitConverter.ToInt32(b, 0), "deed");
            ArgInt(member, BitConverter.ToInt32(b, 4), "deed member");
            ArgInt(target, BitConverter.ToUInt32(b, 8), "deed target");
            // only the deeds with a third argument pass one in ebx
            if (deed is OrderDeed.TakeItem or OrderDeed.GiveItem)
            {
                ArgInt(extra, BitConverter.ToInt32(b, 12), "deed extra");
            }
            Count("orders: deed " + deed);
        }

        void IOrderSeams.Talk(int member, int message)
        {
            var b = NextOrderSeam(OrderSeam.Talk, "talk");
            ArgInt(member, BitConverter.ToInt32(b, 0), "talk member");
            ArgInt(message, BitConverter.ToInt32(b, 4), "talk message");
            Count("orders: talk " + message);
            // stream version 20: what the speech wrote (the member's line in the NPCs' message queue) follows it
            while (_in.Peek == RecordCWrite)
            {
                CWrite();
            }
        }

        void IOrderSeams.OrdersTold(int member)
        {
            var b = NextOrderSeam(OrderSeam.Told, "told");
            ArgInt(member, BitConverter.ToInt32(b, 0), "told member");
        }

        ILevelAreas IOrderSeams.Areas => new LevelAreasAnswers(OrderAreaAt);

        // the aim's interior, as the order's recording has it
        private int OrderAreaAt(Vec3 point)
        {
            var b = NextOrderSeam(OrderSeam.Area, "aim: interior");
            SameArg(V(b, 0), point, "aim: interior point");
            var theirs = BitConverter.ToInt32(b, 12);
            Count(theirs == -1 ? "orders: aim outdoors" : "orders: aim in an interior");
            return theirs;
        }

        bool IOrderSeams.IsOpen(int area, Vec3 point)
        {
            var open = BitConverter.ToInt32(NextOrderSeam(OrderSeam.Open, "aim: open point"), 0) != 0;
            Count(open ? "orders: aim at an open point" : "orders: aim at a closed point");
            return open;
        }

        IGround IOrderSeams.Ground => new GroundAnswers(OrderFloor);

        private Vec3 OrderFloor(Vec3 point, float height)
        {
            var b = NextOrderSeam(OrderSeam.Adjust, "aim: floor");
            SameArg(V(b, 0), point, "aim: floor point");
            Arg2(BitConverter.ToSingle(b, 12), height, "aim: floor height");
            return V(b, 16);
        }

        Vec3 IOrderSeams.CameraHit(Vec3 from, Vec3 to)
        {
            var b = NextOrderSeam(OrderSeam.CameraHit, "aim: camera line");
            SameArg(V(b, 0), from, "aim: camera line from");
            SameArg(V(b, 12), to, "aim: camera line to");
            // the C# answers; the record only checks it
            SeamLine(from, ref to);
            SameArg(V(b, 24), to, "aim: camera line end");
            Count("orders: straight line (C#)");
            return to;
        }

        Vec3? IOrderSeams.AttachPoint(WorldObject creature)
        {
            if (_in.Peek != RecordOrderSeam || (OrderSeam)_in.Raw(_in.At + 1) != OrderSeam.Attach)
            {
                Count("orders: aim at a rideable creature without an attach point");
                return null;
            }
            return V(NextOrderSeam(OrderSeam.Attach, "aim: attach point"), 0);
        }

        private void Arg2(float theirs, float mine, string name)
        {
            if (!SameBits(theirs, mine))
            {
                throw new Mismatch($"{name}: original {theirs}, C# {mine}");
            }
        }
    }
}
