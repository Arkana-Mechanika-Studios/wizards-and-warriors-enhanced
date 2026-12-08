namespace WW.Core.Events;

/// <summary>One record of the saved segment's entity part: where an entity of a BSP stands, and its nav point's state.</summary>
/// <param name="Bsp">The BSP slot.</param>
/// <param name="Entity">The entity's number in the BSP.</param>
/// <param name="Position">How far the entity has moved (an angle for a turning one).</param>
/// <param name="NavPoint">The nav point's index in the BSP's table, 0 none.</param>
/// <param name="Blocked">The nav point is closed (bit 0 of its flags): 1, else 0.</param>
// orig: SegWrite_EntData_ (segwrite.c): the file's five words
public readonly record struct EntityRecord(int Bsp, int Entity, float Position, int NavPoint, int Blocked);

/// <summary>What the entity part's writer needs that is not the event code: a nav point's flag, and the file's writing.</summary>
// orig: _bspListBSP nav table (BSPFILE +0x7C94, 44-byte entries, flags +0x1C), SegWrite_EntData_ (segwrite.c)
public interface ISegmentEntitySeams
{
    /// <summary>Whether a BSP's nav point (by index) has bit 0 of its flags set.</summary>
    bool NavPointBlocked(int bsp, int index);

    /// <summary>One entity's record is written to the file (and counted in the segment's header).</summary>
    // orig: SegWrite_EntData_ (segwrite.c)
    void WriteEntity(EntityRecord record);
}

/// <summary>
/// The saved segment's entity part: every door, lift or turning part the level's event routines move, in the order the routines name them, with how far it has
/// moved and whether its nav point is closed. A routine is read until its END; the instructions that name entities are OPENDOOR, CLOSEDOOR, MOVEENTITY (one
/// entity each) and the two double doors' (two).
/// </summary>
// orig: SegWrite_BSPEntityData_ (events.c); as the original behaves; read back by SegRead_BSPEntityData_ (segwrite.c)
public sealed class SegmentEntities(EventWorld w, ISegmentEntitySeams seams)
{
    private const int KeysPerBsp = 100000, Hull = 1, ReadMode = 2;
    private const int EntityOperand = 0, SecondEntityOperand = 2, NavOperand = 4, DoubleNavOperand = 6;

    /// <summary>Writes the entity records of every trigger's routine.</summary>
    // orig: SegWrite_BSPEntityData_ (events.c); its ftell and the header's count are the file's: the seam's
    // C: an instruction's length is its operand count, plus 4 bytes for a queued one or one of the 17 with a jump target
    public void Write()
    {
        for (var t = 1; t < w.Triggers.Length; t++)
        {
            var trigger = w.Triggers[t];
            var code = w.Code;
            var at = trigger.Code;
            var done = false;
            while (!done)
            {
                var word = code.Word(at);
                var queued = (word & EventMachine.QueuedBit) != 0;
                var op = word & ~EventMachine.QueuedBit;
                var args = at + 4;
                var next = args + 2 * code.Signed(at + 2) + (queued ? 4 : 0);
                switch (op)
                {
                    case EventOp.End:
                        done = true;
                        break;
                    case EventOp.Goto or EventOp.IfState or 0x1E or 0x2B or 0x2C or 0x32 or 0x33 or 0x3C or 0x43 or 0x51 or 0x55:
                        next += 4;
                        break;
                    case EventOp.OpenDoor or EventOp.CloseDoor or EventOp.MoveEntity:
                        One(trigger.Data, args);
                        break;
                    case EventOp.OpenDouble or EventOp.CloseDouble:
                        Two(trigger.Data, args);
                        break;
                }
                at = next;
            }
        }
    }

    // one entity: where it stands, its nav point, and whether that is closed
    private void One(int[] data, int args)
    {
        var (bsp, entity) = Split(data[w.Code.Signed(args + EntityOperand)]);
        var nav = data[w.Code.Signed(args + NavOperand)];
        if (!w.Seams.BspLoaded(bsp))
        {
            return;
        }
        var move = w.Seams.MoveEntity(bsp, entity, 0f, Hull, ReadMode);
        nav = NavOf(bsp, nav, out var blocked);
        seams.WriteEntity(new EntityRecord(bsp, entity, move.Position, nav, blocked));
    }

    // a double door: the first entity with the pair's nav point, then the second entity with none
    private void Two(int[] data, int args)
    {
        var (bsp, entity) = Split(data[w.Code.Signed(args + EntityOperand)]);
        var second = data[w.Code.Signed(args + SecondEntityOperand)] % KeysPerBsp;
        var nav = data[w.Code.Signed(args + DoubleNavOperand)];
        if (!w.Seams.BspLoaded(bsp))
        {
            return;
        }
        var move = w.Seams.MoveEntity(bsp, entity, 0f, Hull, ReadMode);
        nav = NavOf(bsp, nav, out var blocked);
        seams.WriteEntity(new EntityRecord(bsp, entity, move.Position, nav, blocked));
        move = w.Seams.MoveEntity(bsp, second, 0f, Hull, ReadMode);
        seams.WriteEntity(new EntityRecord(bsp, second, move.Position, 0, 0));
    }

    private static (int Bsp, int Entity) Split(int key) => (key / KeysPerBsp, key % KeysPerBsp);

    // the nav point's index in the BSP's table (ids above 0 only), and whether it is closed
    private int NavOf(int bsp, int nav, out int blocked)
    {
        blocked = 0;
        if (nav > 0)
        {
            nav = w.Seams.NavPointIndex(bsp, nav);
        }
        if (nav > 0 && seams.NavPointBlocked(bsp, nav))
        {
            blocked = 1;
        }
        return nav;
    }
}
