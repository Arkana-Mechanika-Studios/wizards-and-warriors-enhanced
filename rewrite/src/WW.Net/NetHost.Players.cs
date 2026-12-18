using System.Collections.Concurrent;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Net;

// new: the host's player list and kick (round R6 of the project's design notes): the list made after each frame for the host's window (another thread
// reads it), the kicks asked from that window applied before the next frame (the game is the frame's thread's). No original counterpart in the game: the
// texts 6009 Kick User and 6010 Ban User were Matchmaker Online's lobby's.
public sealed partial class NetHost
{
    // the kicks the host's window asked, applied at the next frame: the seat, the reason, a ban
    private readonly ConcurrentQueue<(int Seat, string Reason, bool Ban)> _kicks = new();

    // the tokens the host banned for the session: refused at their greeting (Refusal.Banned)
    private readonly HashSet<string> _banned = [];

    private IReadOnlyList<SessionPlayer> _players = [];

    // Validate the greeting before a returning token can displace an active connection.
    private Refusal CheckBasics(Hello hello)
    {
        var why = hello.Protocol != Messages.Protocol ? Refusal.Protocol : _rules.Refuses(hello.Rules);
        if (why != Refusal.None)
        {
            return why;
        }
        if (Locked && hello.Password != _setup.Password)
        {
            return Refusal.Password;
        }
        if (_banned.Contains(hello.Token))
        {
            return Refusal.Banned;
        }
        return Refusal.None;
    }

    private Refusal CheckGreeting(Hello hello)
    {
        var why = CheckBasics(hello);
        if (why != Refusal.None) return why;
        var admission = CheckCampaign(hello);
        if (admission != Refusal.None)
        {
            return admission;
        }
        if (hello.Roster is { } roster && !TownGame.IsCompleteRoster(roster))
        {
            return Refusal.Roster;
        }
        return hello.TownFiles.TryGetValue(TownGame.PouchFile, out var contents) && !TownGame.IsCompletePouchFile(contents)
            ? Refusal.Roster : Refusal.None;
    }

    // The host's dialog lines contribute to the replay hash.
    private void Announce(string line)
    {
        _game!.Tell(line);
        Tape?.Announce(line);
    }

    /// <summary>
    /// The session's players after the last frame, the host's first, then each seated player in seat order: its name, character, place and ping (empty before
    /// the game starts). Safe to read from another thread.
    /// </summary>
    public IReadOnlyList<SessionPlayer> Listed => Volatile.Read(ref _players);

    /// <summary>
    /// Asks to kick the player of <paramref name="seat"/> (not the host's) with <paramref name="reason"/> (empty: none), and with <paramref name="ban"/> to refuse
    /// it until the session ends; done at the next frame (<see cref="Tick"/>): the player leaves the world as its quit leaves it, its roster and town's files
    /// are sent back to it, it is told why and its connection closed; every player in the world is told "NAME was kicked from the session.". Safe to call
    /// from another thread.
    /// </summary>
    public void Kick(int seat, string reason, bool ban)
    {
        if (seat > 0)
        {
            _kicks.Enqueue((seat, reason, ban));
        }
    }

    // the kicks asked since the last frame, each applied to its seat's player if it is still there
    private void KicksAsked()
    {
        while (_kicks.TryDequeue(out var kick))
        {
            if (_guests.FirstOrDefault(g => g.Seat?.Number == kick.Seat) is { } guest)
            {
                KickOut(guest, kick.Reason, kick.Ban);
            }
        }
    }

    // A ban also applies to an absent player.
    private void KickOut(Guest guest, string reason, bool ban)
    {
        if (ban)
        {
            _banned.Add(guest.Token);
        }
        if (guest.Peer is not null)
        {
            ReturnAndClose(guest, Words.Of("mp.world.kicked", guest.Name), Messages.Kicked(reason, ban));
        }
    }

    // Leave follows the player's inputs on the ordered channel. Finish any actions already queued.
    private void FinishLeaves()
    {
        foreach (var guest in _guests)
        {
            if (guest is not { Leaving: true, Waiting: false, Peer: not null }) continue;
            if (guest.WantsInn) FinishInnRequest(guest);
            else ReturnAndClose(guest, Words.Of("mp.world.left", guest.Name));
        }
    }

