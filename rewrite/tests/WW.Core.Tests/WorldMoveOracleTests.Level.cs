using WW.Content.Bsp;
using WW.Content.ExeTables;
using WW.Content.Tests;
using WW.Core.Collision;
using WW.Core.Physics;

namespace WW.Core.Tests;

// The level the ported world clip moves through (stateful-chain.md, second round): the static records of the stream (interiors, their models, the outdoor map),
// the BSP files of the game copy as the original behaves by hash, and the clip's seams that stay, answered from the recording.
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordArea = 9, RecordModels = 10, RecordTerrain = 11;
    private const int WaveTables = 7, AngleSteps = 1024;
    private const byte SInArea = 17, SInBounds = 18, STurnPass = 19, SSpecial = 20;

    /// <summary>The game copy's BSP files by the hash physworld.c writes, and the clip hull sizes. Null without a game copy.</summary>
    private static readonly Lazy<(Dictionary<uint, (BspLevel Level, string Name)> ByHash, ClipHullSizes Sizes)?> GameLevels = new(() =>
    {
        if (GameFiles.Directory is null)
        {
            return null;
        }
        var byHash = new Dictionary<uint, (BspLevel, string)>();
        foreach (var path in GameFiles.Find("*.bsp", recursive: true))
        {
            var level = BspLevel.Parse(File.ReadAllBytes(path));
            byHash[MoveOracleTests.HashOf(level)] = (level, Path.GetFileNameWithoutExtension(path));
        }
        return (byHash, GameExeTables.Read(File.ReadAllBytes(Path.Combine(GameFiles.Directory, "deep6.exe"))).ClipHulls);
    });

    /// <summary>What the static records say, kept as they arrive.</summary>
    private sealed class LevelRecords
    {
        public readonly Dictionary<int, BspArea> Areas = [];
        public readonly Dictionary<int, string> Names = [];
        public readonly HashSet<int> Unknown = [];
        public TerrainTiles? Terrain;
        /// <summary>Leaves whose ambient light in the game's memory (R_AREA, version 7) is not the file's, which the C# lights from; "area:leaf" each.</summary>
        public readonly List<string> LeafLightDifferences = [];
        public long LeafLightsChecked;
        public TerrainWater? Water;
        public readonly LevelLayout Layout = new();
        /// <summary>The turning objects' models by the address the game loaded them at (R_TURNMODEL, version 6); null when the game copy has no such file.</summary>
        public readonly Dictionary<uint, TurningModel?> TurningModels = [];

        public void Read(Stream s, byte kind)
        {
            switch (kind)
            {
                case RecordLevel:
                    Layout.Read(s);
                    break;
                case RecordTurnModel:
                {
                    var address = s.U32();
                    TurningModels[address] = ReadTurningModel(s);
                    break;
                }
                case RecordArea:
                {
                    var area = s.S32();
                    s.At += 12;
                    var leafCount = s.S32();
                    s.At += 4;
                    var hash = s.U32();
                    var offset = s.V();
                    // version 7: each leaf's ambient light as the game holds it, checked against the file's, which the C# reads
                    var memoryLights = s.Version >= 7 ? s.Bytes(leafCount) : null;
                    Areas.Remove(area);
                    if (GameLevels.Value is { } game && game.ByHash.TryGetValue(hash, out var found))
                    {
                        var fileLights = found.Level.Leaves.Select(l => l.AmbientLight).ToArray();
                        for (var i = 0; memoryLights is not null && i < Math.Max(memoryLights.Length, fileLights.Length); i++)
                        {
                            LeafLightsChecked++;
                            if (i >= memoryLights.Length || i >= fileLights.Length || memoryLights[i] != fileLights[i])
                            {
                                LeafLightDifferences.Add($"{found.Name}:{i}");
                            }
                        }
                        Areas[area] = new BspArea(new BspMover(found.Level.ToCollisionHull(), found.Level.ToPlacedModels(), game.Sizes), offset) { LeafLights = fileLights };
                        Names[area] = found.Name;
                        Unknown.Remove(area);
                    }
                    else
                    {
                        Unknown.Add(area);
                    }
                    break;
                }
                case RecordModels:
                {
                    var area = s.S32();
                    var count = s.S32();
                    var known = Areas.GetValueOrDefault(area);
                    for (var m = 0; m < count; m++)
                    {
                        var mins = s.V();
                        var maxs = s.V();
                        var origin = s.V();
                        var type = s.S32();
                        var pivot = s.V();
                        var t = new float[9];
                        for (var i = 0; i < 9; i++)
                        {
                            t[i] = s.F32();
                        }
                        s.S32();
                        if (known is not null && m < known.Mover.Models.Length)
                        {
                            known.Mover.Models[m] = new PlacedModel(mins, maxs, origin, type == 2, pivot, new Mat3(t[0], t[1], t[2], t[3], t[4], t[5], t[6], t[7], t[8]), type != 0);
                        }
                    }
                    break;
                }
                case RecordTerrain:
                {
                    var width = s.S32();
                    var height = s.S32();
                    var tiles = s.S32();
                    var walls = new byte[tiles];
                    var heights = new short[tiles];
                    var planes = new float[tiles * 10];
                    for (var i = 0; i < tiles; i++)
                    {
                        walls[i] = s.U8();
                        heights[i] = s.S16();
                        for (var k = 0; k < 10; k++)
                        {
                            planes[i * 10 + k] = s.F32();
                        }
                    }
                    Water = s.Version >= 3 ? ReadWater(s, width, height, tiles) : null;
                    // version 7: four corner lights per tile, what the registry lights an object from
                    Terrain = new TerrainTiles(width, height, walls, heights, planes) { CornerLights = s.Version >= 7 ? s.Bytes(4 * tiles) : [] };
                    break;
                }
                default:
                    throw new InvalidDataException("not a static record: " + kind);
            }
        }

        // version 3: the tiles' water bytes, the wave tables and the game's sine and cosine tables follow the tiles
        private static TerrainWater ReadWater(Stream s, int width, int height, int tiles)
        {
            var water = s.Bytes(tiles);
            var tables = new WaveTable[WaveTables];
            for (var i = 0; i < tables.Length; i++)
            {
                tables[i] = new WaveTable(s.S32(), s.S32(), s.F32(), s.F32());
            }
            var sine = new float[AngleSteps];
            var cosine = new float[AngleSteps];
            for (var i = 0; i < AngleSteps; i++)
            {
                sine[i] = s.F32();
            }
            for (var i = 0; i < AngleSteps; i++)
            {
                cosine[i] = s.F32();
            }
            return new TerrainWater(width, height, water, tables, sine, cosine);
        }
    }

    /// <summary>The globals the clip reads before it writes them, and leaves: in the stream before and after each clip of the chain.</summary>
    private readonly record struct ClipGlobals(FloorContact Floor, int FloorBsp, Vec3 SpecialDirection, bool GroundChanged)
    {
        public static ClipGlobals Of(WorldClip c) => new(c.Floor, c.FloorBsp, c.SpecialDirection, c.GroundChanged);

        public void Into(WorldClip c)
        {
            c.Floor = Floor;
            c.FloorBsp = FloorBsp;
            c.SpecialDirection = SpecialDirection;
            c.GroundChanged = GroundChanged;
        }

        private static uint B(float f) => BitConverter.SingleToUInt32Bits(f);

        private static (uint, uint, uint) B(Vec3 v) => (B(v.X), B(v.Y), B(v.Z));

        public bool SameBits(ClipGlobals o) =>
            Floor.Type == o.Floor.Type && B(Floor.Normal) == B(o.Floor.Normal) && B(Floor.Distance) == B(o.Floor.Distance) && FloorBsp == o.FloorBsp
            && B(SpecialDirection) == B(o.SpecialDirection) && GroundChanged == o.GroundChanged;
    }

    private sealed partial class Replay : IClipLevel
    {
        private readonly LevelRecords _levels = new();
        private bool _interiors, _terrain;
        private ClipGlobals? _clipAfter;

        public bool HasInteriors => _interiors;

        public bool HasTerrain => _terrain;

        public TerrainTiles? Terrain => _levels.Terrain ?? throw new Mismatch("harness: the clip reached the outdoor map before the stream gave it");

        public BspArea Area(int index)
        {
            if (_levels.Areas.TryGetValue(index, out var area))
            {
                Count("clip interior " + _levels.Names[index]);
                return area;
            }
            throw new Mismatch(_levels.Unknown.Contains(index) ? $"NOT COMPARED: interior {index}, its BSP not found in the game copy" : $"harness: interior {index} before the stream gave it");
        }

        int IClipLevel.AreaAt(Vec3 position)
        {
            if (_climb is { } climb)
            {
                return ClimbArea(position, climb.Request, climb.Party);
            }
            Open(SInArea, "clip: interior");
            Arg(position, "clip interior point");
            Back(SInArea);
            return AreaAnswer(position, "clip interior");
        }

        public int AreaBoundsAt(Vec3 position)
        {
            Open(SInBounds, "clip: map rectangle");
            Arg(position, "clip rectangle point");
            Back(SInBounds);
            return BoundsAnswer(position, "clip map rectangle");
        }

        public SpecialMoveResult MoveSpecial(int area, Vec3 from, Vec3 to, int hullNumber, SlideRules rules)
        {
            Open(SSpecial, "clip: special move");
            Arg(from, "special move from");
            Arg(to, "special move to");
            var mover = Area(area).Mover;
            var mine = mover.MoveSpecial(from, to, hullNumber, rules);
            Back(SSpecial);
            var flags = _in.S32();
            var theirFrom = _in.V();
            var theirTo = _in.V();
            var theirDirection = _in.V();
            var theirFloor = new FloorContact(_in.S32(), _in.V(), _in.F32());
            if (OldForcedAnswer())
            {
                // a version 2 stream forced this answer in its forced states; the C# is not compared there
                Count("special move: forced answer of a version 2 stream");
                return new SpecialMoveResult((Collision.MoveFlags)flags, theirTo, theirDirection, BspMover.NoPlane);
            }
            CountSpecial(mine, mover);
            if (mine.Direction is null)
            {
                // what a lost step leaves: the direction of the special move before it
                Count(_clip.SpecialDirection == default ? "special move: no step, g_vSpecialDir zero" : "special move: no step, g_vSpecialDir kept");
            }
            var direction = mine.Direction ?? _clip.SpecialDirection;
            var floor = mine.FloorPlane >= 0 ? new FloorContact(1, mover.Hull.Planes[mine.FloorPlane].Normal, mover.Hull.Planes[mine.FloorPlane].Distance) : _clip.Floor;
            if (flags != (int)mine.Flags) { throw new Mismatch($"special move flags: original {flags:X}, C# {(int)mine.Flags:X}"); }
            if (!SameVector(theirFrom, from)) { throw new Mismatch($"special move from: original {theirFrom}, C# {from}"); }
            if (!SameVector(theirTo, mine.To)) { throw new Mismatch($"special move to: original {theirTo}, C# {mine.To}"); }
            if (!SameVector(theirDirection, direction)) { throw new Mismatch($"special move g_vSpecialDir: original {theirDirection}, C# {direction}"); }
            if (theirFloor.Type != floor.Type) { throw new Mismatch($"special move g_floorType: original {theirFloor.Type}, C# {floor.Type}"); }
            if (!SameVector(theirFloor.Normal, floor.Normal)) { throw new Mismatch($"special move g_floorVec: original {theirFloor.Normal}, C# {floor.Normal}"); }
            if (!SameBits(theirFloor.Distance, floor.Distance)) { throw new Mismatch($"special move g_floorDist: original {theirFloor.Distance}, C# {floor.Distance}"); }
            return mine;
        }

        private void CountSpecial(SpecialMoveResult r, BspMover mover)
        {
            Count(r.Direction is null ? "special move: no step" : (r.Flags & Collision.MoveFlags.StartedInSolid) != 0 ? "special move: started in solid"
                : (r.Flags & Collision.MoveFlags.Hit) == 0 ? "special move: free" : "special move: hit");
            if ((r.Flags & Collision.MoveFlags.Floor) != 0) { Count("special move: floor"); }
            if ((r.Flags & Collision.MoveFlags.Steep) != 0) { Count("special move: steep"); }
            if ((r.Flags & Collision.MoveFlags.Wall) != 0) { Count("special move: wall"); }
            if ((r.Flags & Collision.MoveFlags.Hit) != 0 && (r.Flags & (Collision.MoveFlags.Floor | Collision.MoveFlags.Wall)) == 0) { Count("special move: other plane"); }
        }

        private ClipGlobals ReadClipGlobals(bool tadjbLast)
        {
            var floorType = _in.S32();
            var floorBsp = _in.S32();
            var floorDistance = _in.F32();
            var floorNormal = _in.V();
            var special = _in.V();
            var tadjb = tadjbLast ? _in.S32() : 0;
            return new ClipGlobals(new FloorContact(floorType, floorNormal, floorDistance), floorBsp, special, tadjb != 0);
        }

        public ClipResult Clip(Vec3 from, Vec3 to, bool slides, float stepUp, ClipOptions options, bool forceGround = false)
        {
            Open(SClip, "clip");
            Arg(from, "clip from");
            Arg(to, "clip to");
            ArgInt(slides ? 1 : 0, _in.U8(), "clip slides");
            ArgInt(forceGround ? 1 : 0, _in.S32(), "clip adjust");
            Arg(stepUp, "clip step up");
            var slope = _in.S32();
            if (_steerQuery && _depth == 0)
            {
                // a clip of the steering's floor probe, outside any move: g_SlopeCorrect is what the last move left (any creature's), so per call it is
                // the original's; free-running the C#'s own, a difference counted as an outside write
                if (_free && slope != (options.SlopeCorrect ? 1 : 0))
                {
                    Outside("g_SlopeCorrect at the steering's floor probe");
                }
                options = options with { SlopeCorrect = slope != 0 };
            }
            ArgInt(options.SlopeCorrect ? 1 : 0, slope, "clip g_SlopeCorrect");
            ArgInt(options.FakePlane ? 1 : 0, _in.S32(), "clip g_fakeplane");
            ArgInt(options.SpecialHit ? 1 : 0, _in.S32(), "clip g_bSpecialHit");
            var whole = _in.U8() != 0;
            var skipped = _in.S32();
            _interiors = _in.U8() != 0;
            _terrain = _in.U8() != 0;
            var before = ReadClipGlobals(true);
            if (whole)
            {
                // a forced state answered the whole clip (built states that reach the physics' branches); its inner seams did not run
                Count("clip answered whole (forced)");
                Back(SClip);
                var forcedResult = new ClipResult(_in.S32(), _in.V(), _in.S32(), _in.S32(), _in.S32(), _in.F32(), _in.V(), _in.V());
                _in.S32();
                _clipAfter = null;
                return forcedResult;
            }
            // per call the clip starts from the original's globals; free-running only from what code outside the chain wrote to them
            if (!_free || _clipAfter is not { } last)
            {
                before.Into(_clip);
            }
            else if (!last.SameBits(before))
            {
                before.Into(_clip);
                Outside("clip globals");
            }
            _clip.SkippedModel = skipped;
            var mine = _clip.Clip(from, to, slides, stepUp, options, forceGround);
            Back(SClip);
            var theirs = new ClipResult(_in.S32(), _in.V(), _in.S32(), _in.S32(), _in.S32(), _in.F32(), _in.V(), _in.V());
            var theirTadjb = _in.S32() != 0;
            var after = new ClipGlobals(new FloorContact(theirs.FloorType, theirs.FloorNormal, theirs.FloorDistance), theirs.FloorBsp, theirs.SpecialDirection, theirTadjb);
            _clipAfter = after;
            CountClip(theirs);
            var differs = ClipDifference(theirs, theirTadjb, mine);
            if (differs is not null)
            {
                after.Into(_clip);
                _clip.ClipFlags = theirs.ClipFlags;
                throw new Mismatch(differs);
            }
            return _free ? mine : theirs;
        }

        private void CountClip(ClipResult r)
        {
            Count((r.Returned & 3) switch { 1 => "clip: in an interior", 2 => "clip: outside, to an interior's rectangle", _ => "clip: no interior" }
                + ((r.Returned & 4) != 0 ? ", blocked" : "") + ((r.Returned & 8) != 0 ? ", wall" : ""));
            if (r.ClipFlags == 2 && _terrain)
            {
                Count("clip: stood on the ground");
            }
        }

        private string? ClipDifference(ClipResult theirs, bool theirTadjb, ClipResult mine)
        {
            if (theirs.Returned != mine.Returned) { return $"clip returned: original {theirs.Returned}, C# {mine.Returned}"; }
            if (!SameVector(theirs.End, mine.End)) { return $"clip end: original {theirs.End}, C# {mine.End}"; }
            if (theirs.ClipFlags != mine.ClipFlags) { return $"clip g_clipflags: original {theirs.ClipFlags:X}, C# {mine.ClipFlags:X}"; }
            if (theirs.FloorType != mine.FloorType) { return $"clip g_floorType: original {theirs.FloorType}, C# {mine.FloorType}"; }
            if (theirs.FloorBsp != mine.FloorBsp) { return $"clip g_floorBSP: original {theirs.FloorBsp}, C# {mine.FloorBsp}"; }
            if (!SameBits(theirs.FloorDistance, mine.FloorDistance)) { return $"clip g_floorDist: original {theirs.FloorDistance}, C# {mine.FloorDistance}"; }
            if (!SameVector(theirs.FloorNormal, mine.FloorNormal)) { return $"clip g_floorVec: original {theirs.FloorNormal}, C# {mine.FloorNormal}"; }
            if (!SameVector(theirs.SpecialDirection, mine.SpecialDirection)) { return $"clip g_vSpecialDir: original {theirs.SpecialDirection}, C# {mine.SpecialDirection}"; }
            return theirTadjb != _clip.GroundChanged ? $"clip tadjb_value: original {theirTadjb}, C# {_clip.GroundChanged}" : null;
        }

        private bool SameVector(Vec3 a, Vec3 b) => SameBits(a.X, b.X) && SameBits(a.Y, b.Y) && SameBits(a.Z, b.Z);

        public Vec3 ToModel(int bsp, Vec3 point)
        {
            Open(SToModel, "to model");
            Arg(point, "to model point");
            Back(SToModel);
            var theirs = _in.V();
            var mine = Area(bsp).ToBsp(point);
            return SameVector(theirs, mine) ? mine : throw new Mismatch($"World2BspTrans: original {theirs}, C# {mine}");
        }

        public Vec3 ToWorld(int bsp, Vec3 point)
        {
            Open(SToWorld, "to world");
            Arg(point, "to world point");
            Back(SToWorld);
            var theirs = _in.V();
            var mine = Area(bsp).ToWorld(point);
            return SameVector(theirs, mine) ? mine : throw new Mismatch($"Bsp2WorldTrans: original {theirs}, C# {mine}");
        }
    }
}
