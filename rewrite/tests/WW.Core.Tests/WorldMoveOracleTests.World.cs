using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Tests;

// The world around a move (stateful-chain.md, second round): the journal physworld.c writes (grid cells and objects around each outermost world_move_, when
// they changed) kept as "theirs", and the C#'s own world ("mine"): the objects and the grid the ported object test and push code read and write.
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordCell = 12, RecordObject = 13, RecordParty = 14, RecordMember = 17;
    private const int MemberRecordSize = 12;
    private const int ObjectRecordSize = 120, ObjectRecordSizeV6 = 272;

    /// <summary>The original's world as the journal tells it, with what changed since it was last taken.</summary>
    private sealed partial class Journal
    {
        public readonly Dictionary<uint, byte[]> Objects = [];
        public readonly Dictionary<(int X, int Z), uint[]> Cells = [];
        /// <summary>When each cell was last written: a cell written long ago can still list an object that has moved to a cell written since.</summary>
        public readonly Dictionary<(int X, int Z), long> CellWritten = [];
        private long _writes;
        public uint[] Party = new uint[8];
        /// <summary>The party members' climbing fields as R_MEMBER last gave them (stream version 4), by slot; null until given.</summary>
        public byte[]?[] Members = new byte[]?[Characters.Party.Size];
        /// <summary>Objects changed since the last <see cref="Take"/>, with the record they had before (null: first seen).</summary>
        public readonly Dictionary<uint, byte[]?> ChangedObjects = [];
        public readonly HashSet<(int X, int Z)> ChangedCells = [];
        /// <summary>Cells the journal gave for the first time since the last <see cref="Take"/>: the C# cannot have known them.</summary>
        public readonly HashSet<(int X, int Z)> NewCells = [];

        public void Read(Stream s, byte kind)
        {
            switch (kind)
            {
                case RecordCell:
                {
                    var x = s.S32();
                    var z = s.S32();
                    var list = new uint[s.S32()];
                    for (var i = 0; i < list.Length; i++)
                    {
                        list[i] = s.U32();
                    }
                    BeforeCell((x, z));
                    if (!Cells.ContainsKey((x, z)))
                    {
                        NewCells.Add((x, z));
                    }
                    Cells[(x, z)] = list;
                    CellWritten[(x, z)] = ++_writes;
                    ChangedCells.Add((x, z));
                    break;
                }
                case RecordTileList or RecordLeafList:
                    ReadList(s, kind == RecordLeafList);
                    break;
                case RecordObject:
                {
                    var address = s.U32();
                    var record = s.Bytes(s.Version >= 7 ? ObjectRecordSizeV7 : s.Version >= 6 ? ObjectRecordSizeV6 : ObjectRecordSize);
                    BeforeObject(address);
                    if (!ChangedObjects.ContainsKey(address))
                    {
                        ChangedObjects[address] = Objects.GetValueOrDefault(address);
                    }
                    Objects[address] = record;
                    break;
                }
                case RecordParty:
                    for (var i = 0; i < 8; i++)
                    {
                        Party[i] = s.U32();
                    }
                    break;
                case RecordMember:
                {
                    var slot = s.S32();
                    Members[slot] = s.Bytes(MemberRecordSize);
                    break;
                }
            }
        }

        public void Take()
        {
            ChangedObjects.Clear();
            ChangedCells.Clear();
            NewCells.Clear();
        }
    }

    /// <summary>The named fields of a journal record.</summary>
    private readonly struct ObjectRecord(byte[] r)
    {
        public byte[] Bytes => r;
        private float F(int at) => BitConverter.ToSingle(r, at);

        private Vec3 V(int at) => new(F(at), F(at + 4), F(at + 8));

        public Vec3 Position => V(0);
        public Vec3 CollisionBase => V(12);
        public uint Tag => BitConverter.ToUInt32(r, 24);
        public byte Flags => r[28];
        public PhysicsState State => (PhysicsState)r[29];
        public short TileX => BitConverter.ToInt16(r, 30);
        public float FallTime => F(32);
        public float Lift => F(36);
        public float Radius => F(40);
        public bool Turning => r[44] != 0;
        public float PropMass => F(45);
        public uint PushNext => BitConverter.ToUInt32(r, 49);
        public uint TerrainObject => BitConverter.ToUInt32(r, 53);
        public bool IsCreature => (Tag & 0x20000000) != 0;
        public uint CreatureObject => BitConverter.ToUInt32(r, 57);
        public short InUse => BitConverter.ToInt16(r, 61);
        public int AiFlags => BitConverter.ToInt32(r, 63);
        public Vec3 CreaturePosition => V(67);
        public float Height => F(79);
        public short Death => BitConverter.ToInt16(r, 83);
        public short Riding => BitConverter.ToInt16(r, 85);
        public short Mount => BitConverter.ToInt16(r, 87);
        public short TemplateMass => BitConverter.ToInt16(r, 89);
        public byte Group => r[91];
        public short MemberMass => BitConverter.ToInt16(r, 92);
        public uint GridPrevious => BitConverter.ToUInt32(r, 100);
        public uint GridNext => BitConverter.ToUInt32(r, 104);
        // version 6
        public float Heading => F(108);
        public byte Flags108 => r[112];
        public uint TurnModel => BitConverter.ToUInt32(r, 113);
        public uint TurnFlags => BitConverter.ToUInt32(r, 117);
        public float Heave => F(121);
        public float Roll => F(125);
        public float Pitch => F(129);
        public float TurnWish => F(133);
        public int TurnDirection => BitConverter.ToInt32(r, 137);
        public bool HasBodies => r[253] != 0;
        public float CreatureAngle => F(254);
        public Vec3 Facing => V(258);
        public byte[] TurningBytes => r[TurningRecordStart..TurningRecordEnd];

        /// <summary>One of the four motion profiles (28 bytes each from +141), into a body.</summary>
        public void TakeBody(int b, PhysicsBody body)
        {
            var at = 141 + 28 * b;
            (body.From, body.To, body.Distance, body.Acceleration, body.Time, body.Direction, body.Speed) = (F(at), F(at + 4), F(at + 8), F(at + 12), F(at + 16), F(at + 20), F(at + 24));
        }
    }

    private sealed partial class Replay
    {
        private readonly Journal _journal = new();
        private readonly ObjectWorld _world = new();
        private Pusher? _pusherField;

        private ObjectGrid _grid => _world.Grid;

        private Pusher Pusher => _pusherField ??= new Pusher(_world, this);
        private readonly Dictionary<WorldObject, uint> _addressOf = [];
        private ObjectCollider? _colliderField;

        private ObjectCollider Collider => _colliderField ??= new ObjectCollider(_grid, () => _levels.Terrain);

        /// <summary>The C#'s object for an address, made from the journal when first needed.</summary>
        // a built copy of a creature (another object with the same tag) must not take the slot of the table's own object
        private bool TableNames(int slot, uint address)
        {
            if (_fieldObjectRef < 0)
            {
                _fieldObjectRef = Array.FindIndex(SlotFields, f => f.Name == "Ref.Object");
            }
            var known = _orig[slot][_fieldObjectRef];
            return known == 0 || known == address;
        }

        private WorldObject Mine(uint address)
        {
            if (_own.TryGetValue(address, out var o))
            {
                return o;
            }
            o = new WorldObject();
            _own[address] = o;
            _addressOf[o] = address;
            if (_journal.Objects.TryGetValue(address, out var record))
            {
                Take(o, new ObjectRecord(record), null);
            }
            return o;
        }

        /// <summary>Puts the original's fields into the C#'s object: all of them, or only those that changed from <paramref name="was"/> (outside writes).</summary>
        private void Take(WorldObject o, ObjectRecord now, ObjectRecord? was)
        {
            bool Changed<T>(Func<ObjectRecord, T> field) => was is not { } w || !EqualityComparer<T>.Default.Equals(field(w), field(now));
            if (Changed(r => Bits(r.Position))) { o.Position = now.Position; }
            if (Changed(r => Bits(r.CollisionBase))) { o.CollisionBase = now.CollisionBase; }
            if (Changed(r => r.Tag)) { o.ObjectTag = now.Tag; }
            if (Changed(r => r.Flags)) { o.ObjectFlags = now.Flags; }
            if (Changed(r => r.State)) { o.State = now.State; }
            if (Changed(r => r.TileX)) { o.TileX = now.TileX; }
            if (Changed(r => Bits(r.FallTime))) { o.FallTime = now.FallTime; }
            o.ModelLift = now.Lift;
            o.ModelRadius = now.Radius;
            TakeTurning(o, now, was);
            if (_in.Version >= 7)
            {
                TakeRegistryChanged(o, now, was);
            }
            o.PropMass = now.PropMass;
            if (Changed(r => (r.GridPrevious, r.GridNext)))
            {
                o.GridPrevious = now.GridPrevious == 0 ? null : Mine(now.GridPrevious);
                o.GridNext = now.GridNext == 0 ? null : Mine(now.GridNext);
            }
            var slot = (int)(now.Tag & 0xFFFF);
            if (!now.IsCreature)
            {
                o.Creature = null;
                if (now.TerrainObject != 0)
                {
                    _world.TerrainObjects[slot] = Mine(now.TerrainObject);
                }
                return;
            }
            if (now.CreatureObject != 0 && (!_free || TableNames(slot, now.CreatureObject)))
            {
                _world.CreatureObjects[slot] = Mine(now.CreatureObject);
            }
            var c = o.Creature ??= CreatureFor(o, slot);
            c.TemplateMass = now.TemplateMass;   // content of the type and the party record, not the table's to track
            c.MemberMass = now.MemberMass;
            if (_free)
            {
                // free-running the creature's fields are the table's: only what a seam wrote comes from the recording; the member's heading is still written by MonsterUpdatePC_ between two looks at the table, and a neighbour's check reads it there
                if (_in.Version >= 6)
                {
                    c.Angle = now.CreatureAngle;
                    c.Facing = now.Facing;
                }
                return;
            }
            c.Position = now.CreaturePosition;
            c.Height = now.Height;
            c.InUse = now.InUse;
            c.AiFlags = now.AiFlags;
            c.DeathState = now.Death;
            c.Riding = now.Riding;
            c.Mount = now.Mount;
            c.Group = now.Group;
            if (_in.Version >= 6)
            {
                c.Angle = now.CreatureAngle;
                c.Facing = now.Facing;
            }
        }

        /// <summary>The cell the hook files a point under, or null: as physworld.c's cell_of, which leaves out negative values and the grid's outside.</summary>
        private static (int X, int Z)? HookCell(Vec3 p)
        {
            static int Cell(float f) => f < 0f ? -1 : float.IsNaN(f) || f >= ObjectGrid.Size * 8192f ? -1 : (int)(Math.Truncate(f) / 8192);
            var x = Cell(p.X);
            var z = Cell(p.Z);
            return x < 0 || z < 0 ? null : (x, z);
        }

        private static IEnumerable<(int X, int Z)> Region(params Vec3[] centres)
        {
            var seen = new HashSet<(int, int)>();
            foreach (var p in centres)
            {
                if (HookCell(p) is not var (cx, cz))
                {
                    continue;
                }
                for (var x = cx - 2; x <= cx + 2; x++)
                {
                    for (var z = cz - 2; z <= cz + 2; z++)
                    {
                        if (x >= 0 && z >= 0 && x < ObjectGrid.Size && z < ObjectGrid.Size && seen.Add((x, z)))
                        {
                            yield return (x, z);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Before an outermost move. Per call: the C#'s world around it is set to the original's. Free-running: only what code outside the chain changed since the last
        /// move is taken: field by field for objects, whole lists for cells.
        /// </summary>
        private void WorldBefore(Vec3 old, Vec3 collisionBase, Vec3 wanted)
        {
            if (!_free || !_worldStarted)
            {
                // oldest first, so that an object ends in the cell that last listed it
                foreach (var cell in (_free ? _journal.Cells.Keys : Region(old, collisionBase, wanted)).OrderBy(c => _journal.CellWritten.GetValueOrDefault(c)).ToList())
                {
                    TakeCell(cell);
                    foreach (var a in _journal.Cells.GetValueOrDefault(cell) ?? [])
                    {
                        Take(Mine(a), new ObjectRecord(_journal.Objects[a]), null);
                    }
                }
                foreach (var (a, _) in _journal.ChangedObjects)
                {
                    Take(Mine(a), new ObjectRecord(_journal.Objects[a]), null);
                }
                _worldStarted = true;
            }
            else
            {
                foreach (var (a, was) in _journal.ChangedObjects)
                {
                    Take(Mine(a), new ObjectRecord(_journal.Objects[a]), was is null ? null : new ObjectRecord(was));
                    Outside(was is null ? "world: object first seen" : "world: object");
                }
                foreach (var cell in _journal.ChangedCells.OrderBy(c => _journal.CellWritten.GetValueOrDefault(c)))
                {
                    TakeCell(cell);
                    Outside("world: grid cell");
                }
            }
            ListsBefore();
            _world.Party.Clear();
            for (var i = 0; i < _journal.Party[0] && i < 6; i++)
            {
                _world.Party.Add((int)_journal.Party[1 + i]);
            }
            _world.Latched = _journal.Party[7] == 0 ? null : Mine(_journal.Party[7]);
            _journal.Take();
        }

        private bool _worldStarted;

        /// <summary>The push list as the original has it: from its head through the links the journal records.</summary>
        private void SetPushList(uint head)
        {
            _mover.PushList.Clear();
            for (var a = head; a != 0 && _mover.PushList.Count < 4096; a = _journal.Objects.TryGetValue(a, out var r) ? new ObjectRecord(r).PushNext : 0)
            {
                _mover.PushList.Add(Mine(a));
            }
        }

        private uint PushHead() => _mover.PushList.Count == 0 ? 0 : _addressOf.GetValueOrDefault(_mover.PushList[0]);

        private void TakeCell((int X, int Z) cell)
        {
            var list = _journal.Cells.GetValueOrDefault(cell) ?? [];
            _grid.SetHead(cell.X, cell.Z, list.Length == 0 ? null : Mine(list[0]));
            Watch($"cell {cell} taken");
        }

        /// <summary>After an outermost move: the objects and cells around its start and end as the C# left them against the original's. False on a difference.</summary>
        private bool WorldAfter(uint frame, Vec3 old, Vec3 end, uint mover = 0)
        {
            var ok = true;
            // a cell seen for the first time at the end of a move (its end reached a new region) is the original's as it stood: taken, not compared
            foreach (var cell in _journal.NewCells.OrderBy(c => _journal.CellWritten.GetValueOrDefault(c)))
            {
                TakeCell(cell);
                foreach (var a in _journal.Cells[cell])
                {
                    if (_journal.ChangedObjects.TryGetValue(a, out var was) && was is null)
                    {
                        Take(Mine(a), new ObjectRecord(_journal.Objects[a]), null);
                    }
                }
                Count("world: a cell first seen at a move's end");
            }
            foreach (var cell in Region(old, end))
            {
                var theirs = _journal.Cells.GetValueOrDefault(cell) ?? [];
                var mine = new List<uint>();
                for (var o = _grid.Head(cell.X, cell.Z); o is not null && mine.Count <= theirs.Length; o = o.GridNext)
                {
                    mine.Add(_addressOf.GetValueOrDefault(o));
                }
                if (!mine.SequenceEqual(theirs))
                {
                    ok &= SameI(theirs.Length, -1 - mine.Count, $"grid cell {cell} order", $"frame {frame} mover {mover:X}"
                        + (Environment.GetEnvironmentVariable("WW_EXPLAIN") == "1" ? $" theirs [{string.Join(",", theirs.Select(a => a.ToString("X")))}] mine [{string.Join(",", mine.Select(a => a.ToString("X")))}] written {_journal.CellWritten.GetValueOrDefault(cell)} in journal at {string.Join(";", theirs.Select(a => string.Join("/", _journal.Cells.Where(kv => kv.Value.Contains(a)).Select(kv => kv.Key + "#" + _journal.CellWritten[kv.Key]))))}" : ""));
                }
                foreach (var a in theirs)
                {
                    ok &= SameObject(frame, a);
                }
            }
            foreach (var a in _journal.ChangedObjects.Keys)
            {
                ok &= SameObject(frame, a);
            }
            ok &= ListsAfter(frame, Region(old, end).SelectMany(c => _journal.Cells.GetValueOrDefault(c) ?? []).Concat(_journal.ChangedObjects.Keys).Distinct().ToList());
            if (!ok && _free)
            {
                // a difference ends the hold: the C# takes the original's world around the move again
                foreach (var cell in Region(old, end))
                {
                    TakeCell(cell);
                }
                foreach (var a in _journal.ChangedObjects.Keys)
                {
                    Take(Mine(a), new ObjectRecord(_journal.Objects[a]), null);
                }
            }
            _journal.Take();
            return ok;
        }

        private bool SameObject(uint frame, uint address)
        {
            var r = new ObjectRecord(_journal.Objects[address]);
            var m = Mine(address);
            var tag = $"frame {frame} neighbour {r.Tag:X8}";
            var ok = SameV(r.Position, m.Position, "neighbour position", tag) & SameV(r.CollisionBase, m.CollisionBase, "neighbour collision_base", tag)
                & SameI(r.Flags, m.ObjectFlags, "neighbour object_flags", tag) & SameI((long)r.State, (long)m.State, "neighbour physics_state", tag)
                & SameI(r.TileX, m.TileX, "neighbour tile_x", tag);
            if (r.IsCreature && m.Creature is { } c)
            {
                ok &= SameV(r.CreaturePosition, c.Position, "neighbour creature pos", tag);
            }
            if (_in.Version >= 7 && RegistryDifference(new RegistryFields(_journal.Objects[address]), m, AddressOf) is { } registry)
            {
                ok &= SameI(1, 0, "neighbour registry " + registry.Split(':')[0], tag + " " + registry);
            }
            return ok & SameTurning(r, m, tag);
        }

        /// <summary>The registry's fields of a record into the C#'s object: all of them, or those that changed from <paramref name="was"/>.</summary>
        private void TakeRegistryChanged(WorldObject o, ObjectRecord now, ObjectRecord? was)
        {
            var n = new RegistryFields(now.Bytes);
            if (was is not { } w)
            {
                TakeRegistry(o, n, Mine);
                return;
            }
            var b = new RegistryFields(w.Bytes);
            if (b.TileZ != n.TileZ) { o.TileZ = n.TileZ; }
            if (b.Leaf != n.Leaf) { o.Leaf = n.Leaf; }
            if (b.LeafInterior != n.LeafInterior) { o.LeafInterior = n.LeafInterior; }
            if (b.Next != n.Next) { o.RegistryNext = n.Next == 0 ? null : Mine(n.Next); }
            if (b.Light != n.Light) { o.Light = n.Light; }
            if (b.Visible != n.Visible) { o.Visible = n.Visible; }
            if (b.LightFlags != n.LightFlags) { o.LightFlags = n.LightFlags; }
            var parts = false;
            for (var k = 0; k < RecordParts * 5 + 1; k++)
            {
                parts |= w.Bytes[285 + k] != now.Bytes[285 + k];
            }
            if (parts)
            {
                TakeRegistry(o, n, Mine);
            }
        }

        // ---- the object test, now the C#'s ----

        public ObjectHit HitObjects(WorldObject moving, Vec3 baseBefore, bool onTile, bool forgetLanding = false)
        {
            Open(SObjects, "object test");
            Arg(baseBefore, "object test base before");
            Arg(moving.CollisionBase, "object test base");
            ArgInt(onTile ? 1 : 0, _in.U8(), "object test on tile");
            var whole = _in.U8() != 0;
            var before = (Top: _in.S32() != 0, Bottom: _in.S32() != 0, Nearest: _in.F32());
            var pad = new Collision.HullBox(_in.V(), _in.V());
            if (whole)
            {
                Count("object test answered whole (forced)");
                Back(SObjects);
                var forced = new ObjectHit(_in.S32(), _in.V(), _in.S32() != 0);
                _in.At += 8;
                moving.CollisionBase = forced.CollisionBase;
                return forced;
            }
            var collider = Collider;
            if (!_free || _objectsAfter is not { } last || last != before)
            {
                if (_free && _objectsAfter is not null)
                {
                    Outside("object test globals");
                }
                (collider.LandedOnTop, collider.HitFromBelow, collider.NearestHit) = before;
            }
            collider.ClipPad = pad;
            var mine = WithBuiltCreature(moving, () => collider.Slide(moving, baseBefore, onTile));
            Back(SObjects);
            var theirs = (Result: _in.S32(), Base: _in.V(), Top: _in.S32() != 0, Bottom: _in.S32() != 0, Nearest: _in.F32());
            _objectsAfter = (theirs.Top, theirs.Bottom, theirs.Nearest);
            Count(mine switch { 0 => "object test: nothing", ObjectCollider.NoMove => "object test: no move", ObjectCollider.HitWall => "object test: a wall tile", _ => "object test: an object" });
            string? differs =
                theirs.Result != mine ? $"object test returned: original {theirs.Result:X}, C# {mine:X}"
                : !SameVector(theirs.Base, moving.CollisionBase) ? $"object test base: original {theirs.Base}, C# {moving.CollisionBase}"
                : theirs.Top != collider.LandedOnTop || theirs.Bottom != collider.HitFromBelow ? "object test g_ohit_top or g_ohit_bottom"
                : !SameBits(theirs.Nearest, collider.NearestHit) ? $"object test g_ohit_mindist: original {theirs.Nearest}, C# {collider.NearestHit}" : null;
            if (differs is not null && Environment.GetEnvironmentVariable("WW_EXPLAIN") == "1" && _explained++ < 3)
            {
                var (cx, cz) = ObjectGrid.CellOf(baseBefore);
                var near = new System.Text.StringBuilder($" | mover r {moving.ModelRadius} lift {moving.ModelLift} from {baseBefore} creature ai {moving.Creature?.AiFlags:X} | ");
                for (var z = cz - 1; z <= cz + 1; z++)
                {
                    for (var x = cx - 1; x <= cx + 1; x++)
                    {
                        for (var o = _grid.Head(x, z); o is not null; o = o.GridNext)
                        {
                            near.Append($"{o.ObjectTag:X8} cb {o.CollisionBase} r {o.ModelRadius} lift {o.ModelLift} turn {o.HasTurningObject} c {(o.Creature is { } k ? $"use {k.InUse} ai {k.AiFlags:X} dead {k.DeathState} ride {k.Riding}" : "-")}; ");
                        }
                    }
                }
                differs += near.ToString();
            }
            if (differs is not null)
            {
                (collider.LandedOnTop, collider.HitFromBelow, collider.NearestHit) = (theirs.Top, theirs.Bottom, theirs.Nearest);
                moving.CollisionBase = theirs.Base;
                throw new Mismatch(differs);
            }
            return new ObjectHit(mine, moving.CollisionBase, collider.LandedOnTop);
        }

        private (bool, bool, float)? _objectsAfter;
        private int _explained;

        // In a built state the moving object is a copy, but its creature record is the real slot's: a neighbour that is that slot's own object reads it
        private T WithBuiltCreature<T>(WorldObject moving, Func<T> run)
        {
            if (!_builtCall || moving.Creature is not { } c)
            {
                return run();
            }
            var same = _own.Values.Where(o => o != moving && o.ObjectTag == moving.ObjectTag && o.Creature is not null).ToList();
            var kept = same.Select(o => o.Creature!).ToList();
            foreach (var o in same)
            {
                c.InUse = o.Creature!.InUse;
                c.AiFlags = o.Creature.AiFlags;
                c.Riding = o.Creature.Riding;
                o.Creature = c;
            }
            try
            {
                return run();
            }
            finally
            {
                for (var i = 0; i < same.Count; i++)
                {
                    same[i].Creature = kept[i];
                }
            }
        }

        private bool _builtCall;

        public void LeaveGrid(WorldObject moving, Vec3 position)
        {
            Open(SGridOut, "grid out");
            Arg(position, "grid out position");
            Back(SGridOut);
            if (!_builtCall)
            {
                _grid.Remove(moving, position);
                Watch("grid out " + _addressOf.GetValueOrDefault(moving).ToString("X"));
            }
        }

        public void EnterGrid(WorldObject moving, Vec3 position)
        {
            Open(SGridIn, "grid in");
            Arg(position, "grid in position");
            Back(SGridIn);
            if (!_builtCall)
            {
                _grid.Add(moving, position);
                Watch("grid in " + _addressOf.GetValueOrDefault(moving).ToString("X"));
            }
        }
    }
}
