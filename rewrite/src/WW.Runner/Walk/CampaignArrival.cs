using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Core.Screens;

namespace WW.Runner.Walk;

// new: Zero means the seat stayed in town. Other values are the original party slot plus one.
// Party slots can be sparse and need not match the order of either lobby.
internal sealed record CampaignArrival(SaveGame Level, int[] Slots, byte[] Helpers)
{
    internal int SeatFor(int slot) => Array.IndexOf(Slots, slot + 1);

    internal SavedMember? Traveller(int seat) =>
        Slots[seat] == 0 ? null : Level.Members.Single(m => m.Slot == Slots[seat] - 1);

    // Pack only the active level here. The host town already contains earlier maps and shared pouches.
    internal byte[] Pack() => WalkSave.Write(Level, [], WorkingFiles.Empty, null);

    internal void Validate(CampaignTown[] towns, int innMask, RulePreset rules)
    {
        if (Level.Spoke is < 0 or >= GameArchive.Segments || Level.Segment is null ||
            Level.GameRules.Preset != rules || Level.ModMarks.Count != 0 ||
            !Level.PartySlots.Contains(Level.Steered) || Level.PartySlots.Distinct().Count() != Level.PartySlots.Count ||
            Level.Members.Count != Level.PartySlots.Count || Slots.Count(s => s != 0) != Level.Members.Count ||
            !Level.Members.Select(m => m.Slot).Order().SequenceEqual(Level.PartySlots.Order()))
        {
            throw new InvalidDataException("Invalid party or level in a campaign checkpoint.");
        }

        var occupied = 0;
        foreach (var member in Level.Members)
        {
            var seat = SeatFor(member.Slot);
            if (seat < 0 || (innMask & (1 << seat)) != 0 || towns[seat].Member is not null)
            {
                throw new InvalidDataException("A travelling player must have exactly one active character.");
            }
            var record = member.Record.ToArray();
            var slot = MemberRecordBytes.Read(record).RosterSlot;
            var roster = towns[seat].Roster;
            if ((uint)slot >= RosterRules.Slots || new RosterFile(roster).Places[slot] == 0 ||
                !roster.AsSpan(RosterRules.PlaceOf(slot), record.Length).SequenceEqual(record))
            {
                throw new InvalidDataException("The level character does not match the player's roster.");
            }
            occupied |= 1 << member.Slot;
        }
        if (Helpers.Any(mask => (mask & ~occupied) != 0))
        {
            throw new InvalidDataException("A damage contributor has no active character.");
        }
    }
}
