using WW.Core.Creatures;
using WW.Core.PartyMovement;

namespace WW.Core.Events;

/// <summary>The creatures held under ground until a member of the party comes within their radius (at most 32).</summary>
// orig: _gHoldTriggerMon, _gHoldTriggerRad, _gHoldTriggerNDX (monster.c); tests: EventAdapters (function tests)
public sealed class HoldTriggers
{
    /// <summary>The list's size.</summary>
    public const int Slots = 32;


    /// <summary>Each entry's creature slot.</summary>
    public int[] Creatures { get; } = new int[Slots];

    /// <summary>Each entry's radius.</summary>
    public float[] Radii { get; } = new float[Slots];

    /// <summary>How many entries are in use.</summary>
    public int Count { get; set; }

    /// <summary>Holds creature <paramref name="slot"/> until a member comes within <paramref name="radius"/>: the next entry; with the list full, the last entry is written again.</summary>
    // orig: MonsterEntry_ (monster.c); its inline append
    public void Add(int slot, float radius)
    {
        Creatures[Count] = slot;
        Radii[Count] = radius;
        Count = Count + 1 >= Slots ? Count : Count + 1;
    }

    /// <summary>Takes every entry of creature <paramref name="slot"/> out, closing the gap.</summary>
    // orig: DelHoldTrigger_ (monster.c)
    public void Remove(int slot)
    {
        var i = 0;
        while (i < Count)
        {
            if (Creatures[i] == slot)
            {
                RemoveAt(i);
            }
            else
            {
                i++;
            }
        }
    }

    /// <summary>
    /// Member <paramref name="member"/> has moved: each held creature it is within the radius of (on the level, the height ignored) rises: it takes its saved
    /// action and a target from the party, is shown, and leaves the list.
    /// </summary>
    /// <remarks>The original steps over the entry after one that stays held: the loop's own increment comes on top of the one for "not reached", so only every
    /// other entry is looked at while none rises (as the original behaves).</remarks>
    // orig: CheckHoldTrigger_ (monster.c); checked against the original; called at the end of MonsterUpdatePC_ (monster.c)
    public void Check(EventWorld w, int member)
    {
        var here = w.Creatures[member].Position;
        for (var i = 0; i < Count; i++)
        {
            var held = Creatures[i];
            var c = w.Creatures[held];
            var there = c.Position with { Y = here.Y };
            if (PartyOrders.Distance(here, there) > Radii[i])
            {
                i++;
                continue;
            }
            if (c.InUse != 0 && c.DeathState == 0)
            {
                if (c.Action == CreatureAction.Held)
                {
                    c.Action = unchecked((ushort)c.ActionArg);
                    w.Seams.SetTarget(held, w.Seams.FindATarget(member), 1);
                }
                w.Objects.CreatureObjects[held].Visible = 1;
            }
            RemoveAt(i);
        }
    }

    private void RemoveAt(int i)
    {
        Count--;
        for (var j = i; j < Count; j++)
        {
            Radii[j] = Radii[j + 1];
            Creatures[j] = Creatures[j + 1];
        }
    }
}
