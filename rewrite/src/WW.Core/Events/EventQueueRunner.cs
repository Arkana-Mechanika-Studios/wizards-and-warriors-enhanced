namespace WW.Core.Events;

/// <summary>
/// Each frame, gives every queued instruction its turn, oldest first: a door moves a step along its track (two doors together for a double), a delay counts
/// down, an entity moves a distance. One that is done goes on with its routine; a door that met something turns back and tries again.
/// </summary>
// orig: ProcessEventQueue_ (events.c)
// as the original behaves; tests: EventAdapters (function tests)
public sealed class EventQueueRunner(EventWorld w, EventMachine machine)
{
    /// <summary>The first operand's key names BSP slot key / 100,000 and entity key % 100,000.</summary>
    public const int KeysPerBsp = 100000;

    private const int Forward = 1, Back = 0;
    private const int HullOfDoors = 1;
    private const int TurnedBack = 31, SoundStarted = 30;

    private const int CrusherSpoke = 2, CrusherBsp = 2, CrusherEntity = 17;

    /// <summary>One frame of the queue. The links are copied first: an instruction that ends unlinks itself, and the walk stops when the next one is gone.</summary>
    // orig: ProcessEventQueue_ (events.c); _qSaveNext (events.c) is the copy
    public void Frame()
    {
        var q = w.Queue;
        var next = (short[])q.Next.Clone();
        var n = q.Head;
        while (n != EventQueue.None)
        {
            var following = (int)next[n];
            var e = q.Events[n];
            if (!e.Active)
            {
                following = EventQueue.None;        // the original's debug message: a free slot in the queue
            }
            else
            {
                Turn(n, e);
            }
            if (following != EventQueue.None && !q.Events[following].Active)
            {
                following = EventQueue.None;
            }
            n = following;
        }
    }

    private void Turn(int n, QueuedEvent e)
    {
        var c = w.Code;
        var op = c.Word(e.Code);
        if ((op & EventMachine.QueuedBit) == 0)
        {
            throw new InvalidOperationException("DEEP6: ERROR - Non-Queue Event in Queue");
        }
        var operands = e.Code + 4;
        switch (op & ~EventMachine.QueuedBit)
        {
            case EventOp.OpenDoor:
                Door(n, e, operands, Forward);
                break;
            case EventOp.CloseDoor:
                Door(n, e, operands, Back);
                break;
            case EventOp.Delay:
                if (!e.TimerStarted)
                {
                    e.TimerStarted = true;
                    e.Timer = e.Data[c.Signed(operands)];
                }
                if (e.Timer > w.FrameMs)
                {
                    e.Timer -= w.FrameMs;
                }
                else
                {
                    machine.Done(n, e.Code);
                }
                break;
            case EventOp.OpenDouble:
                DoubleDoor(n, e, operands, Forward);
                break;
            case EventOp.CloseDouble:
                DoubleDoor(n, e, operands, Back);
                break;
            case EventOp.MoveEntity:
                Distance(n, e, operands);
                break;
            default:
                throw new InvalidOperationException($"DEEP6: QEVENT CMD ERROR ({(short)(op & ~EventMachine.QueuedBit)})");
        }
    }

    // OPENDOOR / CLOSEDOOR: key, speed, nav point, sound. The first leg runs in its own direction; a leg that ends at its end frees or blocks the nav point.
    // A door that met something turns back (data[31] set); at the end of the way back it tries again.
    private void Door(int n, QueuedEvent e, int at, int direction)
    {
        var d = e.Data;
        var c = w.Code;
        var key = d[c.Signed(at)];
        var step = Step(d[c.Signed(at + 2)]);
        var nav = d[c.Signed(at + 4)];
        var sound = d[c.Signed(at + 6)];
        var bsp = key / KeysPerBsp;
        var entity = key % KeysPerBsp;
        if (!w.Seams.BspLoaded(bsp))
        {
            return;
        }
        var back = d[TurnedBack] != 0;
        var mode = back ? 1 - direction : direction;
        var move = w.Seams.MoveEntity(bsp, entity, step, HullOfDoors, mode);
        w.Seams.EntitySound(bsp, entity, sound, 0, n);
        if (ReachedEnd(move, mode))
        {
            nav = MarkNav(bsp, nav, blocked: mode == Back);
            w.Seams.TellEntityMove(bsp, entity, move.Position, nav, mode == Back ? 1 : 0);
            w.Seams.EntitySound(bsp, entity, sound, 1, n);
            if (!back)
            {
                machine.Done(n, e.Code);
            }
            else
            {
                d[TurnedBack] = 0;
                d[SoundStarted] = 0;
            }
            return;
        }
        w.Seams.TellEntityMove(bsp, entity, move.Position, 0, 0);
        if (move.Stopped)
        {
            d[TurnedBack] = back ? 0 : 1;
            d[SoundStarted] = 0;
        }
    }

