using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Net;

// new: Only the local host may open the saved group. A room nonce prevents reuse of an old greeting.
internal sealed class CampaignRoom
{
    private readonly CampaignStore _store;

    private CampaignAccess _access;

    internal CampaignRoom(CampaignStore store, CampaignInfo info, Action<string> log, string? code = null)
    {
        Log = log;
        _store = store;
        if (info.Generation == 0) info = info with { Id = Guid.NewGuid() };
        Info = info;
        Saved = info.Generation == 0 ? null : store.Load(info);
        using var login = new CampaignLogin(store, info.Id, Saved is null, code);
        if (Saved is null)
        {
            if (code is not null) throw new InvalidDataException("A new campaign has no previous owner.");
            var host = login.Enroll(CampaignStore.Identity(login.Play));
            _access = new CampaignAccess(info.Id, Guid.Empty, [host], []);
        }
        else
        {
            var owners = Saved.Owners();
            _access = store.Access(info.Id) ?? CampaignAccess.Original(info.Id, owners);
            if (!_access.Seats.Select(s => s.Owner).SequenceEqual(owners))
            {
                throw new InvalidDataException("This checkpoint belongs to a different group.");
            }
            OpenHost(login);
        }
        Check = login.Check;
        Offer = new CampaignOffer(info.Id, Guid.NewGuid(), info.Generation, info.Recovery, Saved is null);
    }

    private void OpenHost(CampaignLogin login)
    {
        var host = _access.Seats[0];
        if (login.Replacing is { } proof)
        {
            if (proof != host.Recovery || login.Play == host.Play)
                throw new InvalidDataException("The host needs a replacement key and the original recovery code.");
        }
        else if (host.Play == login.Play) return;
        else if (host.Play != "" || host.Owner != login.LegacyOwner)
        {
            throw new InvalidDataException("This campaign needs its original host.");
        }
        Change(_access.Replace(0, login.Enroll(host.Owner)));
    }

    private void Change(CampaignAccess next)
    {
        _store.ChangeAccess(Info, _access.Revision, next);
        _access = next;
    }

    internal void RegisterPlayers(IEnumerable<SeatKeys> guests)
    {
        if (Saved is not null) return;
        Change(_access with { Revision = Guid.NewGuid(), Seats = [_access.Seats[0], .. guests] });
    }

    internal byte[] Challenge() => CampaignProof.Challenge(_access.Seats.Skip(1).Where(s => s.Play == "").Select(s => s.Owner));

    // The seat comes only from a proved key. A name and room password never select a character.
    internal SeatKeys? Identify(CampaignProof proof)
    {
        if (!Offer.Import) _store.CheckAccess(Info.Id, _access.Revision);
        if (proof.Play == _access.Seats[0].Play || _access.Retired.Contains(proof.Play)) return null;
        if (Offer.Import)
        {
            return proof.Replacing == "" && proof.Recovery != "" && proof.Play != proof.Recovery
                ? new SeatKeys(CampaignStore.Identity(proof.Play), proof.Play, proof.Recovery) : null;
        }
        var guests = _access.Seats.Skip(1);
        if (proof.Replacing != "")
        {
            var seat = guests.SingleOrDefault(s => s.Recovery == proof.Replacing);
            if (seat is null || Saved is null) return null;
            var next = new SeatKeys(seat.Owner, proof.Play, proof.Recovery);
            _access.Replace(Saved.Seat(seat.Owner), next);
            return next;
        }
        var known = guests.SingleOrDefault(s => s.Play == proof.Play);
        if (known is not null) return known;
        if (proof.Legacy.Length != 64 || proof.Recovery == "") return null;
        var owner = CampaignStore.Identity(proof.Legacy);
        var index = Array.FindIndex(_access.Seats, s => s.Owner == owner && s.Play == "");
        if (index < 1) return null;
        var enrolled = new SeatKeys(owner, proof.Play, proof.Recovery);
        Change(_access.Replace(index, enrolled));
        return enrolled;
    }

    internal void Approve(SeatKeys next, string replacing)
    {
        var index = Saved?.Seat(next.Owner) ?? -1;
        if (index < 1 || _access.Seats[index].Recovery != replacing)
            throw new InvalidDataException("The recovery request has expired.");
        Change(_access.Replace(index, next));
    }

    internal string Check { get; }
    internal Action<string> Log { get; }
    internal CampaignInfo Info { get; private set; }
    internal Guid Host => _access.Seats[0].Owner;
    internal CampaignSave? Saved { get; private set; }
    internal CampaignOffer Offer { get; private set; }

    internal void CheckCurrent()
    {
        _store.Load(Info);
        _store.CheckAccess(Info.Id, _access.Revision);
    }

    internal void Started()
    {
        Saved = null;
        Offer = Offer with { Import = false };
    }

    internal void Commit(WalkGame game, Guid[] players, string[] names, int encounters, bool automatic)
    {
        var header = new CampaignInfo(Info.Id, Guid.NewGuid(), Info.NextGeneration, Info.Name, DateTime.UtcNow, names)
        {
            Automatic = automatic,
        };
        var next = CampaignSave.Capture(header, game, players, encounters);
        Info = _store.Commit(Info, next, _access.Revision);
        Offer = Offer with { Generation = Info.Generation, Recovery = false };
    }
}
