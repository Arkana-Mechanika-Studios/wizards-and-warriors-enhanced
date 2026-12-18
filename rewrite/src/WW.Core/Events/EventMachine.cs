using WW.Core.Creatures;

namespace WW.Core.Events;

/// <summary>Runs the event code: a trigger's routine for a creature or the world, until it ends or queues an instruction that takes time.</summary>
/// <remarks>
/// Without an <see cref="IBspEntrance"/>, GOTOBSP and GOTOBSPTERR go to the seam of the instructions not ported; without <see cref="EventInstructions"/>, so do
/// the 51 instructions its table holds (the walk's stand-in until the merge binds them).
/// </remarks>
// orig: ExecuteEventCode_, QEventDone_, HitLinkSwitch_ (events.c)
// as the original behaves; tests: EventAdapters (function tests)
// orig: TranslateToBSP_ (events.c) is BspTranslation: GOTOBSP and GOTOBSPTERR
// orig: ExecuteEventCode_ (events.c); its other 51 instructions are EventInstructions' table
public sealed class EventMachine(EventWorld w, IBspEntrance? translation = null, EventInstructions? instructions = null)
{
    /// <summary>Bit 15 of an opcode: the instruction takes time and runs in the queue.</summary>
    public const int QueuedBit = 0x8000;

    /// <summary>The routine runs for the world, not for a creature.</summary>
    public const int World = -1;

    private const int ReleaseOperands = 4;
    private const int QueueWordA = 30, QueueWordB = 31;
    private const byte PerPlayer = 0x3F;

    /// <summary>Runs the routine at <paramref name="code"/> for <paramref name="who"/> (a creature slot, or <see cref="World"/>) on a trigger's data.</summary>
    // orig: ExecuteEventCode_ (events.c); ecx, the callers' fourth argument, is never read
    public void Run(int code, int who, int[] data)
    {
        var c = w.Code;
        var pc = code;
        var stop = false;
        do
        {
            var at = pc;
            var op = c.Word(pc) & ~QueuedBit;
            pc += 4;
            if (who == EventQueue.Departed && EventOp.NeedsActor(op))
            {
                return;
            }
            switch (op)
            {
                case EventOp.End:
                case EventOp.End2:
                    stop = true;
                    break;
                case EventOp.Goto:
                    pc = c.Long(pc);
                    break;
                case EventOp.IfState:
                    pc = w.States[Operand(data, ref pc)] != 0 ? c.Long(pc) : pc + 4;
                    break;
                case EventOp.OpenDoor:
                case EventOp.CloseDoor:
                case EventOp.OpenDouble:
                case EventOp.CloseDouble:
                case EventOp.MoveEntity:
                    // the entity's key is the first operand; a move under way for it is dropped
                    w.Queue.Purge(data[c.Signed(pc)], c);
                    data[QueueWordA] = 0;
                    data[QueueWordB] = 0;
                    w.Queue.Add(at, who, data);
                    stop = true;
                    break;
                case EventOp.Delay:
                    w.Queue.Add(at, who, data);
                    stop = true;
                    break;
                case EventOp.SetState:
                    {
                        var state = Operand(data, ref pc);
                        w.States[state] = unchecked((byte)Operand(data, ref pc));
                        break;
                    }
                case EventOp.ToggleState:
                    w.States[Operand(data, ref pc)] ^= 1;
                    break;
                case EventOp.SetSwitch:
                case EventOp.ToggleSwitch:
                    {
                        var sw = Operand(data, ref pc);
                        var state = op == EventOp.SetSwitch ? Operand(data, ref pc) : w.Switches[sw].On ^ 1;
                        HitLinkSwitch(-1, sw, state);
                        break;
                    }
                case EventOp.EnableTrigger:
                    {
                        var trigger = w.Triggers[Operand(data, ref pc)];
                        trigger.Armed = w.MultiPlayer && trigger.OneShot == 2 ? PerPlayer : (byte)1;
                        break;
                    }
                case EventOp.DisableTrigger:
                    w.Triggers[Operand(data, ref pc)].Armed = 0;
                    break;
                case EventOp.EnableBound:
                    {
                        var b = w.BoundAreas[Operand(data, ref pc)];
                        b.Armed = b.OneShot == 2 ? PerPlayer : (byte)1;
                        break;
                    }
                case EventOp.DisableBound:
                    w.BoundAreas[Operand(data, ref pc)].Armed = 0;
                    break;
                case EventOp.EnableSwitch:
                    w.Switches[Operand(data, ref pc)].Enabled = 1;
                    break;
                case EventOp.DisableSwitch:
                    w.Switches[Operand(data, ref pc)].Enabled = 0;
                    break;
                case 0x13 or 0x14 or 0x15 or 0x16 or 0x18 or 0x1A or 0x1D or 0x1F or 0x20:
                    break;                                  // no work, and the operands are not stepped over
                case EventOp.ReleaseMonsters:
                    for (var i = 0; i < ReleaseOperands; i++)
                    {
                        Release(Operand(data, ref pc));
                    }
                    break;
                case EventOp.IfAllInBound:
                    pc = AllInBound(w.BoundAreas[Operand(data, ref pc)]) ? c.Long(pc) : pc + 4;
                    break;
                case EventOp.CallEvent:
                    CallEvent(Operand(data, ref pc), who);
                    break;
                case EventOp.GotoBsp when translation is not null:
                case EventOp.GotoBspTerrain when translation is not null:
                    GotoBsp(who, data, ref pc, translation);
                    break;
                case EventOp.SetNotState:
                    {
                        var state = Operand(data, ref pc);
                        w.States[state] = (byte)(Operand(data, ref pc) != 0 ? 0 : 1);
                        break;
                    }
                default:
                    if (op is < 1 or > EventOp.Last)
                    {
                        throw new InvalidOperationException($"DEEP6: EVENT CMD ERROR ({op})");
                    }
                    pc = instructions is not null && instructions.Handles(op) ? instructions.Run(this, op, pc, who, data) : Seam(op, at, pc, who, data, ref stop);
                    break;
            }
        }
        while (!stop);
    }

