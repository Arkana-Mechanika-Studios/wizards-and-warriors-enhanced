using WW.Runner.Screens;

namespace WW.Runner.Walk;

// new: a player dropped from a session and its return, and what a host sends of a seat
// beside its frame. The original's controller dropped a silent player (Network_CheckTimeOuts_ and DPSYS_DESTROYPLAYERORGROUP: its member out of the party);
// here the network's host calls these when a connection closes or comes back.
public sealed partial class WalkGame
{
    // "Dropping %s from the session!": a text no code of the original reads (D15: its evident use, in every other player's dialog window)
    private const int DroppingText = 5061;

    /// <summary>
    /// The player of <paramref name="seat"/> dropped from the session (its connection closed): a player in the world leaves it as its quit leaves it (its member
    /// out of the party at once, its record to its town's roster, which the host keeps until it comes back), and every other player in the world is told
    /// "Dropping NAME from the session!" (5061). A player in town stays on the same screen after an inventory checkpoint. The seat then plays with no input.
    /// </summary>
    /// <param name="seat">A seat that is not the host's.</param>
    /// <param name="name">The player's name, for the line.</param>
    /// <param name="line">The line instead of 5061 (a player that left on purpose: ours, "NAME has left the session."), null for 5061.</param>
    // new: the controller's leaving of a player (WalkWorld.Leave, through SeatLeaves), as the original dropped a player that went silent
    // DIVERGENCE (D15 of the note, decided): the original drops in silence and a reconnecting player is a new one; we say it (5061) and keep the seat
    public void Drop(WalkSeat seat, string name, string? line = null)
    {
        if (seat.Leads)
        {
            throw new ArgumentException("the host's own seat does not drop", nameof(seat));
        }
        seat.Away = true;
        if (seat.InTown)
        {
            seat.Town?.CheckpointInventory();
            return;
        }
        if (seat.Front is not { LeftTheWorld: false } front || !_world.Fronts.Contains(front))
        {
            return;
        }
        SeatLeaves(seat, QuitState);
        Tell(line ?? (_start.Texts?.Strings.Text(DroppingText) ?? "Dropping %s from the session!").Replace("%s", name, StringComparison.Ordinal));
    }

    /// <summary>
    /// The player of <paramref name="seat"/> came back (the same player): the seat is its again, in its town as the drop left it; the players in the world
    /// are told <paramref name="line"/> (ours, "NAME is back in the session."; null: nothing).
    /// </summary>
    // new: D15 of the note (reconnecting gives the same seat, in town); the original's reconnecting player was a new one
    public void Rejoin(WalkSeat seat, string? line = null)
    {
        seat.StayingAtInn = false;
        seat.Away = false;
        if (line is not null)
        {
            Tell(line);
        }
    }

    /// <summary>A line of the session in the dialog window of every player in the world (none in the world: nobody is told).</summary>
    // new: the session's news (a player dropped, left, back, joined), as 5061's evident use (D15)
    public void Tell(string line)
    {
        if (_world.AnyoneInTheWorld && _world.Messages is { } messages)
        {
            messages.Line(line);
        }
    }

    /// <summary>
    /// The values a host draws beside <paramref name="seat"/>'s last frame (<see cref="ScreenValues"/>: a sheet's page, the left column's parchment, a town's
    /// keeper): what a remote player's host would read from its own game, read here with the seat's player's front in place.
    /// </summary>
    // new: no original counterpart; a seat's half of ScreenValues.Of, for the network's host
    public PanelValues ValuesOf(WalkSeat seat)
    {
        // a seat in its own town first: the host's too, whose session started in its town (v17b: its inn drew no member, the world's values instead)
        if (seat.InTown && seat.Town is { } town)
        {
            return ScreenValues.Town(town);
        }
        return AtSeat(seat, () => ScreenValues.Of(this), seat.LastOverlay.Values);
    }

    /// <summary>
    /// What <paramref name="read"/> reads of the game with <paramref name="seat"/>'s player's front in place (its steered member, its sheet): the leader's
    /// as it stands, another seat's through its front; <paramref name="absent"/> for a seat whose front is not in the world.
    /// </summary>
    // new: no original counterpart; each machine read its own globals
    public T AtSeat<T>(WalkSeat seat, Func<T> read, T absent)
    {
        if (seat.Leads)
        {
            return read();
        }
        if (seat.Front is not { } front || !_world.Fronts.Contains(front))
        {
            return absent;
        }
        var result = absent;
        _seat = seat;
        try
        {
            _world.AtFront(front, () => result = read());
        }
        finally
        {
            _seat = _seats[0];
        }
        return result;
    }
}
