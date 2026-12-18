using WW.Core.Events;

namespace WW.Runner.Walk;

// new: Read only the short preamble of a door or lift routine. This is a
// hint for planning. The normal event machine still runs the entire script.
internal static class PassageEvents
{
    public static (int First, int Second)? Opening(EventCode code, EventTrigger trigger)
    {
        if (trigger.WatchedState <= 0 || trigger.Mode > 1 || trigger.OneShot != 0) return null;
        var pc = trigger.Code;
        for (var step = 0; step < 8; step++)
        {
            if (pc < 0 || pc > code.ByteLength - 6 || (pc & 1) != 0) break;
            var op = code.Word(pc) & ~EventMachine.QueuedBit;
            var count = code.Signed(pc + 2);
            var next = pc + 4 + 2 * count;
            if (count < 1 || next > code.ByteLength) break;
            var index = code.Word(pc + 4);
            if (index >= trigger.Data.Length) break;
            var first = trigger.Data[index];
            switch (op)
            {
                case EventOp.OpenDoor:
                    return (first, -1);
                case EventOp.OpenDouble when count >= 2:
                    var second = code.Word(pc + 6);
                    if (second >= trigger.Data.Length) return null;
                    return (first, trigger.Data[second]);
                case EventOp.IfState when next <= code.ByteLength - 4:
                    // Inspect the branch taken when the watched state turns on.
                    // Another condition can still keep the actual door shut.
                    pc = first == trigger.WatchedState ? code.Long(next) : next + 4;
                    break;
                case EventOp.Delay when next <= code.ByteLength - 4:
                    pc = code.Long(next);
                    break;
                case EventOp.SetState:
                case EventOp.CallEvent when first == 0:
                    pc = next;
                    break;
                default:
                    return null;
            }
        }
        return null;
    }

    // A repeatable lock may have a plain handle on its other side.
    // Accept that pairing only when both handles drive this one state.
    public static EventSwitch? Control(EventWorld world, short state)
    {
        EventSwitch? found = null;
        foreach (var sw in world.Switches)
        {
            if (sw.Target != state || sw.IsEntity != 0) continue;
            if (sw.OneShot != 0) return null;
            if (sw.Link != 0)
            {
                if ((uint)sw.Link >= world.Switches.Length) return null;
                var other = world.Switches[sw.Link];
                if (other.Target != state || other.IsEntity != 0 || other.OneShot != 0 ||
                    (uint)other.Link >= world.Switches.Length || world.Switches[other.Link] != sw ||
                    (other.KeyItem > 0) == (sw.KeyItem > 0)) return null;
                if (sw.KeyItem <= 0) continue;
            }
            if (found is not null) return null;
            found = sw;
        }
        if (found is null) return null;
        foreach (var sw in world.Switches)
            if (sw != found && sw.IsEntity == 0 && sw.ObjectId == found.ObjectId) return null;
        return found;
    }
}