    // OPENDBL / CLOSEDBL: key A, key B (B's BSP is A's), speed, nav point, sound. B follows A in the same step; when A is stopped, B does not move.
    private void DoubleDoor(int n, QueuedEvent e, int at, int direction)
    {
        var d = e.Data;
        var c = w.Code;
        var keyA = d[c.Signed(at)];
        var entityB = d[c.Signed(at + 2)] % KeysPerBsp;
        var step = Step(d[c.Signed(at + 4)]);
        var nav = d[c.Signed(at + 6)];
        var sound = d[c.Signed(at + 8)];
        var bsp = keyA / KeysPerBsp;
        var entityA = keyA % KeysPerBsp;
        if (!w.Seams.BspLoaded(bsp))
        {
            return;
        }
        var back = d[TurnedBack] != 0;
        var mode = back ? 1 - direction : direction;
        var move = w.Seams.MoveEntity(bsp, entityA, step, HullOfDoors, mode);
        w.Seams.EntitySound(bsp, entityA, sound, 0, n);
        if (ReachedEnd(move, mode))
        {
            nav = MarkNav(bsp, nav, blocked: mode == Back);
            w.Seams.TellEntityMove(bsp, entityA, move.Position, nav, mode == Back ? 1 : 0);
            var moveB = w.Seams.MoveEntity(bsp, entityB, step, HullOfDoors, mode);
            w.Seams.TellEntityMove(bsp, entityB, moveB.Position, 0, 0);
            w.Seams.EntitySound(bsp, entityA, sound, 1, n);
            if (!back)
            {
                machine.Done(n, e.Code);
            }
            else
            {
                d[TurnedBack] = 0;
                d[SoundStarted] = 0;
            }
            return;
        }
        w.Seams.TellEntityMove(bsp, entityA, move.Position, 0, 0);
        if (!move.Stopped)
        {
            var moveB = w.Seams.MoveEntity(bsp, entityB, step, HullOfDoors, mode);
            w.Seams.TellEntityMove(bsp, entityB, moveB.Position, 0, 0);
            if (!moveB.Stopped)
            {
                return;
            }
        }
        d[TurnedBack] = back ? 0 : 1;
        d[SoundStarted] = 0;
    }

    // MOVEENTITY: key, speed, nav point, limit, then the indexes of two data words (the distance so far, the direction: 1 back), and the sound.
    // It ends at the end of its track or once the distance (counted in raw speed, not in steps) reaches the limit.
    private void Distance(int n, QueuedEvent e, int at)
    {
        var d = e.Data;
        var c = w.Code;
        var key = d[c.Signed(at)];
        var speed = d[c.Signed(at + 2)];
        var step = Step(speed);
        var nav = d[c.Signed(at + 4)];
        var limit = d[c.Signed(at + 6)];
        int counter = c.Signed(at + 8), heading = c.Signed(at + 10);
        var sound = d[c.Signed(at + 12)];
        var bsp = key / KeysPerBsp;
        var entity = key % KeysPerBsp;
        if (!w.Seams.BspLoaded(bsp))
        {
            return;
        }
        var mode = d[heading] == 0 ? Forward : Back;
        var move = w.Seams.MoveEntity(bsp, entity, step, HullOfDoors, mode);
        w.Seams.EntitySound(bsp, entity, sound, 0, n);
        if (ReachedEnd(move, mode))
        {
            if (mode == Back && w.States.Spoke == CrusherSpoke && bsp == CrusherBsp && entity == CrusherEntity)
            {
                w.Seams.CrushProps();
            }
            d[counter] = 0;
            d[heading] = mode == Forward ? 1 : 0;
            nav = MarkNav(bsp, nav, blocked: mode == Back);
            w.Seams.TellEntityMove(bsp, entity, move.Position, nav, mode == Back ? 1 : 0);
            w.Seams.EntitySound(bsp, entity, sound, 1, n);
            machine.Done(n, e.Code);
            return;
        }
        // BUG D-Q14/G13 (fixed in both modes, RuleSwitches.Notes): the original counts the distance in raw speed once a frame while the step is timed, so on a
        // short frame a command moves its door a fraction of the design's way (a sixth at 144 Hz); on a short frame the count is made once a design frame
        if (CountsThisFrame(e))
        {
            d[counter] += speed;
        }
        if (limit <= d[counter])
        {
            d[counter] = 0;
            machine.Done(n, e.Code);
        }
        else if (move.Stopped)
        {
            d[heading] = mode == Forward ? 1 : 0;
            d[SoundStarted] = 0;
        }
        w.Seams.TellEntityMove(bsp, entity, move.Position, 0, 0);
    }

    // whether a MOVEENTITY counts its speed this frame: always on a frame of the design's length or more (the original), else once per design frame of time
    // new: the design frame's pace (D-Q14, G13: fixed in both modes); EventWorld.ShortFrame
    private bool CountsThisFrame(QueuedEvent e)
    {
        if (!w.ShortFrame)
        {
            e.PacedMs = 0;
            return true;
        }
        e.PacedMs += w.FrameMs;
        if (e.PacedMs < EventWorld.DesignFrameMs)
        {
            return false;
        }
        e.PacedMs -= EventWorld.DesignFrameMs;
        return true;
    }

    // a forward move ends at the far end (the sign bit), a move back at the near end
    private static bool ReachedEnd(EntityMove move, int mode) =>
        mode == Forward ? move.Flags < 0 : (move.Flags & DoorMover.ReachedNear) != 0;

    // C: fild speed; fild g_frameMS; fmul; fild gUPDFreq; fdiv; fstp float, in the 53-bit word
    private float Step(int speed) => (float)((double)speed * w.FrameMs / w.UpdateRate);

    // the nav point's id to its index; then its bit 0: set when a door closes on it, cleared when one opens
    private int MarkNav(int bsp, int nav, bool blocked)
    {
        if (nav > 0)
        {
            nav = w.Seams.NavPointIndex(bsp, nav);
        }
        if (nav > 0)
        {
            w.Seams.MarkNavPoint(bsp, nav, blocked);
        }
        return nav;
    }
}
