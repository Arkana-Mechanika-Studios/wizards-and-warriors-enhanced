namespace WW.Core.RuleSets;

/// <summary>
/// What a game keeps beyond the original's save (written in the save's gap, beside the rules record): each roster member's skill picks that a level-up could
/// not spend (G23), each roster member's spare rounds of guild training (8.10, <c>TrainingRounds</c>), the marks of the keys a socket holds (X6: the Evil Eye comes back with them), and what the pouches hold (<see cref="Items.PouchContents"/>). Shared by the town and the walk of one game.
/// </summary>
// new: not in the original; the program's own game record (ExtrasRecord writes it)
public sealed class GameExtras
{
    /// <summary>The roster's slots (<c>RosterRules.Slots</c>): one count of waiting picks each.</summary>
    public const int RosterSlots = 15;

    /// <summary>Per roster slot: the skill picks a level-up could not spend (every listed skill at level 12), kept for the next level-up.</summary>
    public byte[] WaitingPicks { get; } = new byte[RosterSlots];

    /// <summary>The most spare rounds of training a member keeps (a count byte in the record).</summary>
    public const int MostRounds = byte.MaxValue;

    /// <summary>Per roster slot: the spare rounds of guild training (each a trainings' word: a bit per guild that trained in it), see <c>TrainingRounds</c>.</summary>
    public List<uint>[] TrainingRounds { get; } = [.. Enumerable.Range(0, RosterSlots).Select(_ => new List<uint>())];

    /// <summary>The item flags of each key kind a socket took (the switch's key used up), given back with the key.</summary>
    public Dictionary<short, byte> SocketMarks { get; } = [];

    /// <summary>What the pouches hold, by the key each pouch's item record keeps.</summary>
    public Items.PouchContents Pouches { get; } = new();

    /// <summary>Whether there is nothing to keep (a save then writes no record).</summary>
    public bool IsEmpty => SocketMarks.Count == 0 && WaitingPicks.All(p => p == 0) && TrainingRounds.All(r => r.Count == 0) && Pouches.IsEmpty && HomeReturn is null;

    /// <summary>The spare rounds of training of the member in roster slot <paramref name="slot"/>; null for a slot outside the roster.</summary>
    public List<uint>? Rounds(int slot) => (uint)slot < RosterSlots ? TrainingRounds[slot] : null;

    /// <summary>A new member takes roster slot <paramref name="slot"/>: nothing an earlier member of the slot left waits for it.</summary>
    public void NewMember(int slot)
    {
        TakePicks(slot);
        Rounds(slot)?.Clear();
    }

    /// <summary>The picks the member in roster slot <paramref name="slot"/> has waiting, taken (0 for a slot outside the roster).</summary>
    public int TakePicks(int slot)
    {
        if ((uint)slot >= RosterSlots)
        {
            return 0;
        }
        var picks = WaitingPicks[slot];
        WaitingPicks[slot] = 0;
        return picks;
    }

    /// <summary>Picks of the member in roster slot <paramref name="slot"/> kept for its next level-up (at most 255).</summary>
    public void KeepPicks(int slot, int picks)
    {
        if ((uint)slot < RosterSlots && picks > 0)
        {
            WaitingPicks[slot] = (byte)Math.Min(byte.MaxValue, WaitingPicks[slot] + picks);
        }
    }

    /// <summary>Where the last Call of Home took the party from, until the return trip uses it up (Fixed, 76); null none.</summary>
    public HomeReturn? HomeReturn { get; set; }
}