    // GOTOBSP, GOTOBSPTERR: the BSP slot, then the two nav points by their ids (0 stays 0), then the move.
    // orig: ExecuteEventCode_ (events.c); as the original behaves; D6Err_ is fatal
    private void GotoBsp(int who, int[] data, ref int pc, IBspEntrance move)
    {
        var bsp = Operand(data, ref pc);
        if (!w.Seams.BspLoaded(bsp))
        {
            throw new InvalidOperationException("DEEP6: XLATETOBSP BSP IS NULL");
        }
        var from = Operand(data, ref pc);
        var to = Operand(data, ref pc);
        if (from != 0)
        {
            from = w.Seams.NavPointIndex(bsp, from);
        }
        if (to != 0)
        {
            to = w.Seams.NavPointIndex(bsp, to);
        }
        move.Translate(who, bsp, from, to);
    }

    /// <summary>A queued instruction is done: it leaves the queue and its routine goes on after it, for the one it ran for.</summary>
    // orig: QEventDone_ (events.c); as the original behaves (the debug message for an inactive slot changes nothing)
    public void Done(int slot, int code)
    {
        var resume = w.Code.ReturnAddress(code);
        var e = w.Queue.Events[slot];
        var who = e.Who;
        var data = e.Data;
        w.Queue.Remove(slot);
        Run(resume, who, data);
    }

    /// <summary>
    /// Sets switch <paramref name="sw"/> and the ring linked to it, as if the first of them were hit: the first sets its world state, each takes the state of
    /// the one before it, a changed one animates its prop; it stops at the end of the chain or back at <paramref name="first"/>.
    /// </summary>
    // orig: HitLinkSwitch_ (events.c); as the original behaves
    public void HitLinkSwitch(int first, int sw, int state)
    {
        if (sw == first)
        {
            return;
        }
        while (true)
        {
            var s = w.Switches[sw];
            if (first == -1)
            {
                first = sw;
                if (s.Target >= 0)
                {
                    w.States[s.Target] = unchecked((byte)state);
                }
            }
            if (s.On != state)
            {
                s.On = unchecked((byte)state);
                if (s.OneShot != 0)
                {
                    s.Enabled = 0;
                }
                if (s.IsEntity != 1)
                {
                    SwitchProp(s);
                }
            }
            if (s.Link == 0)
            {
                return;
            }
            sw = s.Link;
            state = s.On;
            if (sw == first)
            {
                return;
            }
        }
    }

