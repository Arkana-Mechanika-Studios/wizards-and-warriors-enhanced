using System.Text;
using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Runner.Assets;
using WW.Runner.Menus;

namespace WW.Runner.Walk;

/// <summary>One campaign generation. Only the host needs the world, town data and identities.</summary>
// new: The file stores one shared world and one town per player, in the original player order.
public sealed class CampaignSave
{
    private readonly CampaignCheckpoint _world;
    private static readonly UTF8Encoding Text = new(false, true);

    private CampaignSave(CampaignInfo info, int encounters, CampaignCheckpoint world) =>
        (Info, Encounters, _world) = (info, encounters, world);

    /// <summary>The saved checkpoint's identity and display text.</summary>
    public CampaignInfo Info { get; }

    /// <summary>Saved encounter frequency.</summary>
    public int Encounters { get; }

    /// <summary>The room's rules must match the saved world.</summary>
    public string Rules => _world.Rules.ToString();

    /// <summary>Restore room controls before the players choose Ready.</summary>
    public RoomOptions Options => new(_world.SafeMode, _world.Difficulty, Encounters,
        _world.ProtectsTalkers ? RoomOptions.Ours : RoomOptions.Original,
        _world.SharedTimePhase ? RoomOptions.Ours : RoomOptions.Original);

    /// <summary>The original seat number, or -1 for a player outside the group.</summary>
    public int Seat(Guid identity) => Array.FindIndex(_world.Players, p => p.Identity == identity);

    /// <summary>All original owners in player order, including guests who stayed behind.</summary>
    public Guid[] Owners() => _world.Players.Select(p => p.Identity).ToArray();

    /// <summary>The host and every guest who did not stay at an inn must be present.</summary>
    public bool CanResume(IReadOnlyList<Guid> identities) => _world.CanResume(identities, Info.InnMask);

    /// <summary>Capture the whole group between frames. No personal file writer is invoked.</summary>
    public static CampaignSave Capture(CampaignInfo next, WalkGame game, IReadOnlyList<Guid> players, int encounters)
    {
        var world = CampaignCheckpoint.Capture(game, players, arrival: next.Automatic && !game.WorldSetAside);
        Require(next.Players.Count == players.Count);
        var innMask = 0;
        foreach (var seat in game.Seats.Where(s => s.StayingAtInn)) innMask |= 1 << seat.Number;
        return new CampaignSave(next with { InnMask = innMask, Level = world.Arrival?.Level.Spoke }, encounters, world);
    }

    /// <summary>Build a detached game. The caller attaches it only after the whole group succeeds.</summary>
    public WalkGame Resume(IGameFiles files, IReadOnlyList<Guid> identities)
    {
        var game = _world.Resume(files, identities, Info.InnMask);
        foreach (var seat in game.Seats) seat.PlayerName = Info.Players[seat.Number];
        return game;
    }

    /// <summary>Write the payload. The host adds the format version and checksum.</summary>
    public void Write(BinaryWriter writer)
    {
        writer.Write(Info.Id.ToByteArray());
        writer.Write(Info.Revision.ToByteArray());
        writer.Write(Info.Generation);
        writer.Write(Info.SavedUtc.Ticks);
        WriteBlock(writer, Text.GetBytes(Info.Name));
        writer.Write(_world.WorldSeed);
        writer.Write((int)_world.Rules);
        writer.Write(_world.Difficulty);
        writer.Write(Encounters);
        writer.Write(_world.SafeMode);
        writer.Write(_world.ProtectsTalkers);
        writer.Write(_world.SharedTimePhase);
        writer.Write(_world.Players.Length);
        for (var i = 0; i < _world.Players.Length; i++)
        {
            var town = _world.Players[i];
            writer.Write(town.Identity.ToByteArray());
            WriteBlock(writer, Text.GetBytes(Info.Players[i]));
            writer.Write(town.Town);
            writer.Write(town.Member ?? -1);
            writer.Write(town.Seed);
            writer.Write(town.Greeting);
            writer.Write(town.InstalledSegments);
            WriteBlock(writer, town.Archive);
            WriteBlock(writer, town.Extras);
            WriteBlock(writer, town.Roster);
        }
        writer.Write((byte)Info.InnMask);
        if (_world.Arrival is { } arrival)
        {
            foreach (var slot in arrival.Slots) writer.Write((byte)slot);
            writer.Write(arrival.Helpers);
            WriteBlock(writer, arrival.Pack());
        }
    }

    private static void WriteBlock(BinaryWriter writer, byte[] bytes)
    {
        writer.Write(bytes.Length);
        writer.Write(bytes);
    }

