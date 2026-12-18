using WW.Core.Creatures;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>What the event code checks each frame: the world states triggers watch, who stands in the bound areas, the specials' conditions, then the queue.</summary>
// orig: CheckEvents_, CheckStates_, CheckBounds_, CheckSpecials_, ActivePCAop_
// orig: DisablePCAop_ (events.c)
// as the original behaves; tests: EventAdapters (function tests)
public sealed class EventChecks(EventWorld w, EventMachine machine, EventQueueRunner queue)
{
    private const int PoolResetMs = 5000;
    private const int ObeliskSpoke = 10;

    /// <summary>The frame's event work, from <c>D6ProcessSystem_</c>: prop sounds and animation, then (unless another machine runs the world) the bound areas, specials, states, queue.</summary>
    // orig: CheckEvents_ (events.c)
    public void Frame()
    {
        w.Seams.PropSounds(w.CameraMan);
        w.Seams.PropAnimation();
        if (w.MultiPlayer && !w.Controller)
        {
            return;
        }
        for (var i = 0; i < 6; i++)
        {
            if (w.PoolFlag[i] == 0)
            {
                w.PoolTime[i] = PoolResetMs;
            }
            var fire = w.FireFlag[i];
            w.PoolFlag[i] = 0;
            if (fire == 0)
            {
                w.FireTime[i] = 0;
            }
            w.FireFlag[i] = 0;
        }
        Bounds();
        Specials();
        States();
        queue.Frame();
        if (w.States.Spoke == ObeliskSpoke)
        {
            w.Seams.Obelisks();
        }
        if (w.LavaProtection != 0)
        {
            // C: the fire flags were cleared above, so only what the checks set again counts
            w.LavaProtection = 0;
            for (var i = 0; i < 6; i++)
            {
                if (w.FireFlag[i] != 0)
                {
                    w.LavaProtection = 1;
                }
            }
        }
    }

    /// <summary>Each armed trigger whose watched state changed remembers the new value and, as its mode says, runs for the world.</summary>
    // orig: CheckStates_ (events.c); gTriggerN is read again at each turn
    public void States()
    {
        for (var t = 1; t < w.Triggers.Length; t++)
        {
            var trig = w.Triggers[t];
            if (trig.Armed == 0)
            {
                continue;
            }
            var value = w.States[trig.WatchedState];
            if (value == trig.LastSeen)
            {
                continue;
            }
            trig.LastSeen = value;
            var fire = trig.Mode switch
            {
                0 => true,
                1 => value != 0,
                2 => value == 0,
                _ => false,
            };
            if (fire)
            {
                machine.Run(trig.Code, EventMachine.World, trig.Data);
                if (trig.OneShot != 0)
                {
                    trig.Armed = 0;
                }
            }
        }
    }

    /// <summary>
    /// For each armed bound area: who of those it watches stands in it. With no trigger it sets its world state to that; with one it runs it for each one
    /// inside that may still fire it, and remembers which players were inside.
    /// </summary>
    // orig: CheckBounds_ (events.c)
    public void Bounds()
    {
        for (var n = 1; n < w.BoundAreas.Length; n++)
        {
            var b = w.BoundAreas[n];
            if (b.Armed == 0)
            {
                continue;
            }
            var anyone = Inside(b);
            if (b.Trigger <= 0)
            {
                w.States[b.State] = (byte)(anyone ? 1 : 0);
                if (anyone && b.OneShot != 0)
                {
                    b.Armed = 0;
                }
            }
            else if (anyone)
            {
                FireForEachInside(b);
            }
            else
            {
                b.Inside = 0;
            }
        }
    }

    // fills the list of those inside; true if anyone is
    private bool Inside(BoundArea b)
    {
        var anyone = false;
        w.InsideBoundCount = 0;
        int first = 0, count = 0;
        var all = false;
        switch (b.Watch)
        {
            case BoundAreaWatch.Players:
                for (var i = 0; i < 6; i++)
                {
                    // new: a session's player in its own town has no member in the world (its steered -1, WalkWorld.Leave): nobody to test
                    if (w.PlayerIds[i] <= 0 || w.PlayerSteered[i] < 0)
                    {
                        continue;
                    }
                    var m = w.PlayerSteered[i];
                    var c = w.Creatures[m];
                    if (c.InUse != 0 && c.DeathState == 0 && b.Contains(c.Position))
                    {
                        anyone = true;
                        w.InsideBound[w.InsideBoundCount++] = m;
                    }
                }
                break;
            case BoundAreaWatch.Party:
                count = 6;
                break;
            case BoundAreaWatch.Creatures:
                count = w.Creatures.Count;
                break;
            case BoundAreaWatch.Others:
                count = w.Creatures.Count;
                first = 6;
                break;
            case BoundAreaWatch.OneObject:
                first = w.Ids.Slot(b.ObjectId);
                count = first + 1;
                break;
            case BoundAreaWatch.All:
                count = w.Creatures.Count;
                all = true;
                break;
        }
        for (var k = first; k < count; k++)
        {
            var c = w.Creatures[k];
            if ((all || (c.AiFlags & CreatureFlags.Untargetable) == 0) && c.InUse != 0 && (c.DeathState == 0 || c.DeathState == 2) && b.Contains(c.Position))
            {
                anyone = true;
                w.InsideBound[w.InsideBoundCount++] = k;
            }
        }
        return anyone;
    }

