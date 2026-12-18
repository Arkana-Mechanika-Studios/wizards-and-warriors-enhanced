using WW.Runner.Screens;

namespace WW.Runner.Walk;

/// <summary>Where a seat's player is in a session (the host's player list, R6).</summary>
// new: no original counterpart (the original's gPlayerLoc per player: 3 in its town, the world otherwise; "away" is ours, D15)
public enum SeatPlace
{
    /// <summary>In the world.</summary>
    World,
    /// <summary>In its own town (its inn, hub or a building).</summary>
    Town,
    /// <summary>Dropped or kicked: its seat kept for its return.</summary>
    Away,
    /// <summary>A campaign guest staying behind by choice.</summary>
    Inn,
}

// new: player locations for the host's list and roster checkpoints for each seat.
public sealed partial class WalkGame
{
    /// <summary>
    /// Where <paramref name="seat"/>'s player is and the name of its character: in the world its member's; in its town the member it chose at its inn (none
    /// before it chose); away, the character it had.
    /// </summary>
    // new: R6 (the host's player list); the original's gPlayerLoc and the member's name at pc +8
    public (SeatPlace Place, string? Character) Whereabouts(WalkSeat seat)
    {
        if (seat.InTown && seat.Town is { } town)
        {
            var chosen = town.Party.Count > 0 && town.Party.Records[town.Party.Order[0]] is { } m ? m.NameText : null;
            if (seat.StayingAtInn) return (SeatPlace.Inn, chosen);
            return (seat.Away ? SeatPlace.Away : SeatPlace.Town, chosen ?? seat.Character);
        }
        if (seat.Front is { LeftTheWorld: false } front && _world.Fronts.Contains(front)
            && _world.World.Party.FirstOrDefault(m => _world.Creatures[m].Player == seat.Player, -1) is >= 0 and var slot)
        {
            // the member's name as the panels show it (the names the entry wrote, WalkGame.Towns), else its record's
            var names = _start.Texts?.MemberNames;
            seat.Character = names is not null && slot < names.Count && names[slot] is { Length: > 0 } n ? n
                : _world.Inventory.Members[slot]?.NameText is { Length: > 0 } own ? own : seat.Character;
            return (SeatPlace.World, seat.Character);
        }
        return (seat.Away ? SeatPlace.Away : SeatPlace.Town, seat.Character);
    }

    /// <summary>The host can let players finish a quest hand-in before ending the session.</summary>
    public bool HasUnfinishedGifts => _world.Npcs.HasUnfinishedGifts;

    /// <summary>Check every cursor before closing the world or changing any player's inventory.</summary>
    public bool CanReturnHeldItems() => _seats.All(seat => seat.CanReturnHeldItem());

    /// <summary>Checkpoint guests at level changes and everyone when the host ends the session.</summary>
    // new: the original's player machine wrote its roster at its town (ReturnParty_, the buildings, the gate's RecordPC_ with 1), never at a level change
    // DIVERGENCE (D24 of the design note, R6): the roster is written at each level change too
    public void RecordSessionRosters(bool includeHost)
    {
        if (!_world.InSession)
        {
            return;
        }
        if (includeHost)
        {
            _seats.ForEach(s => s.ReturnHeldItem());
            // A level change already settled gifts before archiving the previous map.
            _world.Npcs.FinishGifts(_world.World.Party);
        }
        // The last kill can still be waiting for the next world step when the host quits.
        if (_world.AnyoneInTheWorld)
        {
            _world.Items.Experience.Award();
        }
        var all = _world.AnyoneInTheWorld ? PartyRecords() : [];
        // Guest towns are in memory. Write the host's file last so a disk failure cannot strand a guest.
        foreach (var seat in _seats.Where(s => includeHost || !s.Leads).OrderBy(s => s.Leads))
        {
            if (seat.Away || seat.Town is not { } town)
            {
                continue;
            }
            if (seat.InTown && includeHost)
            {
                town.CheckpointInventory();
            }
            else if (!seat.InTown && seat.Front is { LeftTheWorld: false } && _world.AnyoneInTheWorld)
            {
                town.RecordOutOnAdventure(RecordsFor(seat.Player, all));
            }
        }
    }

    // PartyRecords follows party order. A character's creature slot can change after a reconnect.
    private byte[][] RecordsFor(int player, IReadOnlyList<byte[]> records)
    {
        var party = _world.World.Party;
        return [.. records.Where((_, index) => _world.Creatures[party[index]].Player == player)];
    }
}