    // a switch prop's look follows its state: its animation (flag 1) and its hidden polygons (flag 8, unless 0x10)
    private void SwitchProp(EventSwitch s)
    {
        var obj = w.Ids.Slot(s.ObjectId);
        if (s.On != 0)
        {
            if ((s.Flags & 1) != 0)
            {
                w.Seams.AnimateSwitchProp(obj, 0);
            }
            if ((s.Flags & 0x10) == 0 && (s.Flags & 8) != 0)
            {
                w.Seams.HidePolygons(obj, 1, 1);
            }
        }
        else
        {
            if ((s.Flags & 1) != 0 && w.Seams.SwitchPropAnimationLoaded(obj))
            {
                w.Seams.AnimateSwitchProp(obj, 1);
            }
            if ((s.Flags & 0x10) == 0 && (s.Flags & 8) != 0)
            {
                w.Seams.HidePolygons(obj, 1, 0);
            }
        }
    }

    // RELEASEMONS: a creature held by the editor (action 13) takes its saved action, leaves the hold list and turns on the party
    private void Release(int objectId)
    {
        if (objectId <= 0)
        {
            return;
        }
        if (w.Ids.CreatureSlot(objectId) is not (>= 0 and var slot)) { return; }   // a prop's or an item's id: nothing held
        var c = w.Creatures[slot];
        if (c.InUse == 0 || c.DeathState != 0 || c.Action != CreatureAction.Held)
        {
            return;
        }
        c.Action = unchecked((ushort)c.ActionArg);
        w.Holds.Remove(slot);
        w.Seams.SetTarget(slot, w.Seams.FindATarget(w.Steered), 1);
    }

    // IFALLINBOUND: every party slot in use stands in the box
    private bool AllInBound(BoundArea b)
    {
        for (var slot = 0; slot < 6; slot++)
        {
            var c = w.Creatures[slot];
            if (c.InUse != 0 && !b.Contains(c.Position))
            {
                return false;
            }
        }
        return true;
    }

    // CALLEVENT: another trigger's routine, for the same one; the trigger then disarms as it would for a bound area
    private void CallEvent(int t, int who)
    {
        if (t == 0)
        {
            return;
        }
        var trig = w.Triggers[t];
        Run(trig.Code, who, trig.Data);
        if (who is >= 0 and < 6)
        {
            trig.Armed = (byte)EventChecks.DisableForPlayer(w, who, trig.OneShot, trig.Armed);
        }
        else if (who != EventQueue.Departed && trig.OneShot != 0)
        {
            trig.Armed = 0;
        }
    }

    // an instruction not ported: its operands' values go to the seam; a jump goes where the seam says, another stops the routine when the seam says
    private int Seam(int op, int at, int pc, int who, int[] data, ref bool stop)
    {
        var count = w.Code.Signed(at + 2);
        var operands = new int[count > 0 ? count : 0];
        for (var i = 0; i < operands.Length; i++)
        {
            operands[i] = Operand(data, ref pc);
        }
        var jumps = op is 0x1E or 0x2C or 0x32 or 0x33 or 0x3C or 0x43 or 0x51 or 0x55;
        var answer = w.Seams.Instruction(new EventInstruction(op, operands, who, jumps));
        if (jumps)
        {
            return answer ? w.Code.Long(pc) : pc + 4;
        }
        stop |= answer;
        return pc;
    }

    // an operand: the trigger's data word its index names; the index is the next code word
    private int Operand(int[] data, ref int pc)
    {
        var value = data[w.Code.Signed(pc)];
        pc += 2;
        return value;
    }
}
