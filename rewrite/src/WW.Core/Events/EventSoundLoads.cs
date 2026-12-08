namespace WW.Core.Events;

/// <summary>The loading of a sound that the event code will play.</summary>
// orig: LoadNonResidentSound_ (soundefx.c)
public interface ISoundLoadSeams
{
    /// <summary>Loads sound <paramref name="sound"/> of the sound list if it is not resident.</summary>
    // orig: LoadNonResidentSound_ (soundefx.c)
    void LoadSound(int sound);
}

/// <summary>At the level's start every sound that its triggers' routines play is loaded: the ones their doors, double doors and moving entities name.</summary>
// orig: LoadBSPEntitySFX_, LoadSFXRecord_ (events.c)
public sealed class EventSoundLoads(EventWorld w, EventSoundRecords records, ISoundLoadSeams seams)
{
    // the operand that names the sound record: the fourth of a door, the fifth of a double door, the seventh of a moving entity
    private const int DoorSound = 6, DoubleSound = 8, MoveSound = 12;

    /// <summary>Loads the sounds of every trigger's routine, each read until its END.</summary>
    // orig: LoadBSPEntitySFX_ (events.c)
    // C: an instruction's length is its operand count, plus 4 bytes for a queued one or one of the 11 with a jump target
    public void LoadAll()
    {
        for (var t = 1; t < w.Triggers.Length; t++)
        {
            var trigger = w.Triggers[t];
            var at = trigger.Code;
            var done = false;
            while (!done)
            {
                var word = w.Code.Word(at);
                var queued = (word & EventMachine.QueuedBit) != 0;
                var op = word & ~EventMachine.QueuedBit;
                var args = at + 4;
                var next = args + 2 * w.Code.Signed(at + 2) + (queued ? 4 : 0);
                switch (op)
                {
                    case EventOp.End:
                        done = true;
                        break;
                    case EventOp.Goto or EventOp.IfState or 0x1E or 0x2B or 0x2C or 0x32 or 0x33 or 0x3C or 0x43 or 0x51 or 0x55:
                        next += 4;
                        break;
                    case EventOp.OpenDoor or EventOp.CloseDoor:
                        Load(trigger.Data[w.Code.Signed(args + DoorSound)]);
                        break;
                    case EventOp.OpenDouble or EventOp.CloseDouble:
                        Load(trigger.Data[w.Code.Signed(args + DoubleSound)]);
                        break;
                    case EventOp.MoveEntity:
                        Load(trigger.Data[w.Code.Signed(args + MoveSound)]);
                        break;
                }
                at = next;
            }
        }
    }

    /// <summary>Loads the two sounds of a sound record (nothing for a record below 1).</summary>
    // orig: LoadSFXRecord_ (events.c)
    public void Load(int record)
    {
        if (record < 1)
        {
            return;
        }
        if (records.Start(record) > 0)
        {
            seams.LoadSound(records.Start(record));
        }
        if (records.End(record) > 0)
        {
            seams.LoadSound(records.End(record));
        }
    }
}