    // A departing guest needs a full roster even if there were no changes since the last checkpoint.
    // Only Leave expects FinalRoster. On host shutdown the guest confirms a normal roster after HostEnding.
    private void SendDepartureRoster(Guest guest, bool requestedLeave) =>
        SendRoster(guest, guest.Seat!.Town!.RosterBytes(), final: requestedLeave);

    private void SendRoster(Guest guest, byte[] roster, bool final = false)
    {
        guest.PendingRoster = null;
        var changed = guest.Seat!.Town!.PlayerFiles().Where(f => !guest.FilesSent.TryGetValue(f.Key, out var sent) || !sent.AsSpan().SequenceEqual(f.Value))
            .ToDictionary(f => f.Key, f => f.Value);
        if (changed.Count > 0)
        {
            Send(guest, Messages.TownFiles(changed));
            foreach (var (name, bytes) in changed)
            {
                guest.FilesSent[name] = bytes;
            }
        }
        // The guest may disconnect as soon as it receives the final roster.
        Send(guest, Messages.Roster(roster, final));
    }

    private void ReturnAndClose(Guest guest, string line, byte[]? kickNotice = null)
    {
        LeaveWorld(guest, line);
        if (_campaign is null) SendDepartureRoster(guest, requestedLeave: kickNotice is null);
        else if (kickNotice is null) Send(guest, Messages.CampaignEnded());
        if (kickNotice is not null)
        {
            Send(guest, kickNotice);
        }
        CloseDeparture(guest);
    }

    private void CloseDeparture(Guest guest)
    {
        var peer = guest.Peer!;
        Disconnect(guest);
        _closing.Add(peer);
        peer.Close(NetGuest.LeaveTimeoutMs);
    }

    private void Reconnect(Guest guest)
    {
        var seat = guest.Seat!;
        if (seat.StayingAtInn) _townSaveDue = true;
        _game!.Rejoin(seat);
        Tape?.Rejoin(seat.Number);
        Announce(Words.Of("mp.world.back", guest.Name));
        WelcomeSeat(guest);
        if (_campaign is null) guest.PendingRoster = seat.Town!.RosterBytes();
    }

    private void Lost(INetPeer peer)
    {
        ForgetChallenge(peer);
        if (_closing.Remove(peer) || _ending || _guests.FirstOrDefault(g => g.Peer == peer) is not { } guest)
        {
            return;
        }
        if (guest.Seat is null)
        {
            _guests.Remove(guest);
            SendRoom();
            return;
        }
        Drop(guest, peer.Left);
    }

    // A disconnected guest retrieves its roster on reconnect.
    private void Drop(Guest guest, bool left = false)
    {
        LeaveWorld(guest, left ? Words.Of("mp.world.left", guest.Name) : null);
        Disconnect(guest);
    }

    private void Disconnect(Guest guest)
    {
        guest.Peer = null;
        guest.ClearHistory();
        if (_guests.All(g => g.Peer is null))
        {
            _level = null;
        }
    }

    private void LeaveWorld(Guest guest, string? line)
    {
        _game!.Drop(guest.Seat!, guest.Name, line);
        Tape?.Drop(guest.Seat!.Number, guest.Name, line);
    }

    // the list after a frame: the host's player, then each seated player (a player in the room only is not in the game yet)
    private void ListThePlayers()
    {
        if (_game is not { } game)
        {
            return;
        }
        var (hostPlace, hostCharacter) = game.Whereabouts(game.Seats[0]);
        var list = new List<SessionPlayer> { new(0, _setup.HostName, hostCharacter, hostPlace, 0) };
        foreach (var seat in game.Seats.Skip(1))
        {
            var guest = _guests.FirstOrDefault(g => g.Seat == seat);
            var (place, character) = game.Whereabouts(seat);
            list.Add(new SessionPlayer(seat.Number, guest?.Name ?? seat.PlayerName ?? "", character, place,
                guest?.Peer?.PingMs ?? 0, guest is not null && _banned.Contains(guest.Token)));
        }
        Volatile.Write(ref _players, list);
    }
}
