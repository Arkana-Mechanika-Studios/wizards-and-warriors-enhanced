using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Net;

// new: Campaign hosts keep a fixed group. Only the host writes a checkpoint, between frames.
public sealed partial class NetHost
{
    private CampaignRoom? _campaign;
    private Guid[] _owners = [];
    internal string? DeviceCheck => _campaign?.Check;

    /// <summary>The room and generation to advertise. Reconnects do not import new characters.</summary>
    public CampaignOffer? Offer => _campaign?.Offer;

    internal void OpenCampaign(CampaignRoom campaign)
    {
        _campaign = campaign;
        if (campaign.Saved is { } saved) _options = saved.Options;
    }

    private Refusal CheckCampaign(Hello hello)
    {
        if (_campaign is null) return hello.Campaign is null ? Refusal.None : Refusal.Campaign;
        if (!MatchesOffer(hello) || hello.Verified is not { } verified ||
            _guests.Any(g => g.Peer is not null && g.Hello.Verified?.Owner == verified.Owner))
        {
            return Refusal.Campaign;
        }
        var id = verified.Owner;
        if (id == _campaign.Host || (_campaign.Saved is { } saved && saved.Seat(id) < 1))
        {
            return Refusal.Campaign;
        }
        if (Started && Array.IndexOf(_owners, id) < 1)
        {
            return Refusal.Campaign;
        }
        return Refusal.None;
    }

    private bool MatchesOffer(Hello hello) =>
        hello.Campaign is { } offer && offer == Offer && !string.IsNullOrWhiteSpace(hello.Name) &&
        hello.Name.Length <= 64 && !hello.Name.Any(char.IsControl) &&
        (offer.Import || (hello.Roster is null && hello.TownFiles.Count == 0));

    // Before the first checkpoint the owner order is the order in which the host starts the room.
    // After that, once-per-player events require each guest to keep the very same player number.
    internal bool CompleteGroup => _campaign is not null && _pending is null &&
        (_campaign.Saved?.CanResume(Identities()) ?? _guests.Count > 0);

    internal WalkGame StartCampaign(GameSettings settings, byte[]? roster, byte[]? pouches)
    {
        if (Started || !Room.AllReady || !CompleteGroup) throw new InvalidOperationException("The campaign group is incomplete.");
        var campaign = _campaign!;
        var gameplay = settings.Gameplay with { Difficulty = _options.Difficulty, Encounters = _options.Encounters };
        WalkGame game;
        if (campaign.Saved is { } saved)
        {
            // The lobby can remain open while another host process replaces the selected save.
            campaign.CheckCurrent();
            game = saved.Resume(_files, Identities());
            settings.ApplyTo(game, _options);
            _game = game;
            game.Words = Words;
            game.ShowsLoading = true;
            game.Seats[0].PlayerName = _setup.HostName;
            foreach (var guest in _guests)
            {
                guest.Seat = game.Seats[saved.Seat(guest.Hello.Verified!.Owner)];
                WelcomeSeat(guest);
            }
            ListThePlayers();
        }
        else
        {
            // With no town factory, the host imports a copy into an in-memory town. In particular,
            // do not attach the player's normal roster writer, shop folder or save slots here.
            var start = new SessionStart(null, roster, (uint)Environment.TickCount | 1, gameplay, settings.Mouse)
            {
                New = new NewGames(settings.Rules, []),
                HostPouches = pouches,
            };
            game = start.Make(_files);
            settings.ApplyTo(game, _options);
            campaign.RegisterPlayers(_guests.Select(g => g.Hello.Verified!));
            Begin(game, inTowns: true);
        }
        _owners = campaign.Saved?.Owners() ?? Identities();
        // Confirm a returning inn guest as active at the next safe checkpoint.
        _townSaveDue = campaign.Info.Generation == 0 || _guests.Any(g => campaign.Info.AtInn(g.Seat!.Number));
        campaign.Started();
        return game;
    }

    private Guid[] Identities() => [_campaign!.Host, .. _guests.OrderBy(g => g.Seat?.Number).Select(g => g.Hello.Verified!.Owner)];

    private bool _townSaveDue;

    /// <summary>The last automatic save result, until the host saves manually.</summary>
    public string? AutomaticSaveNotice { get; private set; }

