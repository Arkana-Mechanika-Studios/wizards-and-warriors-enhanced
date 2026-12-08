using WW.Core.Screens;
using WW.Core.Composition;

namespace WW.Runner.Screens;

/// <summary>
/// The walk's party as the town's hub reads it. STAND-IN(-): the town's own roster: the original moves the party's records to the town's copies when the level
/// is left (ReturnParty_, PartyToLocal_) and reads those; here the hub reads the walk's creature slots and the save's names.
/// </summary>
// orig: ReturnParty_, PartyToLocal_ (d6spoke.c); gLocalN, gLocalI and the members' records the hub reads
internal sealed class WalkTownParty(WalkWorld world, StartingGame start, bool warship) : ITownParty
{
    /// <inheritdoc/>
    public int Count => world.World.Party.Count;

    /// <inheritdoc/>
    public bool HasWarship => warship;

    /// <inheritdoc/>
    public int Member(int place) => world.World.Party[place];

    /// <inheritdoc/>
    public string Name(int member) => start.Texts?.MemberNames is { } names && member < names.Count ? names[member] ?? "" : $"member {member}";

    /// <inheritdoc/>
    /// <remarks>STAND-IN(-): the creature's death state in place of the record's word at +412 (0 for a member who can lead).</remarks>
    public bool CanLead(int member) => world.Creatures[member].DeathState == 0;
}

/// <summary>No party: the hub after the game ended in the world, the party gone to the inn.</summary>
// orig: PartyToInn_ (d6spoke.c) empties the town's party (gLocalN 0); STAND-IN(-): the roster it fills
internal sealed class NoTownParty : ITownParty
{
    /// <inheritdoc/>
    public int Count => 0;

    /// <inheritdoc/>
    public bool HasWarship => false;

    /// <inheritdoc/>
    public int Member(int place) => throw new ArgumentOutOfRangeException(nameof(place), "the party is empty");

    /// <inheritdoc/>
    public string Name(int member) => "";

    /// <inheritdoc/>
    public bool CanLead(int member) => false;
}
