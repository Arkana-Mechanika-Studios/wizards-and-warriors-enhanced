namespace WW.Core.Events;

/// <summary>The level's event code: the routines of <c>EVENTS.COD</c> as 16-bit words, addressed as the original addresses them, by byte offset.</summary>
/// <remarks>An instruction is a word of opcode (bit 15: queued), a word of operand count, one word per operand (an index into the trigger's data), and for a
/// jump or a queued instruction a 32-bit target, low word first. Every instruction starts at an even offset.</remarks>
// orig: _evcode (events.c); read whole by EventLoadCode_ (events.c)
public sealed class EventCode(ushort[] words)
{
    /// <summary>Size in bytes for bounded inspection of a trigger's instructions.</summary>
    public int ByteLength => words.Length * sizeof(ushort);

    /// <summary>The word at a byte offset, as an unsigned opcode.</summary>
    public ushort Word(int offset) => words[offset >> 1];

    /// <summary>The word at a byte offset, signed, as an operand index or a count.</summary>
    public short Signed(int offset) => unchecked((short)words[offset >> 1]);

    /// <summary>The 32-bit word at a byte offset, low word first: a jump's target.</summary>
    public int Long(int offset) => words[offset >> 1] | (words[(offset >> 1) + 1] << 16);

    /// <summary>The address a queued instruction goes on at once it is done: after its operands.</summary>
    // orig: FetchQEventReturnAddress_ (events.c); as the original behaves
    public int ReturnAddress(int code) => Long(code + 4 + 2 * Signed(code + 2));
}

/// <summary>One slot of the queue: an instruction that takes time, the trigger data it runs on and whom it runs for.</summary>
// orig: _qEvent (events.c), AddQEvent_ (events.c); 28-byte records
public sealed class QueuedEvent
{
    /// <summary>+0: the queued instruction.</summary>
    public int Code;

    /// <summary>+4: the trigger's data the operands index (the original keeps a pointer to it).</summary>
    public int[] Data = [];

    /// <summary>+8: what is left of a DELAY, in milliseconds.</summary>
    public int Timer;

    /// <summary>+0x18: in use.</summary>
    public bool Active;

    /// <summary>+0x19: the DELAY has taken its time.</summary>
    public bool TimerStarted;

    /// <summary>+0x1A: a creature slot, the world or a departed player.</summary>
    public short Who;

    /// <summary>A MOVEENTITY's time of short frames not yet counted as a frame (<see cref="EventWorld.ShortFrame"/>); not saved (a load starts it at 0).</summary>
    // new: the design frame's pace of the distance count (D-Q14, G13: fixed in both modes)
    public int PacedMs;
}

/// <summary>The queue of instructions that take time, in the order they were queued, as a doubly linked list over a fixed table.</summary>
// orig: _qEvent, _qPrev, _qNext, _qEventHead, _qEventTail (events.c)
// tests: EventAdapters (function tests)
public sealed class EventQueue
{
    /// <summary>The table's size (<c>MAX_QEVENTS</c>).</summary>
    public const int Slots = 128;

    /// <summary>No slot.</summary>
    public const int None = -1;

    // new: keep shared motion and state changes alive when the actor leaves. The world
    // (-1) is a different target and can cause a gate to send the host to town.
    internal const short Departed = -2;

    internal void ForgetMember(int member)
    {
        foreach (var entry in Events)
        {
            if (entry.Active && entry.Who == member)
            {
                entry.Who = Departed;
            }
        }
    }

    /// <summary>The slots.</summary>
    public QueuedEvent[] Events { get; } = [.. Enumerable.Range(0, Slots).Select(_ => new QueuedEvent())];

    /// <summary>Each slot's previous one.</summary>
    public short[] Previous { get; } = new short[Slots];

    /// <summary>Each slot's next one.</summary>
    public short[] Next { get; } = new short[Slots];

    /// <summary>The oldest.</summary>
    public int Head = None;

    /// <summary>The newest.</summary>
    public int Tail = None;

    /// <summary>Queues an instruction at the tail, in the first free slot. A full table is an error in the original (<c>D6Err_</c> ends the game); here it throws.</summary>
    // orig: AddQEvent_ (events.c); checked against the original
    public void Add(int code, int who, int[] data)
    {
        var i = 0;
        while (i < Slots && Events[i].Active)
        {
            i++;
        }
        if (i >= Slots)
        {
            throw new InvalidOperationException("DEEP6: ERROR - MAX_QEVENTS Exceeded");
        }
        if (Head == None)
        {
            Head = i;
            Tail = i;
            Previous[i] = None;
            Next[i] = None;
        }
        else
        {
            if (Tail == None)
            {
                throw new InvalidOperationException("DEEP6: ERROR - AddQEvent (qEventTAIL==-1)");
            }
            Next[Tail] = (short)i;
            Previous[i] = (short)Tail;
            Tail = i;
            Next[i] = None;
        }
        var e = Events[i];
        e.Code = code;
        e.Data = data;
        e.Timer = 0;
        e.PacedMs = 0;
        e.Who = (short)who;
        e.Active = true;
        e.TimerStarted = false;
    }

    /// <summary>Takes slot <paramref name="n"/> out of the list and frees it.</summary>
    // orig: RemQEvent_ (events.c); as the original behaves
    public void Remove(int n)
    {
        if (Next[n] == None)
        {
            Tail = Previous[n];
        }
        if (Previous[n] == None)
        {
            Head = Next[n];
        }
        if (Previous[n] != None)
        {
            Next[Previous[n]] = Next[n];
        }
        if (Next[n] != None)
        {
            Previous[Next[n]] = Previous[n];
        }
        Events[n].Active = false;
    }

    /// <summary>Takes out every queued move of the entity (or prop) <paramref name="key"/>: a new door instruction replaces the one under way.</summary>
    // orig: PurgeQEvent_ (events.c)
    // the debug message for an inactive slot is left out (it changes nothing); a non-queued instruction in the queue is the original's fatal error
    public void Purge(int key, EventCode code)
    {
        var n = Head;
        if (n == None)
        {
            return;
        }
        do
        {
            var next = Next[n];
            if (MovesKey(n, key, code))
            {
                Remove(n);
            }
            n = next;
        }
        while (n != None);
    }

    /// <summary>Whether no queued move is under way for <paramref name="key"/>.</summary>
    // orig: CheckQEvent_ (events.c)
    public bool NoneMoves(int key, EventCode code)
    {
        for (var n = Head; n != None; n = Next[n])
        {
            if (MovesKey(n, key, code))
            {
                return false;
            }
        }
        return true;
    }

    // the moves are 5, 6, 0x23, 0x24 and 0x2F; their first operand is the key
    private bool MovesKey(int n, int key, EventCode code)
    {
        var e = Events[n];
        var op = code.Word(e.Code);
        if ((op & EventMachine.QueuedBit) == 0)
        {
            throw new InvalidOperationException("DEEP6: ERROR - Non-Queue Event in Queue");
        }
        return (op & ~EventMachine.QueuedBit) is EventOp.OpenDoor or EventOp.CloseDoor or EventOp.OpenDouble or EventOp.CloseDouble or EventOp.MoveEntity
            && e.Data[code.Signed(e.Code + 4)] == key;
    }
}
