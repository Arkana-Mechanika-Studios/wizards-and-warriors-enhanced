using WW.Core.Camera;
using WW.Core.Collision;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Walking;

namespace WW.Core.Tests;

/// <summary>
/// The view camera and the straight line are C#. <see cref="ViewCamera"/> is compared at PCToCam_'s boundary (R_CAMERA), <see cref="StraightLine"/> at CameraHit_'s
/// (R_LINE) and at the walking AI's and the orders' own seams for it. World queries answer from the C#'s own level, without seam records.
/// </summary>
public sealed partial class WorldMoveOracleTests
{
    private const byte RecordCamera = 51, RecordCameraExit = 52, RecordCameraBuilt = 53, RecordLine = 54, RecordLineExit = 55, RecordLineBuilt = 56;

    private sealed partial class Replay : IViewSeams
    {
        /// <summary>The level as the camera and the line ask it: straight from the C#, no seam records.</summary>
        private sealed class LiveLevel(Replay r) : IClipLevel, IStraightLineLevel
        {
            public bool HasInteriors => r._interiors;
            public bool HasTerrain => r._terrain;
            public TerrainTiles? Terrain => r._levels.Terrain;
            TerrainTiles IStraightLineLevel.Terrain => r.Terrain!;
            public int AreaAt(Vec3 position) => r.Interiors.AreaAt(position);
            public int AreaBoundsAt(Vec3 position) => r.Interiors.TerrainInteriorAt(position);
            public BspArea Area(int index) => r.Area(index);
            public Vec3 ClipToBounds(int area, Vec3 inside, Vec3 outside) => InteriorSight.ClipToBounds(r.Interiors.Interiors[area].Tiles, inside, outside);
            public IReadOnlyList<TurningObject> TurningNear(Vec3 point) => r.Turning.Gather(point);
            public TurningPass? PassTurningObjects(WorldClip clip, Vec3 from, Vec3 start, Vec3 to, float stepUp, bool slides, byte flags, SlideRules rules) =>
                r.Turning.Pass(clip, from, start, to, stepUp, slides, flags, rules);
            public SpecialMoveResult MoveSpecial(int area, Vec3 from, Vec3 to, int hullNumber, SlideRules rules) => r.Area(area).Mover.MoveSpecial(from, to, hullNumber, rules);
        }

        private readonly record struct CameraRecord(Vec3 Position, Mat3 Orientation, Mat3 View, Vec3 Angles);

        private LiveLevel? _liveLevel;
        private WorldClip? _liveClipField;
        private StraightLine? _lineField;
        private ViewCamera? _viewField;
        private CameraState? _mainCamera;
        private readonly Dictionary<uint, CameraState> _cameras = [];

        private LiveLevel Live => _liveLevel ??= new LiveLevel(this);
        private WorldClip LiveClip => _liveClipField ??= new WorldClip(Live);
        private StraightLine Line => _lineField ??= new StraightLine(Live, LiveClip);
        private ViewCamera View => _viewField ??= new ViewCamera(_world, _motion, TrigTables.Game, LiveClip, Live, this);

        void IViewSeams.RemoteView(CameraState camera, Creature man) => Count("camera: third person (DORMANT seam)");

        void IViewSeams.SmartView(CameraState camera, Creature man) => Count("camera: smart camera (DORMANT seam)");

        private void ForgetCameras()
        {
            _cameras.Clear();
            _mainCamera = null;
        }

        private CameraRecord ReadCamera()
        {
            Mat3 M() => new(_in.F32(), _in.F32(), _in.F32(), _in.F32(), _in.F32(), _in.F32(), _in.F32(), _in.F32(), _in.F32());
            var position = _in.V();
            var orientation = M();
            var view = M();
            return new CameraRecord(position, orientation, view, _in.V());
        }

        private static void Take(CameraState c, CameraRecord r) => (c.Position, c.Orientation, c.View, c.Angles) = (r.Position, r.Orientation, r.View, r.Angles);

