using WW.Content.Saves;
using WW.Core.Characters;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// The town's party as a town screen shows it at the right (<see cref="ScreenParty"/>): each member's panel read from its record, as the original
/// draws a town's party box without a creature behind it: the hit points of the record, the second bar full, the role's icon and armour, the jewel, the
/// level mark, the life's status icon and the dead portrait. Read only: no rule reads it, no frame's hash sees it. The arrays are pinned for this object's
/// life, so a frame's addresses stay valid until the next.
/// </summary>
// orig: LPCStatusUpdate_ (d6pc.c): PCPartyBox_(&lpc[gLocalI[s]], -1, s, ...) for each place
// orig: PCPartyBox_ (d6pc.c)
// with no creature (edx -1): the bar of +0xF6 over +0xF8, the second bar full (56 of 56), the level mark of +0x110 >= +0x114
// orig: PlotStatusIcons_ (d6pc.c): the life icon of +0x19C; DrawPartyPortrait_ (d6pc.c): the dead portrait at +0x19C >= 3
// orig: DrawPartyShield_ (d6pc.c); MyPCPortrait_ (monster.c) for the portrait
public sealed unsafe class TownPartyBuffer
{
    private const int Dead = 3, LastLifeIcon = 5, FullBar = 1;

    // the second bar drawn full: the stamina whole (the fatigue limit over itself; one over one for a record without one), which the bar's help line reads
    private static int Stamina(PartyMember m) => m.FatigueLimit > 0 ? m.FatigueLimit : FullBar;
    private readonly ScreenMember[] _members = GC.AllocateArray<ScreenMember>(TownParty.Size, pinned: true);
    private readonly char[] _names = GC.AllocateArray<char>(TownParty.Size * PartyMember.NameBytes, pinned: true);

    /// <summary>The panels of the town's party, in its places, each member's portrait read from its whole record in the roster.</summary>
    public ScreenParty Party(TownParty party, RosterFile roster) =>
        Rows([.. Enumerable.Range(0, party.Count).Select(place => party.Member(place)).Select(slot => party.Records[slot]!)
            .Select((m, place) => new PartyRow(m, m.NameText, LevelLoader.PortraitOf(roster.RecordOf(m)), m.HitPoints, m.MaxHitPoints, party.Member(place) == party.Steered))]);

    /// <summary>The panels of <paramref name="rows"/>, in their order (a session's party: every player's member, v18i).</summary>
    public ScreenParty Rows(IReadOnlyList<PartyRow> rows)
    {
        var used = 0;
        var count = Math.Min(rows.Count, _members.Length);
        for (var place = 0; place < count; place++)
        {
            var (m, text, portrait, hitPoints, mostHitPoints, steered) = rows[place];
            var name = text.AsSpan(0, Math.Min(text.Length, _names.Length - used));
            name.CopyTo(_names.AsSpan(used));
            var life = m.Petrified;
            _members[place] = new ScreenMember(used, name.Length, portrait, life >= Dead ? WorldValues.DeadPortrait(m) : -1, hitPoints, mostHitPoints,
                Stamina(m), Stamina(m), m.ClassCode, m.ArmorClass, m.Group, life is > 0 and <= LastLifeIcon ? life : 0,
                m.Experience >= m.NextLevelExperience && m.NextLevelExperience > 0, steered);
            used += name.Length;
        }
        fixed (ScreenMember* first = _members)
        fixed (char* chars = _names)
        {
            return new ScreenParty(first, count, chars, used);
        }
    }
}

/// <summary>A member's panel in a party's column: its record, its name, its portrait's number, its hit points now and at most, and whether its player steers it.</summary>
/// <param name="Member">The member's record (its role, armour, group, life, experience).</param>
/// <param name="Name">Its name as shown (a member in the world: the walk's name of it).</param>
/// <param name="Portrait">Its portrait's number (<c>portrait/PCHEADnn</c>).</param>
/// <param name="HitPoints">Its hit points now (a member in the world: its creature's).</param>
/// <param name="MostHitPoints">Its largest hit points.</param>
/// <param name="Steered">The player whose column it is steers it.</param>
// new: one row of TownPartyBuffer.Rows (a town's party, or a session's every member, v18i)
public readonly record struct PartyRow(PartyMember Member, string Name, int Portrait, int HitPoints, int MostHitPoints, bool Steered);
