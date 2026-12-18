namespace WW.Runner.Menus;

/// <summary>A host's local choice. The revision distinguishes different saves even after recovery.</summary>
// new: A campaign has its own identity independent of its display name and its directory.
public sealed record CampaignInfo(Guid Id, Guid Revision, int Generation, string Name, DateTime SavedUtc,
    IReadOnlyList<string> Players, bool Recovery = false)
{
    /// <summary>True for automatic checkpoints in town or on arrival at a new level.</summary>
    public bool Automatic { get; init; }

    /// <summary>The saved level for an arrival, or null for a gathering in town.</summary>
    public int? Level { get; init; }

    /// <summary>One bit per original seat. The host (bit zero) must always return.</summary>
    public int InnMask { get; init; }

    /// <summary>Whether this guest may miss the next session.</summary>
    public bool AtInn(int seat) => (InnMask & (1 << seat)) != 0;

    /// <summary>Newest valid revision when an older copy was selected. A recovery cannot replace a later session.</summary>
    public (Guid Revision, int Generation)? Head { get; init; }

    /// <summary>Keep numbers increasing even when the group chooses an earlier checkpoint.</summary>
    public int NextGeneration => (Head?.Generation ?? Generation) + 1;

    /// <summary>A new world has no checkpoint yet.</summary>
    public static CampaignInfo New(string name) => new(Guid.Empty, Guid.Empty, 0, name, DateTime.MinValue, []);
}

/// <summary>What the guest agrees to join. The room changes whenever the host reopens a campaign.</summary>
// new: Never admit an old greeting to a different world or silently roll a player back.
public sealed record CampaignOffer(Guid Id, Guid Room, int Generation, bool Recovery, bool Import);
