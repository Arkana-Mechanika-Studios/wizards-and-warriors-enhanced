using WW.Content.Saves;
using WW.Core.Composition;
using WW.Core.Frame;

namespace WW.Runner.Walk;

// new: The transfer can clear a queued spell, trade or sheet. Check both sides of the crossing.
public sealed partial class WalkGame
{
    private int _crossingPlayers;

    /// <summary>True only on the frame that completed a level transfer.</summary>
    public bool ChangedLevel { get; private set; }

    /// <summary>All travelling players made it to the new level and no action needs replaying.</summary>
    public bool CanCheckpointArrival => ChangedLevel && _crossingPlayers != 0 &&
        _world.Events?.DeedState.Segment.Segment == _start.Spoke && _crossingPlayers == QuietTravellers();

    private int QuietTravellers()
    {
        if (_worldSetAside || _levelSegment is null || !_world.CanCheckpointLevel()) return 0;
        var travellers = 0;
        var count = 0;
        foreach (var seat in _seats)
        {
            if (seat.InTown)
            {
                if (!seat.ReadyForCampaignSave) return 0;
                continue;
            }
            if (seat.Away || seat.Sheet is not null || seat.Graves is not null || seat.Question is not null ||
                seat.Interface?.Screen.Talk?.Open == true || seat.Members is not [var slot] ||
                seat.Front is not { LeftTheWorld: false, Wipe: { Over: false, GraveTime: PartyWipe.StartMs } } front ||
                front.Steered != slot || _world.Creatures[slot].Player != seat.Player) return 0;

            travellers |= 1 << seat.Number;
            count++;
        }
        return count == _world.World.Party.Count ? travellers : 0;
    }

    internal CampaignArrival CaptureArrival()
    {
        if (!CanCheckpointArrival) throw new InvalidOperationException("The level transition is no longer safe.");
        var level = WalkSave.Of(_world, _world.Steered, _walkStart.Save!, _levelSegment, "", "") with
        {
            Roster = null,
            Extras = null,
        };
        return new CampaignArrival(level, [.. _seats.Select(s => s.InTown ? 0 : s.Front!.Steered + 1)], _world.CampaignHelpers());
    }

    // The first player through the gate can be a guest. Recreate that player's front first.
    internal void StartAtArrival(CampaignArrival arrival, int safeMode)
    {
        _world.RestoreCampaignHelpers(arrival.Helpers);
        StartPlayers(safeMode, arrival.SeatFor(arrival.Level.Steered) + 1);
        _seats[0].Front = null;
        _seats[0].InTown = true;
    }

    internal void RestoreTravellers(CampaignArrival arrival)
    {
        var first = _world.FrontInPlace!;
        foreach (var slot in arrival.Level.PartySlots)
        {
            var seat = _seats[arrival.SeatFor(slot)];
            var front = first.Player == seat.Player ? first : _world.AddPlayer(slot, seat.Player);
            Entered(seat, front);
        }
    }
}