        private bool SameM(Mat3 a, Mat3 b, string name, string tag) =>
            SameV(new(a.M00, a.M01, a.M02), new(b.M00, b.M01, b.M02), name + "[0]", tag) & SameV(new(a.M10, a.M11, a.M12), new(b.M10, b.M11, b.M12), name + "[1]", tag) & SameV(new(a.M20, a.M21, a.M22), new(b.M20, b.M21, b.M22), name + "[2]", tag);

        // ---- R_CAMERA: PCToCam_ ----

        private void CameraCall()
        {
            var built = _in.U8() == RecordCameraBuilt;
            var frame = _in.U32();
            var slot = _in.S32();
            var address = _in.U32();
            var isMain = _in.U8() != 0;
            _interiors = _in.U8() != 0;
            _terrain = _in.U8() != 0;
            var viewOwn = _in.S32() != 0;
            var smart = _in.S32() != 0;
            var seconds = _in.F32();
            var run = _in.U8() != 0;
            int bob = _in.S32(), left = _in.S32(), right = _in.S32();
            float lastBase = _in.F32(), catchSpeed = _in.F32();
            var entry = ReadCamera();
            var rotation = _in.V();
            var man = MemberRecord.Read(_in);
            var mount = _in.U8() != 0 ? MemberRecord.Read(_in) : null;
            if (built && _free)
            {
                ReadCameraExit(out _, out _, out _, out _);
                return;
            }
            var ok = true;
            var known = _cameras.TryGetValue(address, out var camera);
            camera ??= new CameraState();
            _cameras[address] = camera;
            if (isMain)
            {
                _mainCamera = camera;
            }
            WorldObject? o = null;
            var keep = built ? KeepBody(man) : default;
            try
            {
                o = TakeMember(man, "view man");
                if (mount is not null)
                {
                    TakeMember(mount, "view mount");
                }
                var own = _free && !built && known;
                if (own)
                {
                    // only the matrix's [1][1] is read before it is written; anything else may have been set by code that is not C#
                    camera.Orientation = In(camera.Orientation, entry.Orientation, "view orientation at entry");
                }
                else
                {
                    Take(camera, entry);
                    View.LastBase = lastBase;
                    View.CatchSpeed = catchSpeed;
                }
                (_body.Bob, _body.Left, _body.Right) = (InI(_body.Bob, bob, "g_it_bob"), InI(_body.Left, left, "g_it_left"), InI(_body.Right, right, "g_it_right"));
                if (slot < PartyMotion.Members)
                {
                    _motion.CameraRotation[slot] = In(_motion.CameraRotation[slot], rotation, "PCCamRotation");
                }
                CountView(built, viewOwn, mount, Interiors.AreaAt(man.Position with { Y = (float)((double)man.Position.Y + 1536.0) }));
                View.Update(o, slot, camera, _body, new ViewFrame(seconds, run, viewOwn, smart));
                if (!built)
                {
                    _viewAt = camera.Position;
                }
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException)
            {
                ok = false;
                PartyMismatch(frame, "view", e);
            }
            ReadCameraExit(out var after, out var baseAfter, out var catchAfter, out var visible);
            var tag = $"frame {frame} view{(built ? " (built)" : "")}";
            if (viewOwn)
            {
                // the two modes no play reaches: their result is taken
                Take(camera, after);
            }
            else if (ok)
            {
                ok &= SameV(after.Position, camera.Position, "camera pos", tag) & SameM(after.Orientation, camera.Orientation, "camera orient", tag)
                    & SameM(after.View, camera.View, "camera matrix", tag) & SameV(after.Angles, camera.Angles, "camera angle", tag)
                    & SameF(baseAfter, View.LastBase, "g_fLastCamBase", tag) & SameF(catchAfter, View.CatchSpeed, "g_fCamCatchSpeed", tag)
                    & SameI(visible, o!.Visible, "camera man visible", tag);
            }
            PartyOutcome(frame, ok, built);
            if (built)
            {
                RestoreBody(keep, man);
            }
            else if (!ok && _free)
            {
                Take(camera, after);
                View.LastBase = baseAfter;
                View.CatchSpeed = catchAfter;
            }
        }