    // the area's trigger, once for each one inside that its arming still lets fire; a trigger of mode 1 fires once per player while that player stays inside
    private void FireForEachInside(BoundArea b)
    {
        var trig = w.Triggers[b.Trigger];
        var players = 0;
        for (var k = 0; k < w.InsideBoundCount; k++)
        {
            var who = w.InsideBound[k];
            // A previous player in this same pass may already have used up the area.
            if (ActiveForPlayer(w, who, trig.Armed, trig.OneShot) == 0 ||
                (w.MultiPlayer && ActiveForPlayer(w, who, b.Armed, b.OneShot) == 0))
            {
                continue;
            }
            var run = true;
            if (trig.Mode == 1 && who < 6)
            {
                var p = w.Seams.PlayerOf(who);
                if (p != -1)
                {
                    var bit = 1 << p;
                    players |= bit;
                    run = (bit & b.Inside) == 0;
                }
            }
            if (run)
            {
                machine.Run(trig.Code, who, trig.Data);
                trig.Armed = (byte)DisableForPlayer(w, who, trig.OneShot, trig.Armed);
                b.Armed = (byte)DisableForPlayer(w, who, b.OneShot, b.Armed);
            }
        }
        b.Inside = (byte)players;
    }

    /// <summary>For each armed special: whether its condition holds. With no trigger it sets its world state to that; with one it runs it for the world while it holds.</summary>
    // orig: CheckSpecials_ (events.c)
    public void Specials()
    {
        for (var n = 1; n < w.Specials.Length; n++)
        {
            var s = w.Specials[n];
            if (s.Armed == 0)
            {
                continue;
            }
            var on = s.Kind switch
            {
                SpecialKind.TimeOfDay => TimeOfDay(s.Arguments[0], s.Arguments[1]),
                SpecialKind.ObjectsDead => ObjectsDead(s.Arguments),
                SpecialKind.PartyHasItem => PartyHasItem(s.Arguments[0]),
                _ => false,
            };
            if (s.Trigger <= 0)
            {
                w.States[s.State] = (byte)(on ? 1 : 0);
                if (on && s.OneShot != 0)
                {
                    s.Armed = 0;
                }
            }
            else if (on)
            {
                var trig = w.Triggers[s.Trigger];
                if (trig.Armed == 0)
                {
                    continue;
                }
                machine.Run(trig.Code, EventMachine.World, trig.Data);
                if (trig.OneShot != 0)
                {
                    trig.Armed = 0;
                }
                if (s.OneShot != 0)
                {
                    s.Armed = 0;
                }
            }
        }
    }

    // C: the ends compare signed, the clock unsigned against each
    private bool TimeOfDay(int start, int end)
    {
        var now = w.TimeOfDay;
        return end < start ? now >= (uint)start || now < (uint)end : now >= (uint)start && now < (uint)end;
    }

    // every listed creature object is dead (death state 3 or more) or gone; the list stops at the first one alive
    private bool ObjectsDead(int[] ids)
    {
        foreach (var id in ids)
        {
            if (id <= 0)
            {
                continue;
            }
            var tag = w.Ids.Tag(id);
            if (!ObjectRef.Of(tag).IsCreature)
            {
                continue;
            }
            var c = w.Creatures[ObjectRef.Of(tag).Index];
            if (c.InUse != 0 && c.DeathState < 3)
            {
                return false;
            }
        }
        return true;
    }

    private bool PartyHasItem(int item)
    {
        foreach (var member in w.Party)
        {
            if (w.Seams.MemberHasItem(member, item) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The bits of <paramref name="mask"/> that still let <paramref name="who"/> fire, when <paramref name="mode"/> is "once per player"; otherwise the mask itself.</summary>
    // orig: ActivePCAop_ (events.c)
    public static int ActiveForPlayer(EventWorld w, int who, int mask, int mode)
    {
        if (mode != 2)
        {
            return mask;
        }
        if (who >= 6)
        {
            return 0;
        }
        var p = w.Seams.PlayerOf(who);
        return p == -1 ? 0 : mask & (1 << p);
    }

    /// <summary>The arming after <paramref name="who"/> fired: unchanged for "again", 0 for "once", the player's bit taken out for "once per player".</summary>
    // orig: DisablePCAop_ (events.c)
    public static int DisableForPlayer(EventWorld w, int who, int mode, int mask)
    {
        if (mode == 0)
        {
            return mask;
        }
        if (mode == 1)
        {
            return 0;
        }
        if (who >= 6)
        {
            return mask;
        }
        var p = w.Seams.PlayerOf(who);
        return p == -1 ? mask : mask & ~(1 << p);
    }
}
