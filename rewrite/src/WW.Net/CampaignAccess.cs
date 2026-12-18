namespace WW.Net;

// new: The owner is the permanent seat ID used by every checkpoint. Empty keys are
// reserved for players who have yet to open a pre-recovery campaign with their old key.
internal sealed record SeatKeys(Guid Owner, string Play, string Recovery)
{
    internal static SeatKeys Pending(Guid owner) => new(owner, "", "");
}

// new: This list belongs to the campaign, outside the rotating game saves.
internal sealed record CampaignAccess(Guid World, Guid Revision, SeatKeys[] Seats, string[] Retired)
{
    internal static CampaignAccess Original(Guid id, Guid[] owners) =>
        new(id, Guid.Empty, [.. owners.Select(SeatKeys.Pending)], []);

    internal void Validate(Guid world)
    {
        if (World != world || Revision == Guid.Empty || Seats is not { Length: >= 2 and <= 6 } ||
            Retired is null || Seats.Any(s => s is null || s.Owner == Guid.Empty) ||
            Seats.Select(s => s.Owner).Distinct().Count() != Seats.Length || Seats[0].Play == "")
        {
            throw new InvalidDataException("Invalid campaign owners.");
        }
        var keys = new HashSet<string>();
        foreach (var key in Retired)
        {
            if (string.IsNullOrEmpty(key) || !keys.Add(key)) throw new InvalidDataException("Invalid key history.");
        }
        foreach (var seat in Seats)
        {
            if (seat.Play == "" && seat.Recovery == "") continue;
            if (seat.Play is null || seat.Recovery is null || !CampaignProof.ValidKey(seat.Play) ||
                !CampaignProof.ValidKey(seat.Recovery) || !keys.Add(seat.Play) || !keys.Add(seat.Recovery))
            {
                throw new InvalidDataException("Invalid or reused campaign key.");
            }
        }
    }

    internal CampaignAccess Replace(int index, SeatKeys next)
    {
        var before = Seats[index];
        if (before.Owner != next.Owner || next.Play == "") throw new InvalidDataException("Wrong campaign owner.");
        var seats = Seats.ToArray();
        seats[index] = next;
        var changed = this with
        {
            Revision = Guid.NewGuid(),
            Seats = seats,
            Retired = before.Play == "" ? Retired : [.. Retired, before.Play, before.Recovery],
        };
        changed.Validate(World);
        return changed;
    }
}