        private void ReadCameraExit(out CameraRecord camera, out float lastBase, out float catchSpeed, out byte visible)
        {
            if (_in.U8() != RecordCameraExit)
            {
                throw new InvalidDataException("harness: R_CAMERA without its exit at " + _in.At);
            }
            camera = ReadCamera();
            lastBase = _in.F32();
            catchSpeed = _in.F32();
            visible = _in.U8();
        }

        private void CountView(bool built, bool viewOwn, MemberRecord? mount, int area)
        {
            var side = built ? "built " : "";
            Count("camera: " + side + (viewOwn ? "other mode" : mount is not null ? "riding or carried" : "standing") + (area == -1 ? ", outdoors" : ", in an interior"));
        }

        // ---- R_LINE: CameraHit_ ----

        private void LineCall()
        {
            var built = _in.U8() == RecordLineBuilt;
            var frame = _in.U32();
            _interiors = _in.U8() != 0;
            _terrain = _in.U8() != 0;
            var slides = _in.U8() != 0;
            var hull = _in.S32();
            var from = _in.V();
            var to = _in.V();
            bool slope = _in.S32() != 0, fake = _in.S32() != 0;
            var skip = _in.S32();
            var floor = ReadFloor();
            if (built && _free)
            {
                ReadLineExit(out _, out _, out _);
                ReadFloor();
                return;
            }
            var ok = true;
            var result = 0;
            var end = to;
            try
            {
                (LiveClip.Floor, LiveClip.FloorBsp, LiveClip.SkippedModel) = (new FloorContact(floor.Type, floor.Normal, floor.Distance), floor.Bsp, skip);
                result = Line.Hit(from, ref end, slides, hull, new SlideRules(skip, slope, fake));
                CountLine(built, slides, hull, result, from, to);
            }
            catch (Exception e) when (e is Mismatch or KeyNotFoundException or InvalidOperationException or NullReferenceException or IndexOutOfRangeException)
            {
                ok = false;
                PartyMismatch(frame, "line", e);
            }
            ReadLineExit(out var endAfter, out var resultAfter, out var clipFlags);
            var f = ReadFloor();
            var tag = $"frame {frame} line{(built ? " (built)" : "")} from {from} to {to} hull {hull} slides {slides}";
            if (ok)
            {
                ok &= SameV(endAfter, end, "line end", tag) & SameI(resultAfter, result, "line result", tag) & SameI(clipFlags, LiveClip.ClipFlags, "g_clipflags", tag)
                    & SameI(f.Type, LiveClip.Floor.Type, "g_floorType", tag) & SameF(f.Distance, LiveClip.Floor.Distance, "g_floorDist", tag) & SameV(f.Normal, LiveClip.Floor.Normal, "g_floorVec", tag);
            }
            PartyOutcome(frame, ok, built);
        }

        private readonly record struct FloorRecord(int Type, int Bsp, float Distance, Vec3 Normal);

        private FloorRecord ReadFloor() => new(_in.S32(), _in.S32(), _in.F32(), _in.V());

        private void ReadLineExit(out Vec3 end, out int result, out int clipFlags)
        {
            if (_in.U8() != RecordLineExit)
            {
                throw new InvalidDataException("harness: R_LINE without its exit at " + _in.At);
            }
            end = _in.V();
            result = _in.S32();
            clipFlags = _in.S32();
        }

        private void CountLine(bool built, bool slides, int hull, int result, Vec3 from, Vec3 to)
        {
            var side = built ? "line built: " : "line: ";
            Count(side + (slides ? "slides" : "moves") + ", hull " + hull);
            Count(side + "result " + result);
            int a = Interiors.AreaAt(from), b = Interiors.AreaAt(to);
            Count(side + (a == -1 ? (b == -1 ? "outdoors" : "into an interior") : b == -1 ? "out of an interior" : a == b ? "inside one interior" : "two interiors"));
        }

        /// <summary>The line of the walking AI's and the orders' own seams: hull 1, the plain move.</summary>
        private int SeamLine(Vec3 from, ref Vec3 to)
        {
            LiveClip.SkippedModel = -1;
            return Line.Hit(from, ref to, false, WorldClip.Hull, default);
        }
    }
}
