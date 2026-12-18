namespace WW.Net;

// new: on Quit to the main menu the host stops between frames and waits for roster writes (D52).
public sealed partial class NetHost
{
    private readonly HashSet<INetPeer> _awaitingSave = [];
    private readonly HashSet<INetPeer> _closing = [];
    private bool _ending;

    /// <summary>A guest still owes a save confirmation or is receiving its Leave or kick reply.</summary>
    public bool ReturnsPending => _awaitingSave.Count != 0 || _closing.Count != 0;

    /// <summary>Returns false if a held item needs room or the host's own write failed.</summary>
    public bool BeginShutdown() => TryBeginShutdown(out var saved) && saved;

    // A normal Quit can wait for room. A failed checkpoint already forced play to stop.
    internal bool TryBeginShutdown(out bool saved)
    {
        if (_ending || _game is null)
        {
            throw new InvalidOperationException("The session must be running to end it.");
        }
        if (_campaign is not null)
        {
            // Quitting discards only changes since the last confirmed campaign save.
            _ending = true;
            saved = true;
            foreach (var guest in _guests)
            {
                if (guest.Peer is not { } peer) continue;
                Send(guest, Messages.CampaignEnded());
                _closing.Add(peer);
                peer.Close(NetGuest.LeaveTimeoutMs);
            }
            return true;
        }
        saved = false;
        if (_game.Home?.CheckpointError is null && !_game.CanReturnHeldItems())
        {
            return false;
        }
        _ending = true;
        try
        {
            _game.RecordSessionRosters(includeHost: true);
            saved = _game.Home?.CheckpointError is null;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            saved = false;
        }
        foreach (var guest in _guests)
        {
            if (guest.Peer is not { } peer || guest.Seat?.Town is null)
            {
                continue;
            }
            _awaitingSave.Add(peer);
            Send(guest, Messages.HostEnding());
            SendDepartureRoster(guest, requestedLeave: false);
            guest.ClearHistory();
        }
        _level = null;
        return true;
    }

    // No new seats or inputs after the last frame. A lost connection cannot confirm a write.
    private void ClosingMessage(INetPeer peer, MessageKind kind)
    {
        if (kind == MessageKind.Hello || (kind == MessageKind.RosterSaved && _awaitingSave.Remove(peer)))
        {
            peer.Close(0);
        }
    }
}
