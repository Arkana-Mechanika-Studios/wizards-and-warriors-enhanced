using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Core.Screens;
using WW.Runner.Assets;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

// new: Shared campaigns stop at town hubs or a quiet level arrival. The host owns the world archive. Each town owns its
// shops, guild flags and roster. All the characters' pouch keys refer to the host's one shared table.
internal sealed record CampaignCheckpoint(
    uint WorldSeed, RulePreset Rules, int Difficulty, int SafeMode, bool ProtectsTalkers, bool SharedTimePhase,
    CampaignTown[] Players)
{
    internal CampaignArrival? Arrival { get; init; }

    // Supply identities in seat order, including the host.
    internal static CampaignCheckpoint Capture(WalkGame game, IReadOnlyList<Guid> identities, bool arrival = false)
    {
        if (!game.World.InSession || (!arrival && !game.WorldSetAside) || game.HasUnfinishedGifts ||
            game.Seats.Count != identities.Count || identities.Count is < 2 or > 6 ||
            identities.Contains(Guid.Empty) || identities.Distinct().Count() != identities.Count)
        {
            throw new InvalidOperationException("The whole campaign group must be back in town.");
        }
        var rules = game.World.GameRules;
        if (!rules.IsPlainPreset || rules.Mods.Count != 0)
        {
            throw new InvalidOperationException("A shared campaign supports unmodified Classic and Fixed games.");
        }

        var level = arrival ? game.CaptureArrival() : null;
        var players = game.Seats.Select(seat => CampaignTown.Capture(seat, identities[seat.Number], level?.Traveller(seat.Number))).ToArray();
        return new(game.World.RandomSeed, rules.Preset, game.Start.Difficulty, game.World.SafeMode,
            game.ProtectsTalkers, game.SharedTimePhase, players) { Arrival = level };
    }

    // Keep the host first. Only guests who chose to stay behind can miss this session.
    internal bool CanResume(IReadOnlyList<Guid> identities, int innMask)
    {
        if (Players.Length is < 2 or > 6 || identities.Count == 0 || identities[0] != Players[0].Identity ||
            identities.Contains(Guid.Empty) || identities.Distinct().Count() != identities.Count) return false;

        var joining = identities.ToHashSet();
        for (var i = 0; i < Players.Length; i++)
        {
            if (!joining.Remove(Players[i].Identity) && (innMask & (1 << i)) == 0) return false;
        }
        return joining.Count == 0;
    }

    internal WalkGame Resume(IGameFiles files, IReadOnlyList<Guid> identities, int innMask = 0)
    {
        if (!CanResume(identities, innMask) || !Enum.IsDefined(Rules))
        {
            throw new InvalidDataException("This checkpoint belongs to a different campaign group or rule set.");
        }

        var host = Players[0];
        var home = host.Open(files);
        var start = Arrival is null
            ? NewGameWorld.FromTown(home, TownGates.Leads(host.Town, 0, 0).Spoke, home.Folder, WorldSeed)
            : LevelLoader.Load(Arrival.Level with { Extras = home.Folder.Extras }, files);
        start = start with { Game = start.Game with { GameRules = GameRules.Of(Rules), Difficulty = Difficulty, RandomSeed = WorldSeed } };
        var game = Arrival is null ? WalkGame.ResumeInTown(start, home) : new WalkGame(start) { Home = home };
        game.ProtectsTalkers = ProtectsTalkers;
        game.SharedTimePhase = SharedTimePhase;
        if (Arrival is null) game.StartSessionInTown(SafeMode, host.Town);
        else game.StartAtArrival(Arrival, SafeMode);
        host.Restore(home);

        // Once-per-player world events use bits indexed by player number. Reserve the original
        // seats even when guests arrive in another order. Each connection must claim its saved seat.
        foreach (var player in Players.Skip(1))
        {
            var town = player.Open(files);
            var seat = game.AddSeat(town);
            player.Restore(town);
            if (!identities.Contains(player.Identity) && !seat.TryStayAtInn())
            {
                throw new InvalidDataException("The saved guest cannot stay at the inn.");
            }
        }
        if (Arrival is not null) game.RestoreTravellers(Arrival);
        game.World.Random.Reseed(WorldSeed);
        return game;
    }
}

// new: A campaign town keeps its roster even if its player has no active character.
internal sealed record CampaignTown(
    Guid Identity, int Town, int? Member, uint Seed, bool Greeting,
    bool InstalledSegments, byte[] Archive, byte[] Extras, byte[] Roster)
{
    internal static CampaignTown Capture(WalkSeat seat, Guid identity, SavedMember? traveller)
    {
        if ((traveller is null && !seat.ReadyForCampaignSave) || seat.Town is not { } town)
        {
            throw new InvalidOperationException($"Player {seat.Number + 1} must finish their action and return to the town hub.");
        }

        // Copy the active character over the last roster record without calling the player's file writer.
        var roster = new RosterFile(town.RosterBytes());
        var member = town.Party.Members.SingleOrDefault();
        var record = traveller?.Record.ToArray() ?? (member is null ? null : town.Roster.RecordOf(member));
        if (record is not null)
        {
            var slot = member?.RosterSlot ?? MemberRecordBytes.Read(record).RosterSlot;
            if ((uint)slot >= roster.Places.Length || roster.Places[slot] == 0)
            {
                throw new InvalidOperationException("The active character has no campaign roster slot.");
            }
            roster.EditRecord(slot, bytes => record.CopyTo(bytes, 0));
        }
        var archive = town.Folder.Files.Copy();
        archive.Set(GameArchive.RosterFile, null);
        archive.Warship = town.Party.Guild.Warship;
        archive.UniqueBits = unchecked((int)town.Party.Guild.Unique);
        return new(identity, town.Town, member?.RosterSlot, town.Random.Seed, town.GarethGreeting,
            town.Folder.UseInstalledSegments, archive.Bytes(), ExtrasRecord.Write(town.Folder.Extras), roster.Bytes());
    }

    internal TownGame Open(IGameFiles files)
    {
        RosterFile.RequireComplete(Roster);
        var extras = ExtrasRecord.Parse(Extras);
        if (extras.Problem is not null || Town is < 0 or > 2)
        {
            throw new InvalidDataException("Invalid town or extra campaign data.");
        }
        var folder = WorkingFiles.FromCheckpoint(GameArchive.Parse(Archive), extras.Extras, InstalledSegments);
        // Seat creation normally imports a personal roster and assigns new pouch keys. Attach the
        // empty town first so the saved characters keep their existing keys when restored below.
        return TownGame.Open(files, null, _ => { }, Seed, folder);
    }

    internal void Restore(TownGame town)
    {
        town.Roster.Restore(Roster);
        if (Member is int slot)
        {
            if ((uint)slot >= town.Roster.Places.Length || town.Roster.Places[slot] == 0)
            {
                throw new InvalidDataException("The selected campaign character is missing.");
            }
            var member = town.Roster.Read(slot);
            member.Player = town.LocalPlayer;
            town.Party.Add(member);
        }
        town.GarethGreeting = Greeting;
        town.OpenHub(Town);
        town.Random.Reseed(Seed);
    }
}
