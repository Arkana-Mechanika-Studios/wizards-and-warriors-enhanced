using WW.Core.Characters;

namespace WW.Core.Screens;

/// <summary>
/// The roster file (<c>ROSTER.DAT</c>): fifteen slots, each a record and a value, and a header of the slots' places. A slot is in use when its
/// place is not 0; its value is 0 at the inn, 2 in the party being made, 1 out on an adventure. The product keeps it as the original's file.
/// </summary>
// orig: _rosterHead (pccreate.c); its values (rosterVal)
// orig: OpenRoster_, LoadRoster_, LoadPC_, SavePC_, SaveRosterHead_ (pccreate.c)
public interface IRoster
{
    /// <summary>The header's places of the records (<c>rosterHead</c>), 0 for a free slot.</summary>
    int[] Places { get; }

    /// <summary>The header's values (<c>rosterVal</c>).</summary>
    int[] Values { get; }

    /// <summary>A slot's record, read from the file (a copy).</summary>
    PartyMember Read(int slot);

    /// <summary>A record written to its slot with its value, the header with it (<c>SavePC_</c>).</summary>
    void Write(int slot, PartyMember member, int value);

    /// <summary>A record written at its slot's place, the header's places and values as they are (<c>RecordPC_</c>'s write).</summary>
    // orig: RecordPC_ (pccreate.c); lseek to rosterHead[slot], write of the record
    void WriteRecord(int slot, PartyMember member);

    /// <summary>The header written again (the values changed).</summary>
    void WriteHeader();
}

/// <summary>The roster's rules over its file.</summary>
// orig: LoadRoster_, SavePC_ (pccreate.c); as the original behaves
public static class RosterRules
{
    /// <summary>How many slots the roster has.</summary>
    public const int Slots = 15;

    /// <summary>A record's size and the header's, which place slot n's record at 120 + 10,232 n.</summary>
    public const int RecordBytes = 10232, HeaderBytes = 120;

    /// <summary>The slots in use, in order (<c>PCList</c>).</summary>
    public static IReadOnlyList<int> Listed(IRoster roster) => [.. Enumerable.Range(0, Slots).Where(s => roster.Places[s] != 0)];

    /// <summary>The first free slot, -1 when the roster is full.</summary>
    public static int FreeSlot(IRoster roster) => Array.IndexOf(roster.Places, 0);

    /// <summary>
    /// A game begins: every member is back at the inn. The original keeps out on an adventure the members of a game whose archive is in the folder (the
    /// revert's); the product keeps no such archive, so all come back.
    /// </summary>
    // orig: PartyResetToInn_ (pccreate.c); as the original behaves: without D6ARCHIV.DAT every value 0, with it the values 2
    public static void ResetToInn(IRoster roster)
    {
        Array.Clear(roster.Values);
        roster.WriteHeader();
    }

    /// <summary>The place <c>SavePC_</c> gives slot n's record.</summary>
    public static int PlaceOf(int slot) => HeaderBytes + RecordBytes * slot;
}

/// <summary>
/// The town's party: up to six records of this machine's player (<c>_lpc</c>), the slots in use (<c>gLocalS</c>), the party's order of them
/// (<c>gLocalI</c>, <c>gLocalN</c>) and the member steered (<c>gConPC</c>). The inn fills it from the roster; the town's hub shows it.
/// </summary>
// orig: _lpc, _gLocalI, _gLocalS, _gLocalN, _gConPC (d6glob.c)
public sealed class TownParty : ITownParty
{
    /// <summary>The most members.</summary>
    public const int Size = 6;

    private readonly List<int> _order = [];

    /// <summary>The records by slot (null for a slot not in use).</summary>
    public PartyMember?[] Records { get; } = new PartyMember?[Size];

    /// <summary>The slots in the party's order.</summary>
    public IReadOnlyList<int> Order => _order;

    /// <summary>The slot of the member steered (<c>gConPC</c>).</summary>
    public int Steered { get; set; }

    /// <inheritdoc/>
    public int Count => _order.Count;

    /// <inheritdoc/>
    /// <remarks>The shipyard sets the same word the hub and the save header read.</remarks>
    // orig: _gPartyWarshipFlag (townyard.c)
    public bool HasWarship { get => Guild.Warship != 0; set => Guild.Warship = value ? 1 : 0; }

    /// <summary>The flags the shipyard and all guildmasters share.</summary>
    public Scripts.GuildFlags Guild { get; } = new();

    /// <inheritdoc/>
    public int Member(int place) => _order[place];

    /// <inheritdoc/>
    public void Move(int from, int to) => PartyDrag.Reorder(_order, from, to);

    /// <inheritdoc/>
    public string Name(int member) => Records[member]?.NameText ?? "";

    /// <inheritdoc/>
    /// <remarks>The record's life word (+0x19C): 0 for a member alive.</remarks>
    public bool CanLead(int member) => Records[member] is { Petrified: 0 };

    /// <summary>A record joins at the first free slot, last in the order; the first member is steered. Its slot.</summary>
    // orig: Deep6TownInn_ (pccreate.c); as the original behaves
    public int Add(PartyMember member)
    {
        var slot = Array.FindIndex(Records, r => r is null);
        Records[slot] = member;
        _order.Add(slot);
        if (_order.Count == 1)
        {
            Steered = _order[0];
        }
        return slot;
    }

    /// <summary>A member leaves: its slot freed, the order closed up, the first steered.</summary>
    // orig: Deep6TownInn_ (pccreate.c); as the original behaves
    public void Remove(int slot)
    {
        Records[slot] = null;
        _order.Remove(slot);
        Steered = _order.Count > 0 ? _order[0] : 0;
    }

    /// <summary>Everyone leaves (the party goes back to the roster's slots: the caller writes them).</summary>
    // orig: PartyToInn_ (pccreate.c); gLocalN, gLocalI and gLocalS cleared
    public void Clear()
    {
        Array.Clear(Records);
        _order.Clear();
        Steered = 0;
    }

    /// <summary>The neighbour of a slot in the party's order, around the ends (the previous with <paramref name="next"/> false).</summary>
    // orig: LPCSTATUSNextButton_, LPCSTATUSPrevButton_ (pcinvent.c)
    // as the original behaves: a slot not in the order counts as after the last
    public int Step(int slot, bool next)
    {
        var place = _order.IndexOf(slot);
        place = place < 0 ? _order.Count : place;
        return _order[next ? (place + 1) % _order.Count : (place - 1 + _order.Count) % _order.Count];
    }

    /// <summary>The records in the party's order.</summary>
    public IReadOnlyList<PartyMember> Members => [.. _order.Select(s => Records[s]!)];
}
