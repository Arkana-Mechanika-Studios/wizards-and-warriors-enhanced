using WW.Content.ExeTables;
using WW.Content.Objects;
using WW.Content.Terrain;
using WW.Content.Tests;
using WW.Core.Physics;

namespace WW.Core.Tests;

// The interior lookups (stateful-chain.md, sixth round): InBSPArea_, InBSPOnly_ and InBSPBounds_ are C# (InteriorMap), answering from WW.Content's reader of the
// game copy; the stream's level record (R_LEVEL, version 5) is what the game holds, compared with the reader once per level, and its direct lookups (R_LOOKUP)
// are built states at rectangle and box edges.
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordLevel = 18, RecordLookup = 19;

    /// <summary>The level layout the C# answers from, and every difference between WW.Content's reader and the game's memory.</summary>
    private sealed class LevelLayout
    {
        public InteriorMap? Map;
        public readonly List<string> Differences = [];
        public readonly SortedDictionary<string, long> Checked = [];

        private static readonly Lazy<GameExeTables?> Exe = new(() =>
            GameFiles.Directory is { } dir ? GameExeTables.Read(File.ReadAllBytes(Path.Combine(dir, "deep6.exe"))) : null);

        public void Read(Stream s)
        {
            var spoke = s.S32();
            var n = s.S32();
            var names = new string[n];
            var tiles = new TileRect[n];
            var boxes = new (WorldRect Box, Vec3 Origin)?[n];
            for (var i = 0; i < n; i++)
            {
                var name = s.Bytes(32);
                names[i] = System.Text.Encoding.Latin1.GetString(name, 0, Math.Max(0, Array.IndexOf(name, (byte)0) is var z and >= 0 ? z : 32));
                tiles[i] = new TileRect(s.S32(), s.S32(), s.S32(), s.S32());
                boxes[i] = s.U8() != 0 ? (new WorldRect(s.F32(), s.F32(), s.F32(), s.F32()), s.V()) : null;
            }
            int width = 0, height = 0, onMap = 0;
            var listed = new List<bool>();
            if (s.U8() != 0)
            {
                width = s.S32();
                height = s.S32();
                onMap = s.S32();
                for (var i = 0; i < Math.Min(onMap, 16); i++)
                {
                    listed.Add(s.U8() != 0);
                }
            }
            var nodes = new TileBsp.Cut[s.S32()];
            var leaves = new TileBsp.Leaf[s.S32()];
            for (var i = 0; i < nodes.Length; i++)
            {
                nodes[i] = new TileBsp.Cut(s.S32() != 0, s.S32(), s.S32(), s.S32());
            }
            for (var i = 0; i < leaves.Length; i++)
            {
                leaves[i] = new TileBsp.Leaf(new TileRect(s.S32(), s.S32(), s.S32(), s.S32()), s.S32());
            }
            Map = FromGameFiles(spoke, names);
            if (Map is null)
            {
                Differences.Add($"spoke {spoke}: no reader for this level's layout (loaded: {string.Join(", ", names)}; the EXE places: {string.Join(", ", Exe.Value?.DungeonPlacements.Where(p => p.Spoke == spoke).Select(p => p.BspName) ?? [])})");
                return;
            }
            Compare(spoke, names, tiles, boxes, width, height, onMap, listed, nodes, leaves);
        }

        // the reader's layout: an outdoor spoke from SPOKEnn.TOL and .TMR; a dungeon from the EXE's placements, in the order the game loaded them (by name: which
        // placements a segment loads is LoadSpokeSegment_'s game logic, recorded)
        private static InteriorMap? FromGameFiles(int spoke, string[] names)
        {
            if (GameFiles.Directory is not { } dir)
            {
                return null;
            }
            var tol = Directory.EnumerateFiles(dir, $"spoke{spoke:00}.tol").FirstOrDefault(f => Path.GetFileName(f).Equals($"spoke{spoke:00}.tol", StringComparison.OrdinalIgnoreCase));
            if (tol is not null)
            {
                var tmr = Path.ChangeExtension(tol, ".tmr");
                return LevelInteriorsReader.ForOutdoorSpoke(ObjectListReader.Parse(File.ReadAllBytes(tol)), TerrainMapReader.Parse(File.ReadAllBytes(tmr)));
            }
            if (Exe.Value is not { } exe)
            {
                return null;
            }
            var pool = exe.DungeonPlacements.Where(p => p.Spoke == spoke).ToList();
            var chosen = new List<DungeonPlacement?>();
            foreach (var name in names)
            {
                if (name == PlacedInterior.NullName)
                {
                    chosen.Add(null);
                    continue;
                }
                var found = pool.FirstOrDefault(p => p.BspName.Equals(name, StringComparison.OrdinalIgnoreCase));
                if (found is null)
                {
                    return null;
                }
                pool.Remove(found);
                chosen.Add(found);
            }
            return LevelInteriorsReader.ForDungeon(chosen);
        }

        private void Compare(int spoke, string[] names, TileRect[] tiles, (WorldRect Box, Vec3 Origin)?[] boxes, int width, int height, int onMap, List<bool> listed,
            TileBsp.Cut[] nodes, TileBsp.Leaf[] leaves)
        {
            var map = Map!;
            void Check(bool same, string field, object theirs, object mine)
            {
                Checked[field] = Checked.GetValueOrDefault(field) + 1;
                if (!same)
                {
                    Differences.Add($"spoke {spoke}: {field}: original {theirs}, C# (the reader) {mine}");
                }
            }
            static uint B(float f) => BitConverter.SingleToUInt32Bits(f);
            Check(names.Length == map.Interiors.Count, "level: BSP count (bspListN)", names.Length, map.Interiors.Count);
            for (var i = 0; i < Math.Min(names.Length, map.Interiors.Count); i++)
            {
                var mine = map.Interiors[i];
                Check(names[i].Equals(mine.Name, StringComparison.OrdinalIgnoreCase), "level: BSP name", names[i], mine.Name);
                Check(tiles[i] == mine.Tiles, "level: bspBounds", tiles[i], mine.Tiles);
                if (boxes[i] is { } placed)
                {
                    Check(B(placed.Box.MinX) == B(mine.Box.MinX) && B(placed.Box.MinZ) == B(mine.Box.MinZ) && B(placed.Box.MaxX) == B(mine.Box.MaxX) && B(placed.Box.MaxZ) == B(mine.Box.MaxZ),
                        "level: world box (+0x118DC)", placed.Box, mine.Box);
                    Check(B(placed.Origin.X) == B(mine.Origin.X) && B(placed.Origin.Y) == B(mine.Origin.Y) && B(placed.Origin.Z) == B(mine.Origin.Z),
                        "level: origin (+0x118EC)", placed.Origin, mine.Origin);
                }
            }
            Check(width == map.TilesWide && height == map.TilesHigh, "level: map size", (width, height), (map.TilesWide, map.TilesHigh));
            Check(onMap == map.TerrainCount, "level: the map's BSP count (gTerrain +0x24)", onMap, map.TerrainCount);
            Check(listed.All(x => x), "level: the map's list is bspList's first BSPs", string.Join(",", listed), "all");
            if (map.TerrainCount == 0 && width == 0)
            {
                // a map without tiles never reaches its tile BSP (InBSPArea_ stops at the size test), and Terrain_LockLevel_ may not have run for it
                Checked["level: tile BSP not compared (no tiles, never read)"] = Checked.GetValueOrDefault("level: tile BSP not compared (no tiles, never read)") + 1;
                return;
            }
            Check(nodes.Length == map.Tiles.Nodes.Count, "level: g_numternodes", nodes.Length, map.Tiles.Nodes.Count);
            Check(leaves.Length == map.Tiles.Leaves.Count, "level: g_numterleafs", leaves.Length, map.Tiles.Leaves.Count);
            for (var i = 0; i < Math.Min(nodes.Length, map.Tiles.Nodes.Count); i++)
            {
                Check(nodes[i] == map.Tiles.Nodes[i], "level: g_ternodes", nodes[i], map.Tiles.Nodes[i]);
            }
            // leaf 0 is written only for a tree without cuts
            for (var i = nodes.Length == 0 ? 0 : 1; i < Math.Min(leaves.Length, map.Tiles.Leaves.Count); i++)
            {
                Check(leaves[i] == map.Tiles.Leaves[i], "level: g_terleafs", leaves[i], map.Tiles.Leaves[i]);
            }
        }
    }

    private sealed partial class Replay
    {
        public IReadOnlyList<string> LayoutDifferences => _levels.Layout.Differences;

        public IReadOnlyDictionary<string, long> LayoutChecked => _levels.Layout.Checked;

        private InteriorMap Interiors => _levels.Layout.Map ?? throw new Mismatch("harness: an interior lookup before the stream gave the level (R_LEVEL)");

        /// <summary>One recorded lookup's answer: in a forced state the stream's (the hook chose it), otherwise the C#'s, compared with the original's.</summary>
        // orig: InBSPArea_ (collisio.c), InBSPBounds_ (collisio.c); C#: InteriorMap
        private int LookupAnswer(int mine, string name)
        {
            var theirs = _in.S32();
            if (_forcedNow || _in.Version < 5)
            {
                Count(name + (_forcedNow ? ": forced, not compared" : ": not compared, stream before version 5"));
                return theirs;
            }
            ArgInt(mine, theirs, name);
            Count(name + (mine < 0 ? ": none" : ": " + Interiors.Interiors[mine].Name.ToLowerInvariant()));
            return mine;
        }

        private int AreaAnswer(Vec3 position, string name) => LookupAnswer(_in.Version >= 5 && !_forcedNow ? Interiors.AreaAt(position) : 0, name);

        private int BoundsAnswer(Vec3 position, string name) => LookupAnswer(_in.Version >= 5 && !_forcedNow ? Interiors.TerrainInteriorAt(position) : 0, name);

        /// <summary>A direct lookup at a chosen point (R_LOOKUP): the three answers compared. Per call only; free-running passes over it.</summary>
        // orig: InBSPArea_, InBSPOnly_, InBSPBounds_ (collisio.c)
        private void Lookup()
        {
            _in.U8();
            var label = _in.U8();
            var point = _in.V();
            int area = _in.S32(), only = _in.S32(), bounds = _in.S32();
            if (_free)
            {
                return;
            }
            Calls++;
            BuiltCalls++;
            Tally.Cases++;
            var name = "lookup " + LookupLabel(label);
            try
            {
                var map = Interiors;
                int myArea = map.AreaAt(point), myOnly = map.InteriorAt(point), myBounds = map.TerrainInteriorAt(point);
                Count(name + (myArea >= 0 ? ", in an interior" : ", none") + (myBounds >= 0 ? ", in a box" : ""));
                Tally.Integer(area, myArea, name + " InBSPArea_ at " + point);
                Tally.Integer(only, myOnly, name + " InBSPOnly_ at " + point);
                Tally.Integer(bounds, myBounds, name + " InBSPBounds_ at " + point);
                if (area != myArea || only != myOnly || bounds != myBounds)
                {
                    Differences++;
                    BuiltDifferences++;
                    Field(area != myArea ? "InBSPArea_" : only != myOnly ? "InBSPOnly_" : "InBSPBounds_");
                    var kindOf = "built: " + name;
                    Mismatches[kindOf] = (Mismatches.GetValueOrDefault(kindOf).Count + 1, Mismatches.GetValueOrDefault(kindOf).First ?? $"at {point}: original {area}/{only}/{bounds}, C# {myArea}/{myOnly}/{myBounds}");
                }
            }
            catch (Mismatch m)
            {
                Differences++;
                BuiltDifferences++;
                Tally.Note(m.Message);
            }
        }

        private static string LookupLabel(byte label) => label switch
        {
            0 => "tile edge x", 1 => "tile edge z", 2 => "tile corner", 3 => "box edge x", 4 => "box edge z", 5 => "box corner", 6 => "map edge",
            7 => "no tile (NaN, infinite, beyond an int)", 8 => "on the map", _ => "around a rectangle",
        };
    }
}
