using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Tests;
using WW.Runner.Walk;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    // One private, disposable directory per PC. No LAN listener, session tape or personal writers.
    private sealed class CampaignGroup(Side fixture, string? proof = null) : IDisposable
    {
        private readonly DirectoryInfo? _root = proof is null ? Directory.CreateTempSubdirectory("deep7-tests-") : null;
        public MemorySessionNetwork Network { get; } = new();
        public List<string> Log { get; } = [];
        public string Root => proof ?? _root!.FullName;
        public string Folder(string pc) => Path.Combine(Root, pc);
        public Func<string, FileStream>? OpenTemporary { get; set; }
        public RulePreset Preset { get; init; } = RulePresets.ForNewGames;
        public string[] RuleMods { get; init; } = [];
        public CampaignStore Store => OpenTemporary is null ? new(Folder("host"))
            : new(Folder("host")) { OpenTemporary = OpenTemporary };

        // Each player brings pouch number one. A potion's condition identifies the owner.
        private static (byte[] Roster, byte[] Pouches) PersonalFiles(string pc)
        {
            var roster = new RosterFile(Rig.Roster());
            var slot = Array.FindIndex(roster.Places, p => p > 0);
            var member = roster.Read(slot);
            var extras = new GameExtras();
            member.Items[9].Id = 95;
            var potion = new InventoryItem { Id = 8, Charges = 1, Condition = (short)(pc == "host" ? 21 : 56) };
            extras.Pouches.Open(member.Items[9]).Add(new PouchItem(0, potion));
            roster.WriteRecord(slot, member);
            return (roster.Bytes(), ExtrasRecord.Write(extras));
        }

        public Driver Open(string pc, bool import = true)
        {
            var settings = new GameSettings { Rules = RulePresets.Name(Preset) };
            var rules = new SessionRules(SessionRules.ThisBuild, WalkGame.RulesForNewGames(settings), RuleMods);
            var personal = import ? PersonalFiles(pc) : default;
            var side = new SessionSide(fixture.Files, rules, "ordinary-token",
                () => import ? personal.Roster : throw new InvalidOperationException("read personal roster on resume"),
                () => import ? TownGame.StartingPlayerFiles(fixture.Files, pouches: personal.Pouches) : throw new InvalidOperationException("read town on resume"))
            {
                Campaigns = pc == "host" ? Store : new CampaignStore(Folder(pc)),
                PlayerSettings = () => settings,
                Log = Log.Add,
                RosterReturned = _ => Assert.Fail("campaign replaced personal roster"),
                FilesReturned = _ => Assert.Fail("campaign replaced personal shop files"),
                MakeGame = (_, _) => throw new InvalidOperationException("used personal game factory"),
            };
            return new Driver(new SessionFlow(Network, MultiplayerWords.English, side, _ => null, (_, _) => { }));
        }

        public Driver Choose(int choice, string? code = null)
        {
            var host = Open("host", import: choice == 0);
            host.Turn(typed: [.. "Gwen"u8, Return]);
            host.Turn(typed: [Return]);
            host.Turn(typed: [Return]);
            host.Turn(typed: [Return]);
            Assert.Equal(WizardPage.Adventure, host.Wizard.Page);
            host.Click(MenuCommand.Pick, 1);
            host.Turn(typed: [Return]);
            Assert.Equal(WizardPage.Campaigns, host.Wizard.Page);
            host.Click(MenuCommand.Pick, choice);
            if (code is null) host.Turn(typed: [Return]);
            else host.Click(MenuCommand.LostKey);
            host.Turn(typed: [.. "secret-room"u8, Return]);
            if (code is not null) host.Turn(typed: [.. code.Select(c => (byte)c), Return]);
            return host;
        }

        public Driver Host(int choice = 0)
        {
            var host = Choose(choice);
            Assert.True(host.Stage == FlowStage.Room, string.Join(" ", Log));
            if (host.Host!.Offer!.Recovery)
            {
                Assert.Contains("Restore checkpoint", string.Join(" ", host.Room!.Notice!));
                host.Turn(typed: [Return]);
            }
            return host;
        }

        public Driver Ready(Driver host, string pc, bool import = true)
        {
            var guest = Open(pc, import);
            guest.Join(pc, "secret-room", () => host.Turn());
            Settle(host, guest);
            Assert.True(guest.Stage == FlowStage.Room, string.Join(" ", Log));
            if (host.Host!.Offer!.Recovery)
            {
                Assert.Contains("Recover checkpoint", string.Join(" ", guest.Room!.Notice!));
            }
            if (guest.Room!.Notice is not null) guest.Turn(typed: [Return]);
            guest.Click(MenuCommand.Ready);
            Settle(host, guest);
            return guest;
        }

        public NetHost Start(Driver host, params Driver[] guests)
        {
            host.Click(MenuCommand.StartGame);
            Assert.True(host.Stage == FlowStage.Hosting, string.Join(" ", Log));
            var session = host.Host!;
            Assert.Null(session.Tape);
            session.Tick(SeatsTests.Idle(1));
            Settle(guests);
            Assert.All(guests, guest => Assert.Equal(FlowStage.Playing, guest.Stage));
            return session;
        }

        public CampaignInfo Save(NetHost host)
        {
            var previous = host.Offer!.Generation;
            var result = host.SaveCampaign();
            Assert.True(result.Saved, result.Notice + " " + string.Join(" ", Log));
            var saved = Assert.Single(Store.List(Log.Add));
            Assert.True(saved.Generation > previous);
            Assert.Equal(saved.Generation, host.Offer.Generation);
            Assert.False(saved.Automatic);
            return saved;
        }

        public void Dispose() => _root?.Delete(recursive: true);
    }

    [Fact]
    public void CampaignRestartKeepsRoomOptionsAndSeparatesMatchingPouchNumbers()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        // Set this to an empty private test directory to repeat the read in a second process.
        var proof = Environment.GetEnvironmentVariable("WW_CAMPAIGN_STORE_PROOF");
        using var group = new CampaignGroup(fixture, proof);
        var options = new RoomOptions(3, 2, 0, RoomOptions.Ours, RoomOptions.Ours);
        if (!Directory.Exists(group.Folder("host")))
        {
            using var host = group.Host();
            host.Host!.Act(new RoomAct(RoomActKind.Options, Options: options));
            using var guest = group.Ready(host, "Bo");
            var session = group.Start(host, guest);
            CheckPouches(session.Game!);
            Assert.True(Assert.Single(group.Store.List(group.Log.Add)).Automatic);
        }
        using var resumed = group.Host(1);
        Assert.Equal(options, resumed.Host!.Room.Options);
        resumed.Host.Act(new RoomAct(RoomActKind.Options, Options: new RoomOptions()));
        Assert.Equal(options, resumed.Host.Room.Options);
        using var returning = group.Ready(resumed, "Bo", import: false);
        var restored = group.Start(resumed, returning);
        CheckPouches(restored.Game!);
        Assert.Equal(1, returning.Flow.CampaignGeneration);
    }

    private static void CheckPouches(WalkGame game)
    {
        foreach (var seat in game.Seats)
        {
            var roster = new RosterFile(seat.Town!.RosterBytes());
            var member = roster.Read(Array.FindIndex(roster.Places, p => p > 0));
            var potion = Assert.Single(game.Folder.Extras.Pouches.Of(member.Items[9])).Item;
            Assert.Equal(seat.Number == 0 ? 21 : 56, potion.Condition);
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CampaignGuestKeepsItsTownAcrossLossAndReversedJoinOrder(bool dropDuringWrite)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var cut = false;
        group.OpenTemporary = path =>
        {
            // The host has frozen a complete snapshot. A lost connection cannot split the write.
            if (cut && Path.GetFileName(path) == "writing.tmp") MemoryNetwork.Cut(group.Network.Ends[0]);
            return File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        };
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        using (var cy = group.Ready(host, "Cy"))
        {
            var session = group.Start(host, bo, cy);
            var game = session.Game!;
            game.Seats[1].Town!.Party.Guild.Unique = 71;
            game.Seats[2].Town!.Party.Guild.Unique = 91;
            cut = dropDuringWrite;
            var saved = group.Save(session);
            Assert.Equal(2, saved.Generation);
            cy.Guest!.Poll();
            Assert.Equal(2, cy.Guest.CampaignGeneration);

            // Bo misses the acknowledgement. His return must use the existing seat and checkpoint.
            if (!dropDuringWrite) MemoryNetwork.Cut(group.Network.Ends[0]);
            session.Tick(SeatsTests.Idle(2));
            Assert.True(game.Seats[1].Away);
            Assert.Equal(MultiplayerWords.English["mp.campaign.busy"], session.SaveCampaign().Notice);
            using var back = group.Open("Bo", import: false);
            back.Join("Renamed", "secret-room", session.Poll);
            for (var n = 0; n < 6; n++) { session.Poll(); back.Turn(); }
            session.Tick(SeatsTests.Idle(3));
            Settle(back);
            Assert.Equal(1, back.Guest!.Seat);
            Assert.Equal(2, back.Guest.CampaignGeneration);
            Assert.False(game.Seats[1].Away);
            Assert.Equal(71u, game.Seats[1].Town!.Party.Guild.Unique);
            Assert.True(back.Flow.Leave());
            session.Tick(SeatsTests.Idle(4));
            Settle(back);
            Assert.True(back.Flow.InCampaign);
            Assert.Equal(FlowStage.Over, back.Stage);
        }

        using var resumed = group.Host(1);
        using var second = group.Ready(resumed, "Cy", import: false);
        resumed.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Room, resumed.Stage);
        resumed.Turn(typed: [Return]);
        using var first = group.Ready(resumed, "Bo", import: false);
        var restarted = group.Start(resumed, second, first);
        Assert.Equal(1, first.Guest!.Seat);
        Assert.Equal(2, second.Guest!.Seat);
        Assert.Equal(71u, restarted.Game!.Seats[1].Town!.Party.Guild.Unique);
        Assert.Equal(91u, restarted.Game.Seats[2].Town!.Party.Guild.Unique);
        Assert.True(resumed.Flow.Leave());
        Assert.False(first.PlayTurn(33));
        Assert.True(first.Flow.InCampaign);
    }

    [Fact]
    public void CampaignCannotStartIfTheChosenCheckpointDisappearsWhileWaiting()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        CampaignInfo saved;
        using (var host = group.Host())
        using (var guest = group.Ready(host, "Bo"))
        {
            saved = group.Save(group.Start(host, guest));
        }
        using var resumed = group.Host(1);
        using var returning = group.Ready(resumed, "Bo", import: false);
        var path = Path.Combine(group.Folder("host"), saved.Id.ToString("N"), "world.d7w");
        var copy = File.ReadAllBytes(path);
        File.WriteAllBytes(path, copy[..20]);
        resumed.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Room, resumed.Stage);
        Assert.Null(resumed.Host!.Game);
        Assert.NotNull(resumed.Room!.Notice);
        File.WriteAllBytes(path, copy);
        resumed.Turn(typed: [Return]);
        group.Start(resumed, returning);
    }

    [Fact]
    public void CampaignRefusesAJoinPreparedBeforeANewerSave()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        Assert.Equal(1, session.Offer!.Generation);

        // A second client selected #1. Delay its greeting until the seat is free and #2 is current.
        using var waiting = group.Open("Bo", import: false);
        waiting.Join("Bo", "secret-room", session.Poll);
        Assert.Equal(2, group.Save(session).Generation);
        MemoryNetwork.Cut(group.Network.Ends[0]);
        session.Tick(SeatsTests.Idle(2));
        Assert.True(session.Game!.Seats[1].Away);
        waiting.Guest!.Poll();
        session.Poll();
        waiting.Guest.Poll();
        Assert.Equal(Refusal.Campaign, waiting.Guest.Refused?.Why);
        Assert.True(session.Game.Seats[1].Away);
    }

    [Fact]
    public void CampaignRefusesDuplicateAndForeignPlayersAndKeepsTheOriginalConnected()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        var town = session.Game!.Seats[1].Town!;
        town.OpenInn();
        Assert.Contains("Bo", session.SaveCampaign().Notice);
        Assert.Equal(1, Assert.Single(group.Store.List(group.Log.Add)).Generation);
        town.OpenHub(0);
        var first = group.Save(session);

        // The name and password are both correct. Neither an active duplicate nor a new PC gets in.
        Directory.CreateDirectory(group.Folder("Other"));
        File.WriteAllBytes(Path.Combine(group.Folder("Other"), "player.key"), new byte[32]);
        foreach (var pc in new[] { "Bo", "Other" })
        {
            using var refused = group.Open(pc, import: false);
            refused.Join("Bo", "secret-room", session.Poll);
            ExpectCampaignRefusal(session, refused.Guest!);
            Assert.False(session.Game.Seats[1].Away);
            Assert.Equal(2, session.Game.Seats.Count);
        }
        guest.Guest!.Poll();
        Assert.False(guest.Guest.Lost);
        Assert.Equal(first.Generation, guest.Guest.CampaignGeneration);

        using var missing = group.Open("Missing", import: false);
        missing.Join("Bo", "secret-room", session.Poll);
        Assert.Equal(FlowStage.Wizard, missing.Stage);
        Assert.Null(missing.Guest);
        Assert.False(File.Exists(Path.Combine(group.Folder("Missing"), "player.key")));
        session.Kick(1, "bye", ban: false);
        Assert.Equal(MultiplayerWords.English["mp.campaign.busy"], session.SaveCampaign().Notice);
        session.Tick(SeatsTests.Idle(2));
        Assert.True(session.Game.Seats[1].Away);
        Assert.Equal(first.Revision, Assert.Single(group.Store.List(group.Log.Add)).Revision);
    }

    [Fact]
    public void CampaignKeepsThePreviousGenerationAndRejectsStaleWriters()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        CampaignInfo first;
        string folder;
        using (var host = group.Host())
        using (var guest = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, guest);
            first = group.Save(session);
            folder = Path.Combine(group.Folder("host"), first.Id.ToString("N"));
            var primary = Path.Combine(folder, "world.d7w");
            var original = File.ReadAllBytes(primary);
            Assert.False(original.AsSpan().IndexOf("secret-room"u8) >= 0);
            Assert.False(original.AsSpan().IndexOf("ordinary-token"u8) >= 0);
            Assert.Equal(-1, original.AsSpan().IndexOf(File.ReadAllBytes(Path.Combine(group.Folder("Bo"), "player.key"))));
            using (File.Open(Path.Combine(folder, "writer.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                Assert.Equal(MultiplayerWords.English["mp.campaign.failed"], session.SaveCampaign().Notice);
                Assert.Equal(original, File.ReadAllBytes(primary));
            }
            var pending = Path.Combine(folder, "writing.tmp");
            Directory.CreateDirectory(pending);
            Assert.Equal(MultiplayerWords.English["mp.campaign.failed"], session.SaveCampaign().Notice);
            Assert.Equal(original, File.ReadAllBytes(primary));
            Directory.Delete(pending);
            Assert.Equal(3, group.Save(session).Generation);
            Assert.Throws<InvalidDataException>(() => group.Store.Load(first));
            Assert.Equal(original, File.ReadAllBytes(Path.Combine(folder, "previous.d7w")));
            File.WriteAllBytes(Path.Combine(folder, "writing.tmp"), [1, 2]);
            Assert.Equal(3, Assert.Single(group.Store.List(group.Log.Add)).Generation);
            var broken = File.ReadAllBytes(primary);
            var newer = broken.ToArray();
            newer["Deep7-world"u8.Length] = byte.MaxValue;
            File.WriteAllBytes(primary, newer);
            Assert.Empty(group.Store.List(group.Log.Add));
            Assert.Throws<NotSupportedException>(() => group.Store.Load(first));
            broken[^1] ^= 1;
            File.WriteAllBytes(primary, broken);
            Assert.Equal(MultiplayerWords.English["mp.campaign.failed"], session.SaveCampaign().Notice);
            Assert.Equal(original, File.ReadAllBytes(Path.Combine(folder, "previous.d7w")));
        }
        var backup = Assert.Single(group.Store.List(group.Log.Add));
        Assert.True(backup.Recovery);
        Assert.Equal(first.Revision, backup.Revision);
        Assert.Throws<InvalidDataException>(() => group.Store.Load(first));
        using var recover = group.Host(1);
        using var returning = group.Ready(recover, "Bo", import: false);
        var restored = group.Start(recover, returning);
        Assert.True(restored.Offer!.Recovery);
        Assert.False(group.Save(restored).Recovery);
        Assert.False(File.Exists(Path.Combine(folder, "writing.tmp")));
        Assert.Equal(3, Directory.GetFiles(folder, "*.d7w").Length);
    }
}