    // Save once for a new group, an inn stay or return, and after each expedition.
    // During an expedition only a completed level crossing can trigger a save.
    private void CheckAutomaticSave(WalkGame game)
    {
        if (!game.WorldSetAside)
        {
            _townSaveDue = true;
            if (game.ChangedLevel) SaveArrival(game);
            return;
        }
        if (!_townSaveDue || Blocked() || game.Seats.Any(seat => !seat.ReadyForCampaignSave)) return;

        // A storage error must not cause another disk write every frame. Leave a visible warning
        // and let the host retry manually, or try again on the next return.
        _townSaveDue = false;
        AutomaticSaveNotice = WriteCampaign(automatic: true).Notice;
    }

    // A missed arrival expires this frame. Never turn it into a mid-fight write on a later tick.
    private void SaveArrival(WalkGame game)
    {
        if (Blocked() || _guests.Any(g => g.Waiting) || !game.CanCheckpointArrival)
        {
            AutomaticSaveNotice = Words["mp.campaign.skipped"];
            return;
        }
        var result = WriteCampaign(automatic: true);
        AutomaticSaveNotice = result.Saved ? result.Notice : Words["mp.campaign.levelFailed"];
    }

    private bool Blocked() => _ending || _game!.HasUnfinishedGifts || !_kicks.IsEmpty ||
        _guests.Any(g => g.Leaving || (g.Peer is null && g.Seat?.StayingAtInn != true));

    /// <summary>Save while the game thread waits at a menu frame boundary. Only success permits Save and quit.</summary>
    public (bool Saved, string Notice) SaveCampaign()
    {
        if (_campaign is null || _game is null || Blocked()) return (false, Words["mp.campaign.busy"]);
        foreach (var seat in _game.Seats)
        {
            if (!seat.ReadyForCampaignSave) return (false, Words.Of("mp.campaign.wait", seat.PlayerName ?? ""));
        }
        var result = WriteCampaign(automatic: false);
        if (result.Saved)
        {
            AutomaticSaveNotice = null;
            _townSaveDue = false;
        }
        return result;
    }

    private (bool Saved, string Notice) WriteCampaign(bool automatic)
    {
        var campaign = _campaign!;
        try
        {
            var names = _game!.Seats.Select(seat => seat.PlayerName!).ToArray();
            campaign.Commit(_game, _owners, names, _options.Encounters, automatic);
        }
        catch (InvalidOperationException error)
        {
            campaign.Log(error.Message);
            return (false, Words["mp.campaign.busy"]);
        }
        catch (Exception error) when (CampaignStore.IsFileError(error))
        {
            campaign.Log(error.Message);
            return (false, Words[automatic ? "mp.campaign.autoFailed" : "mp.campaign.failed"]);
        }
        // The commit is final before any peer is notified. A lost reply is harmless on reconnect.
        foreach (var guest in _guests) SendCheckpoint(guest);
        var number = campaign.Info.Generation.ToString(System.Globalization.CultureInfo.InvariantCulture);
        return (true, Words.Of(automatic ? "mp.campaign.autoSaved" : "mp.campaign.saved", number));
    }

    // A guest who missed the lobby still has a town in the saved game. CheckCampaign verified
    // the owner before admission. Never allocate a replacement seat or import a second roster.
    private void ReturnFromInn(Guest guest)
    {
        var seat = _game!.Seats[Array.IndexOf(_owners, guest.Hello.Verified!.Owner)];
        guest.Seat = seat;
        Reconnect(guest);
    }

    private void FinishInnRequest(Guest guest)
    {
        if (_game!.HasUnfinishedGifts || !guest.Seat!.TryStayAtInn())
        {
            guest.Leaving = guest.WantsInn = false;
            Send(guest, Messages.InnReply(false));
            return;
        }
        _townSaveDue = true;
        Announce(Words.Of("mp.world.inn", guest.Name));
        Send(guest, Messages.InnReply(true));
        CloseDeparture(guest);
    }

    private void SendCheckpoint(Guest guest)
    {
        if (_campaign is not null) Send(guest, Messages.CampaignSaved(_campaign.Info.Generation));
    }

    private void WelcomeSeat(Guest guest)
    {
        var seat = guest.Seat!;
        seat.PlayerName = guest.Name;
        seat.UseMouse(guest.Hello.Mouse ?? new MouseSettings());
        Send(guest, Messages.Welcome(seat.Number, seat.Player));
        Send(guest, Messages.Started());
        SendCheckpoint(guest);
    }
}