    /// <summary>Read a verified payload. Check bounds before allocating or opening a town.</summary>
    public static CampaignSave Read(BinaryReader reader, bool automatic = false, bool hasInnMask = true, bool hasLevel = false)
    {
        var id = ReadId(reader);
        var revision = ReadId(reader);
        var generation = reader.ReadInt32();
        var ticks = reader.ReadInt64();
        var name = ReadName(reader);
        var seed = reader.ReadUInt32();
        var rules = (RulePreset)reader.ReadInt32();
        var difficulty = reader.ReadInt32();
        var encounters = reader.ReadInt32();
        var safe = reader.ReadInt32();
        var talks = Flag(reader);
        var phase = Flag(reader);
        var count = reader.ReadInt32();
        Require(generation is > 0 and < int.MaxValue && ticks > 0 && ticks <= DateTime.MaxValue.Ticks);
        Require(count is >= 2 and <= 6 && Enum.IsDefined(rules));
        Require(difficulty is >= 0 and <= 2 && encounters is >= 0 and <= 2 && safe is >= 0 and <= 3);

        var names = new string[count];
        var towns = new CampaignTown[count];
        for (var i = 0; i < count; i++)
        {
            var identity = ReadId(reader);
            names[i] = ReadName(reader);
            var town = reader.ReadInt32();
            var member = reader.ReadInt32();
            Require(town is >= 0 and <= 2 && member >= -1);
            towns[i] = new CampaignTown(identity, town, member < 0 ? null : member, reader.ReadUInt32(),
                Flag(reader), Flag(reader), Block(reader, 64 << 20), Block(reader, 8 << 20), Block(reader, 2 << 20));
            try
            {
                ValidateTown(towns[i]);
            }
            catch (Exception error) when (error is WW.Content.ContentFormatException or ArgumentException or OverflowException)
            {
                throw new InvalidDataException("A saved town is damaged.", error);
            }
        }
        Require(towns.Select(t => t.Identity).Distinct().Count() == count);
        Require(!hasInnMask || reader.BaseStream.Position < reader.BaseStream.Length);
        var innMask = hasInnMask ? reader.ReadByte() : 0;
        Require((innMask & 1) == 0 && innMask < (1 << count));
        var arrival = hasLevel ? ReadArrival(reader, towns, innMask, rules) : null;
        Require(reader.BaseStream.Position == reader.BaseStream.Length);
        var info = new CampaignInfo(id, revision, generation, name, new DateTime(ticks, DateTimeKind.Utc), names)
        {
            Automatic = automatic,
            InnMask = innMask,
            Level = arrival?.Level.Spoke,
        };
        return new CampaignSave(info, encounters, new CampaignCheckpoint(seed, rules, difficulty, safe, talks, phase, towns) { Arrival = arrival });
    }

    private static CampaignArrival ReadArrival(BinaryReader reader, CampaignTown[] towns, int innMask, RulePreset rules)
    {
        Require(reader.BaseStream.Length - reader.BaseStream.Position >= towns.Length + GameArchive.Segments + sizeof(int));
        var slots = reader.ReadBytes(towns.Length).Select(slot => (int)slot).ToArray();
        var helpers = reader.ReadBytes(GameArchive.Segments);
        var contents = Block(reader, 64 << 20);
        try
        {
            var arrival = new CampaignArrival(SaveGameReader.Parse(contents), slots, helpers);
            arrival.Validate(towns, innMask, rules);
            return arrival;
        }
        catch (Exception error) when (error is WW.Content.ContentFormatException or ArgumentException or OverflowException or IndexOutOfRangeException)
        {
            throw new InvalidDataException("A saved level is damaged.", error);
        }
    }

    private static void ValidateTown(CampaignTown town)
    {
        // The original archive reader tolerates absent sections. A campaign may only contain
        // complete archives produced by our writer, with the roster stored separately.
        var archive = GameArchive.Parse(town.Archive);
        Require(archive.File(GameArchive.RosterFile) is null && archive.Bytes().AsSpan().SequenceEqual(town.Archive));
        Require(ExtrasRecord.Parse(town.Extras).Problem is null);
        RosterFile.RequireComplete(town.Roster);
        if (town.Member is int slot)
        {
            var roster = new RosterFile(town.Roster);
            Require((uint)slot < roster.Places.Length && roster.Places[slot] != 0 && roster.Read(slot).RosterSlot == slot);
        }
    }

    private static byte[] Block(BinaryReader reader, int limit)
    {
        var size = reader.ReadInt32();
        Require(size >= 0 && size <= limit && size <= reader.BaseStream.Length - reader.BaseStream.Position);
        var bytes = reader.ReadBytes(size);
        Require(bytes.Length == size);
        return bytes;
    }

    private static string ReadName(BinaryReader reader)
    {
        string name;
        try { name = Text.GetString(Block(reader, 256)); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid campaign text.", error); }
        Require(!string.IsNullOrWhiteSpace(name) && !name.Any(char.IsControl));
        return name;
    }

    private static Guid ReadId(BinaryReader reader)
    {
        var bytes = reader.ReadBytes(16);
        Require(bytes.Length == 16);
        var id = new Guid(bytes);
        Require(id != Guid.Empty);
        return id;
    }

    private static bool Flag(BinaryReader reader) => reader.ReadByte() switch
    {
        0 => false,
        1 => true,
        _ => throw new InvalidDataException("Invalid campaign flag."),
    };

    private static void Require(bool valid)
    {
        if (!valid) throw new InvalidDataException("Invalid campaign data.");
    }
}
