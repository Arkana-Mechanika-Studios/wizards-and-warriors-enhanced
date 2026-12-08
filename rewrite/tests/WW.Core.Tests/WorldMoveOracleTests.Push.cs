using WW.Core.Collision;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Tests;

// The push code, now the C#'s (stateful-chain.md, second round): each call it makes is compared where it happens, as the stream recorded it inside PushObjects_.
public sealed partial class WorldMoveOracleTests
{
    private const byte SStop = 21, SMount = 22;

    private sealed partial class Replay
    {
        public void Push(WorldObject moving, Vec3 by, WorldMover mover)
        {
            Open(SPush, "push");
            Arg(by, "push by");
            var found = _in.State();
            if (!CompareAfter((uint)CurrentFrame, moving, found, null, 0, 0))
            {
                if (Environment.GetEnvironmentVariable("WW_EXPLAIN") == "1" && _explained++ < 6)
                {
                    Tally.Note($"frame {CurrentFrame} before push of {moving.ObjectTag:X8}: entered with {EnterFlags:X}, mine {moving.ObjectFlags:X}, found {found.Object.ObjectFlags:X}");
                }
                Field("state before a push");
            }
            if (_builtCall)
            {
                // a forced state skips the push in the original: nothing to run, and the state stays as found
                Back(SPush);
                _in.State();
                return;
            }
            var flagsBefore = moving.ObjectFlags;
            Pusher.Push(moving, by, mover);
            Back(SPush);
            var after = _in.State();
            if (Environment.GetEnvironmentVariable("WW_EXPLAIN") == "1" && after.Object.ObjectFlags != moving.ObjectFlags && _explained++ < 5)
            {
                Tally.Note($"frame {CurrentFrame} push of {moving.ObjectTag:X8}: flags found {found.Object.ObjectFlags:X} mine before {flagsBefore:X} mine after {moving.ObjectFlags:X} original after {after.Object.ObjectFlags:X}");
            }
            var tag = $"frame {CurrentFrame} tag {moving.ObjectTag:X8} after the push";
            if (!SameV(after.Object.Position, moving.Position, "push: position", tag) | !SameV(after.Object.CollisionBase, moving.CollisionBase, "push: collision_base", tag)
                | !SameI(after.Object.ObjectFlags, moving.ObjectFlags, "push: object_flags", tag) | !SameI(after.PushList, PushHead(), "push: push_list", tag)
                | (after.Object.Creature is { } c && !SameV(c.Position, moving.Creature!.Position, "push: creature pos", tag)))
            {
                throw new Mismatch("the push left the mover otherwise");
            }
        }

        public ObjectHit Stop(WorldObject moving, Vec3 baseBefore, bool onTile)
        {
            Open(SStop, "push: object stop");
            Arg(baseBefore, "object stop base before");
            Arg(moving.CollisionBase, "object stop base");
            ArgInt(onTile ? 1 : 0, _in.U8(), "object stop on tile");
            ArgInt(_addressOf.GetValueOrDefault(moving), _in.U32(), "object stop: which object");
            var collider = Collider;
            (collider.LandedOnTop, collider.HitFromBelow) = (_in.S32() != 0, _in.S32() != 0);
            collider.ClipPad = new HullBox(_in.V(), _in.V());
            var mine = collider.Stop(moving, baseBefore, onTile);
            Back(SStop);
            var theirs = (Result: _in.S32(), Base: _in.V(), Top: _in.S32() != 0, Bottom: _in.S32() != 0);
            Count(mine switch { 0 => "push: object stop: nothing", ObjectCollider.HitWall => "push: object stop: a wall tile", _ => "push: object stop: an object" });
            if (theirs.Result != mine || !SameVector(theirs.Base, moving.CollisionBase) || theirs.Top != collider.LandedOnTop || theirs.Bottom != collider.HitFromBelow)
            {
                var text = $"object stop: original {theirs.Result:X} at {theirs.Base}, C# {mine:X} at {moving.CollisionBase}";
                (collider.LandedOnTop, collider.HitFromBelow) = (theirs.Top, theirs.Bottom);
                moving.CollisionBase = theirs.Base;
                throw new Mismatch(text);
            }
            return new ObjectHit(mine, moving.CollisionBase, collider.LandedOnTop, collider.HitFromBelow);
        }

        public void Mount(int slot, short mount)
        {
            Open(SMount, "push: mount");
            ArgInt(slot, _in.S32(), "mount slot");
            ArgInt(mount, _in.S32(), "mount word");
            Back(SMount);
        }

        // world_move_ from inside the push: the nested enter and exit records, compared as the outer ones are
        public void MoveFromPush(MoveRequest request, WorldMover mover)
        {
            if (_in.Peek != RecordEnter)
            {
                throw new Mismatch("the C# moved a stack item where the original did not");
            }
            Count("push: a stack item moved");
            _in.U8();
            var frame = _in.U32();
            ArgInt(_addressOf.GetValueOrDefault(request.Object), _in.U32(), "stack move: which object");
            Arg(request.OldPosition, "stack move: old position");
            _in.U32();
            Arg(request.Radius, "stack move: radius");
            ArgInt(request.Mode, _in.U8(), "stack move: mode");
            _in.At += 3 + 12 + 8;
            var before = _in.State();
            _in.At += 16;
            if (_in.Version >= 6)
            {
                BowCornersAtEntry(_in.S32(), _in.S32());
            }
            if (_in.Version >= 7)
            {
                var card = _in.S32();
                _lighting = new RegistryLighting(_in.S32(), card != 0);
            }
            if (!CompareAfter(frame, request.Object, before, null, 0, 0))
            {
                throw new Mismatch("the stack item was otherwise before its move");
            }
            _depth++;
            try
            {
                mover.Move(request, mover.Frame);
            }
            finally
            {
                _depth--;
            }
            if (_in.Peek != RecordExit)
            {
                throw new Mismatch("the original called a seam the C# did not, in a stack item's move");
            }
            _in.U8();
            _in.At += 36;
            var wall = _in.S32();
            var hit = _in.S32();
            var after = _in.State();
            if (!CompareAfter(frame, request.Object, after, request, wall, hit))
            {
                throw new Mismatch("a stack item's move differs");
            }
            // its next own move compares with this state: what changed since was written outside the chain
            _lastAfter[_addressOf.GetValueOrDefault(request.Object)] = after;
        }
    }
}
