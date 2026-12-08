namespace WW.Core.Events;

/// <summary>The triggers' view of the world states that linked switches set, and a ring of linked switches set without a hit.</summary>
// orig: SetLinkStateOpposed_ (events.c), SetLinkSwitch_ (events.c); the second calls the first after it sets a switch's world state
public sealed class LinkStates(EventWorld w)
{
    // a switch prop's sequences whose last frame it shows: on, the first (model +0x84); off, the second (model +0x8A)
    private const int OnSequence = 0, OffSequence = 1;
    private const byte Animates = 0x01, HidesPolygons = 0x08, KeyStays = 0x10;

    /// <summary>Every armed trigger that watches world state <paramref name="state"/> takes the opposite of the state as the value it last saw (so its next look finds a change).</summary>
    // orig: SetLinkStateOpposed_ (events.c); as the original behaves
    // C: the argument is a state number, not a switch number; the states are read at spoke * 256 + state
    public void SetOpposed(int state)
    {
        for (var t = 1; t < w.Triggers.Length; t++)
        {
            var trigger = w.Triggers[t];
            if (trigger.Armed != 0 && trigger.WatchedState == state)
            {
                trigger.LastSeen = (byte)(w.States[state] == 0 ? 1 : 0);
            }
        }
    }

    /// <summary>
    /// Sets switch <paramref name="sw"/> and the ring linked to it to <paramref name="state"/> without a hit (a segment's arrival): with <paramref name="first"/> -1
    /// the first sets its world state and the triggers that watch it see a change; each one whose state changes shows its prop's end frame and polygons at once
    /// (no animation runs); it stops at the end of the chain or back at the first.
    /// </summary>
    // orig: SetLinkSwitch_ (events.c); as the original behaves (the original's shape)
    // C: the world state is the word at +8 (the original's sar of the dword at +6); a state below 0 sets nothing
    public void SetSwitch(int first, int sw, int state)
    {
        while (sw != first)
        {
            var s = w.Switches[sw];
            if (first == -1)
            {
                first = sw;
                if (s.Target >= 0)
                {
                    w.States[s.Target] = unchecked((byte)state);
                    SetOpposed(s.Target);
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
                    ShowProp(s);
                }
            }
            if (s.Link == 0)
            {
                return;
            }
            sw = s.Link;
            state = s.On;
        }
    }

    // the prop of a changed switch: on, its first sequence's last frame, its polygons hidden (flag 8) and its key kept in the lock (flag 0x10); off, its
    // second sequence's last frame where that set is loaded, its polygons shown
    private void ShowProp(EventSwitch s)
    {
        var obj = w.Ids.Slot(s.ObjectId);
        if (s.On != 0)
        {
            if ((s.Flags & Animates) != 0)
            {
                w.Seams.ShowSwitchPropEnd(obj, OnSequence);
            }
            if ((s.Flags & HidesPolygons) != 0)
            {
                w.Seams.HidePolygons(obj, 1, 1);
            }
            if ((s.Flags & KeyStays) != 0)
            {
                s.Unlocked = unchecked((byte)s.KeyItem);
            }
            return;
        }
        if ((s.Flags & Animates) != 0 && w.Seams.SwitchPropAnimationLoaded(obj))
        {
            w.Seams.ShowSwitchPropEnd(obj, OffSequence);
        }
        if ((s.Flags & HidesPolygons) != 0)
        {
            w.Seams.HidePolygons(obj, 1, 0);
        }
    }
}
