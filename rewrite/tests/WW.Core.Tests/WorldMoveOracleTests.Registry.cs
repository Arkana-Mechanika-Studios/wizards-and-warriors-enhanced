using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Tests;

// The tile and leaf registry (stateful-chain.md): Terrain_MoveObject_ is the C#'s TerrainRegistry. Stream version 7 gives its
// lists (R_TILELIST, R_LEAFLIST), its fields in every object record, the lists around each registry call and its direct calls on built states (R_REGISTRY).
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordTileList = 21, RecordLeafList = 22, RecordRegistry = 23;
    private const int ObjectRecordSizeV7 = 328, RecordParts = 8, ListBound = 4096;

    /// <summary>A registry list: a tile's (x, z) or an interior's leaf's (interior, leaf).</summary>
    private readonly record struct ListKey(bool InLeaf, int A, int B)
    {
        public override string ToString() => InLeaf ? $"leaf {B} of interior {A}" : $"tile ({A}, {B})";
    }

    private sealed partial class Journal
    {
        /// <summary>The registry's lists as last given, first to last.</summary>
        public readonly Dictionary<ListKey, uint[]> Lists = [];
        /// <summary>Lists given since the replay last looked, in order, and whether each was given for the first time then.</summary>
        public readonly List<(ListKey Key, bool First)> ListWrites = [];

        public void ReadList(Stream s, bool inLeaf)
        {
            var key = new ListKey(inLeaf, s.S32(), s.S32());
            var list = new uint[s.S32()];
            for (var i = 0; i < list.Length; i++)
            {
                list[i] = s.U32();
            }
            ListWrites.Add((key, !Lists.ContainsKey(key)));
            Lists[key] = list;
        }
    }

    /// <summary>The registry's fields of an object record (version 7).</summary>
    private readonly struct RegistryFields(byte[] r)
    {
        public short TileX => BitConverter.ToInt16(r, 30);
        public short TileZ => BitConverter.ToInt16(r, 272);
        public short Leaf => BitConverter.ToInt16(r, 274);
        public short LeafInterior => BitConverter.ToInt16(r, 276);
        public uint Next => BitConverter.ToUInt32(r, 278);
        public sbyte Light => (sbyte)r[282];
        public byte Visible => r[283];
        public byte LightFlags => r[284];
        public int PartCount => r[285];
        public uint Part(int k) => BitConverter.ToUInt32(r, 286 + 5 * k);
        public sbyte PartLight(int k) => (sbyte)r[290 + 5 * k];
        public Vec3 Position => new(BitConverter.ToSingle(r, 0), BitConverter.ToSingle(r, 4), BitConverter.ToSingle(r, 8));
        public uint Tag => BitConverter.ToUInt32(r, 24);
        public byte Flags => r[28];
    }

    private sealed partial class Replay
    {
        private TerrainRegistry? _registryField;
        private RegistryLighting _lighting;
        /// <summary>Lists the registry calls of this outermost move touched, theirs or the C#'s: compared at its exit, and taken again per call.</summary>
        private readonly HashSet<ListKey> _touchedLists = [];

        /// <summary>The C#'s registry for the level the stream is in: a new map or layout starts empty lists, as the game's load does.</summary>
        private TerrainRegistry Registry
        {
            get
            {
                if (_registryField is null || _registryField.Width != (_levels.Terrain?.Width ?? 0) || _registryField.Height != (_levels.Terrain?.Height ?? 0))
                {
                    // a map of another size is another level; the map record also comes after the first lists, so the new registry takes every list
                    // given so far (a list of an earlier level is compared only if the hook gives it again)
                    _registryField = NewRegistry();
                    foreach (var key in _journal.Lists.Keys.ToList())
                    {
                        TakeList(key);
                    }
                }
                return _registryField;
            }
        }

        private TerrainRegistry NewRegistry() =>
            new(_levels.Terrain?.Width ?? 0, _levels.Terrain?.Height ?? 0, () => _levels.Terrain, () => _levels.Layout.Map, i => _levels.Areas.GetValueOrDefault(i));

        private static void TakeRegistry(WorldObject o, RegistryFields r, Func<uint, WorldObject> mine)
        {
            o.TileX = r.TileX;
            o.TileZ = r.TileZ;
            o.Leaf = r.Leaf;
            o.LeafInterior = r.LeafInterior;
            o.RegistryNext = r.Next == 0 ? null : mine(r.Next);
            o.Light = r.Light;
            o.Visible = r.Visible;
            o.LightFlags = r.LightFlags;
            if (o.Parts.Length != r.PartCount)
            {
                o.Parts = new WorldObject?[r.PartCount];
            }
            for (var k = 0; k < r.PartCount; k++)
            {
                // C: past the eighth the record holds no part: those parts are not compared
                o.Parts[k] = k < RecordParts && r.Part(k) != 0 ? mine(r.Part(k)) : null;
                if (o.Parts[k] is { } part)
                {
                    part.Light = r.PartLight(k);
                }
            }
        }

        /// <summary>The first registry field of a record that differs from the C#'s object, by name, or null.</summary>
        private static string? RegistryDifference(RegistryFields r, WorldObject o, Func<WorldObject?, uint> address)
        {
            static bool Same(Vec3 a, Vec3 b) => BitConverter.SingleToUInt32Bits(a.X) == BitConverter.SingleToUInt32Bits(b.X)
                && BitConverter.SingleToUInt32Bits(a.Y) == BitConverter.SingleToUInt32Bits(b.Y) && BitConverter.SingleToUInt32Bits(a.Z) == BitConverter.SingleToUInt32Bits(b.Z);
            string? partLight = null;
            for (var k = 0; k < Math.Min(r.PartCount, RecordParts) && k < o.Parts.Length && partLight is null; k++)
            {
                if (o.Parts[k] is { } part && part.Light != r.PartLight(k))
                {
                    partLight = $"part {k} light: original {r.PartLight(k)}, C# {part.Light}";
                }
            }
            return r.TileX != o.TileX ? $"tile_x: original {r.TileX}, C# {o.TileX}"
                : r.TileZ != o.TileZ ? $"tile_z: original {r.TileZ}, C# {o.TileZ}"
                : r.Leaf != o.Leaf ? $"leaf: original {r.Leaf}, C# {o.Leaf}"
                : r.LeafInterior != o.LeafInterior ? $"bsp: original {r.LeafInterior}, C# {o.LeafInterior}"
                : r.Next != address(o.RegistryNext) ? $"leafnext: original {r.Next:X}, C# {address(o.RegistryNext):X}"
                : r.Light != o.Light ? $"light: original {r.Light}, C# {o.Light}"
                : r.Visible != o.Visible ? $"visible: original {r.Visible}, C# {o.Visible}"
                : !Same(r.Position, o.Position) ? $"position: original {r.Position}, C# {o.Position}"
                : partLight;
        }

        /// <summary>A registry's list as addresses, first to last, stopped one past <paramref name="bound"/> (a list with a loop).</summary>
        private static uint[] ListOf(TerrainRegistry registry, ListKey key, int bound, Func<WorldObject?, uint> address)
        {
            var mine = new List<uint>();
            if (!InRange(registry, key))
            {
                return [];
            }
            for (var o = key.InLeaf ? registry.LeafHead(key.A, key.B) : registry.TileHead(key.A, key.B); o is not null && mine.Count <= bound; o = o.RegistryNext)
            {
                mine.Add(address(o));
            }
            return [.. mine];
        }

        private static bool InRange(TerrainRegistry registry, ListKey key) =>
            key.InLeaf ? key.A >= 0 && key.B >= 0 : key.A >= 0 && key.B >= 0 && key.A < registry.Width && key.B < registry.Height;

        /// <summary>Sets a registry's list to the given addresses: its head and its objects' links.</summary>
        private static void SetList(TerrainRegistry registry, ListKey key, uint[] list, Func<uint, WorldObject> mine)
        {
            if (!InRange(registry, key))
            {
                return;
            }
            var head = list.Length == 0 ? null : mine(list[0]);
            if (key.InLeaf)
            {
                registry.SetLeafHead(key.A, key.B, head);
            }
            else
            {
                registry.SetTileHead(key.A, key.B, head);
            }
            for (var i = 0; i < list.Length; i++)
            {
                // C: a list the hook stopped at its bound (a loop) keeps the C#'s last link
                if (i + 1 < list.Length || list.Length < ListBound)
                {
                    mine(list[i]).RegistryNext = i + 1 < list.Length ? mine(list[i + 1]) : null;
                }
            }
        }

        private uint AddressOf(WorldObject? o) => o is null ? 0 : _addressOf.GetValueOrDefault(o);

        private void TakeList(ListKey key)
        {
            if (!_journal.Lists.ContainsKey(key))
            {
                return;
            }
            if (key.InLeaf && !_levels.Areas.ContainsKey(key.A))
            {
                Count("registry: a leaf list of an interior not given (yet)");
                return;
            }
            SetList(Registry, key, _journal.Lists[key], Mine);
        }

        private bool SameList(ListKey key) => (key.InLeaf && !_levels.Areas.ContainsKey(key.A)) || _journal.Lists[key].SequenceEqual(ListOf(Registry, key, _journal.Lists[key].Length, AddressOf));

        private static IEnumerable<ListKey> KeysOf(short tileX, short tileZ, short leaf, short interior)
        {
            if (tileX != -1 && tileZ != -1)
            {
                yield return new ListKey(false, tileX, tileZ);
            }
            if (leaf != -1 && interior != -1)
            {
                yield return new ListKey(true, interior, leaf);
            }
        }

        /// <summary>Before an outermost move (WorldBefore): the lists given since are the original's; per call the lists the last move touched are taken again too.</summary>
        private void ListsBefore()
        {
            if (_in.Version < 7)
            {
                return;
            }
            foreach (var (key, first) in _journal.ListWrites)
            {
                if (_free && !first && !SameList(key))
                {
                    Outside("world: registry list");
                }
                TakeList(key);
            }
            _journal.ListWrites.Clear();
            if (!_free)
            {
                foreach (var key in _touchedLists.Where(_journal.Lists.ContainsKey))
                {
                    TakeList(key);
                }
            }
            _touchedLists.Clear();
        }

        /// <summary>The lists given around a registry call: first seen, taken; per call, taken; free-running, the C#'s must be the same.</summary>
        private void ListsAround(string when)
        {
            foreach (var (key, first) in _journal.ListWrites)
            {
                _touchedLists.Add(key);
                if (first || !_free)
                {
                    Count(first ? $"registry: a list first seen {when}" : $"registry: a list given {when}");
                    TakeList(key);
                    continue;
                }
                if (!SameList(key))
                {
                    var theirs = _journal.Lists[key];
                    var mine = ListOf(Registry, key, theirs.Length, AddressOf);
                    _journal.ListWrites.Clear();
                    throw new Mismatch($"registry list {key} {when}: original [{string.Join(",", theirs.Select(a => a.ToString("X")))}], C# [{string.Join(",", mine.Select(a => a.ToString("X")))}]");
                }
            }
            _journal.ListWrites.Clear();
        }

        /// <summary>After an outermost move (WorldAfter): every list it touched and every list of the objects compared, the C#'s against the original's.</summary>
        private bool ListsAfter(uint frame, IEnumerable<uint> objects)
        {
            if (_in.Version < 7)
            {
                return true;
            }
            foreach (var (key, first) in _journal.ListWrites)
            {
                if (first)
                {
                    TakeList(key);
                    Count("registry: a list first seen at a move's end");
                }
                else
                {
                    _touchedLists.Add(key);
                }
            }
            _journal.ListWrites.Clear();
            var keys = new HashSet<ListKey>(_touchedLists);
            foreach (var a in objects)
            {
                var r = new RegistryFields(_journal.Objects[a]);
                keys.UnionWith(KeysOf(r.TileX, r.TileZ, r.Leaf, r.LeafInterior));
                var m = Mine(a);
                keys.UnionWith(KeysOf(m.TileX, m.TileZ, m.Leaf, m.LeafInterior));
            }
            var ok = true;
            foreach (var key in keys.Where(_journal.Lists.ContainsKey))
            {
                if (!SameList(key))
                {
                    ok &= SameI(_journal.Lists[key].Length, -1 - ListOf(Registry, key, _journal.Lists[key].Length, AddressOf).Length, $"registry list {key} order", $"frame {frame}");
                    if (_free)
                    {
                        TakeList(key);
                    }
                }
            }
            return ok;
        }

        public void MoveOnTerrain(WorldObject moving, Vec3 position)
        {
            Open(STile, "tile");
            Arg(position, "tile position");
            if (_in.Version < 7 || _in.U8() == 0)
            {
                // before version 7, and in forced and object-world states, the original's answer is taken
                Back(STile);
                moving.TileX = _in.S16();
                if (_in.Version >= 7)
                {
                    _in.At += ObjectRecordSizeV7;
                }
                Count(_in.Version < 7 ? "tile: recorded (stream before version 7)" : "tile: passed over or forced");
                return;
            }
            var address = AddressOf(moving);
            if (!_free && _journal.Objects.TryGetValue(address, out var record))
            {
                // per call the object's registry fields are the original's as they stood at the call
                TakeRegistry(moving, new RegistryFields(record), Mine);
            }
            ListsAround("before the call");
            _touchedLists.UnionWith(KeysOf(moving.TileX, moving.TileZ, moving.Leaf, moving.LeafInterior));
            var before = (moving.TileX, moving.TileZ, moving.Leaf, moving.LeafInterior);
            var registry = Registry;
            registry.Lighting = _lighting;
            registry.Move(moving, position);
            _touchedLists.UnionWith(KeysOf(moving.TileX, moving.TileZ, moving.Leaf, moving.LeafInterior));
            Back(STile);
            _in.S16();
            var theirs = new RegistryFields(_in.Bytes(ObjectRecordSizeV7));
            _touchedLists.UnionWith(KeysOf(theirs.TileX, theirs.TileZ, theirs.Leaf, theirs.LeafInterior));
            Count(RegistryCase(before, moving));
            if (RegistryDifference(theirs, moving, AddressOf) is { } differs)
            {
                _journal.ListWrites.Clear();
                TakeRegistry(moving, theirs, Mine);
                moving.Position = theirs.Position;
                throw new Mismatch("Terrain_MoveObject_ " + differs);
            }
            ListsAround("after the call");
        }

        private static string RegistryCase((short X, short Z, short Leaf, short Interior) before, WorldObject after) =>
            after.TileX != -1 ? (before.X == after.TileX && before.Z == after.TileZ ? "tile: the same tile" : before.Interior != -1 ? "tile: out of a leaf onto a tile" : before.X == -1 ? "tile: onto a tile from none" : "tile: to another tile")
            : after.Leaf != -1 ? (before.Leaf == after.Leaf && before.Interior == after.LeafInterior ? "tile: the same leaf" : before.X != -1 ? "tile: off a tile into a leaf" : "tile: to another leaf")
            : "tile: nowhere (place zeroed)";

        // ---- R_REGISTRY: Terrain_MoveObject_ called directly on copies at chosen places ----

        private void RegistryState()
        {
            _in.U8();
            var label = _in.U8();
            var card = _in.S32();
            var lighting = new RegistryLighting(_in.S32(), card != 0);
            var count = _in.U8();
            var objects = new Dictionary<uint, WorldObject>();
            var addressOf = new Dictionary<WorldObject, uint>();
            WorldObject Local(uint a)
            {
                if (!objects.TryGetValue(a, out var o))
                {
                    objects[a] = o = new WorldObject();
                    addressOf[o] = a;
                }
                return o;
            }
            uint Address(WorldObject? o) => o is null ? 0 : addressOf.GetValueOrDefault(o);
            var copies = new WorldObject[count];
            for (var i = 0; i < count; i++)
            {
                var a = _in.U32();
                var r = _in.Bytes(ObjectRecordSizeV7);
                var f = new RegistryFields(r);
                copies[i] = Local(a);
                copies[i].ObjectTag = f.Tag;
                copies[i].ObjectFlags = f.Flags;
                copies[i].Position = f.Position;
                TakeRegistry(copies[i], f, Local);
            }
            var registry = _free ? null : NewRegistry();
            if (registry is not null)
            {
                registry.Lighting = lighting;
            }
            var known = new HashSet<ListKey>();
            string? differs = null;
            var name = "registry " + RegistryLabel(label) + (lighting.CardMode ? ", card" : "");
            var steps = 0;
            while (_in.U8() == 1)
            {
                var which = _in.U8();
                var place = _in.V();
                var listsBefore = ReadLists();
                var after = new RegistryFields(_in.Bytes(ObjectRecordSizeV7));
                var listsAfter = ReadLists();
                steps++;
                if (registry is null || differs is not null)
                {
                    continue;
                }
                try
                {
                    foreach (var (key, list) in listsBefore)
                    {
                        if (known.Add(key))
                        {
                            SetList(registry, key, list, Local);
                        }
                        else if (!list.SequenceEqual(ListOf(registry, key, list.Length, Address)))
                        {
                            differs = $"list {key} before move {steps}";
                        }
                    }
                    var o = copies[which];
                    var before = (o.TileX, o.TileZ, o.Leaf, o.LeafInterior);
                    registry.Move(o, place);
                    Count(name + ": " + RegistryCase(before, o)[6..]);
                    differs ??= RegistryDifference(after, o, Address) is { } d ? $"move {steps} at {place}: {d}" : null;
                    foreach (var (key, list) in listsAfter)
                    {
                        known.Add(key);
                        if (differs is null && !list.SequenceEqual(ListOf(registry, key, list.Length, Address)))
                        {
                            differs = $"list {key} after move {steps} (given before: {string.Join(" ", listsBefore.Select(l => l.Key + "=" + l.List.Length))}; after: {string.Join(" ", listsAfter.Select(l => l.Key + "=" + l.List.Length))}): original [{string.Join(",", list.Select(a => a.ToString("X")))}], C# [{string.Join(",", ListOf(registry, key, list.Length, Address).Select(a => a.ToString("X")))}]";
                        }
                    }
                }
                catch (InvalidOperationException e)
                {
                    differs = "harness: " + e.Message;
                }
            }
            if (registry is null)
            {
                return;
            }
            Calls++;
            BuiltCalls++;
            Tally.Cases++;
            Count(name);
            if (differs is not null)
            {
                Differences++;
                BuiltDifferences++;
                Field("registry (built)");
                Tally.Note(name + ": " + differs);
                var kindOf = "built: " + name;
                Mismatches[kindOf] = (Mismatches.GetValueOrDefault(kindOf).Count + 1, Mismatches.GetValueOrDefault(kindOf).First ?? differs);
            }
        }

        private List<(ListKey Key, uint[] List)> ReadLists()
        {
            var lists = new List<(ListKey, uint[])>();
            for (var n = _in.U8(); n > 0; n--)
            {
                var key = new ListKey(_in.U8() != 0, _in.S32(), _in.S32());
                var list = new uint[_in.S32()];
                for (var i = 0; i < list.Length; i++)
                {
                    list[i] = _in.U32();
                }
                lists.Add((key, list));
            }
            return lists;
        }

        private static string RegistryLabel(byte label) => label switch
        {
            0 => "tile edge x", 1 => "tile edge z", 2 => "tile corner", 3 => "map edge", 4 => "into an interior and back", 5 => "one tile or leaf for all (list order)",
            6 => "nowhere and back", 7 => "no tile (NaN, infinite, beyond an int)", 8 => "a walk", _ => "anywhere on the map",
        };
    }
}
