using WW.Core.Screens;
using WW.Runner.Menus;
using WW.Runner.Tests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    private static void ExpectCampaignRefusal(NetHost host, NetGuest guest)
    {
        // One poll for the challenge and one for the signed greeting.
        for (var n = 0; n < 2; n++) { host.Poll(); guest.Poll(); }
        Assert.Equal(Refusal.Campaign, guest.Refused?.Why);
    }

    private static string DeviceFile(CampaignGroup group, string pc) => Path.Combine(group.Folder(pc), "player.key");

    private static string Code(CampaignGroup group, string pc, Guid world) =>
        File.ReadAllText(Assert.Single(Directory.GetFiles(group.Folder(pc), $"rescue-{world:N}-*.txt")));

    private static CampaignInfo FirstWorld(CampaignGroup group)
    {
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        session.Game!.Seats[1].Town!.Party.Guild.Unique = 81;
        return group.Save(session);
    }

    private static Driver Claim(CampaignGroup group, Driver host, string pc, string code)
    {
        var guest = group.Open(pc, import: false);
        guest.Join("Bo", "secret-room", () => host.Turn(), code: code);
        Settle(host, guest);
        return guest;
    }

    private static void Decide(Driver host, Driver guest, bool approve)
    {
        Assert.Equal(FlowStage.Connecting, guest.Stage);
        var lines = host.Host!.Approval!;
        Assert.Contains("Bo", lines[0]);
        Assert.Contains(guest.Guest!.Login!.Check, lines[1]);
        Assert.True(SessionNotice.Fits(lines));
        Assert.False(host.Host.CompleteGroup);
        host.Turn(typed: [Return]);
        Assert.NotNull(host.Host.Approval);
        var layout = SessionNotice.Confirmation(lines, MultiplayerWords.English);
        var command = approve ? MenuCommand.ApproveKey : MenuCommand.Back;
        var field = Assert.Single(layout.Fields, item => item.Command == (int)command);
        host.Turn(new ScreenPointer(field.Area.Left + 2, field.Area.Top + 2, ScreenButtons.LeftPressed));
        Settle(host, guest);
        Assert.Null(host.Host.Approval);
    }

    [Fact]
    public void CampaignIdentityGuestMustProveOwnershipAndTheHostMustApprove()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var saved = FirstWorld(group);
        var code = Code(group, "Bo", saved.Id);
        var original = group.Store.Access(saved.Id)!;
        using (var host = group.Host(1))
        {
            using var invalid = Claim(group, host, "New", new string('0', 32));
            Assert.Equal(FlowStage.Wizard, invalid.Stage);
            Assert.Equal(WizardPage.Sessions, invalid.Wizard.Page);
            invalid.Wizard.Do(MenuCommand.Back, 0);
            Assert.Equal(WizardPage.Address, invalid.Wizard.Page);
            Assert.Null(host.Host!.Approval);
            using var hostCode = Claim(group, host, "New", Code(group, "host", saved.Id));
            Assert.Equal(FlowStage.Wizard, hostCode.Stage);
            Assert.Null(host.Host.Approval);
            using var denied = Claim(group, host, "New", code);
            Decide(host, denied, false);
            Assert.Equal(FlowStage.Wizard, denied.Stage);
            Assert.Equal(original.Revision, group.Store.Access(saved.Id)!.Revision);

            using var accepted = Claim(group, host, "New", code);
            Decide(host, accepted, true);
            Assert.Equal(FlowStage.Room, accepted.Stage);
            accepted.Click(MenuCommand.Ready);
            Settle(host, accepted);
            var session = group.Start(host, accepted);
            Assert.Equal(81u, session.Game!.Seats[1].Town!.Party.Guild.Unique);
            Assert.Equal(saved.Generation, session.Offer!.Generation);
            Assert.Equal(original.Seats[0], group.Store.Access(saved.Id)!.Seats[0]);
            Assert.DoesNotContain(group.Log, text => text.Contains(code, StringComparison.OrdinalIgnoreCase));
        }

        // Even the backup from before the replacement must read the latest access file.
        using var rollback = group.Host(2);
        using var replay = Claim(group, rollback, "Imposter", code);
        Assert.Equal(FlowStage.Wizard, replay.Stage);
        using var former = group.Open("Bo", import: false);
        former.Join("Bo", "secret-room", () => rollback.Turn());
        Settle(rollback, former);
        Assert.Equal(FlowStage.Wizard, former.Stage);
        using var back = group.Ready(rollback, "New", import: false);
        var rolled = group.Start(rollback, back);
        Assert.Equal(1, back.Guest!.Seat);
        Assert.Equal(3, group.Save(rolled).Generation);
    }

    [Fact]
    public void CampaignIdentityBusyPortDoesNotSpendTheHostCode()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var saved = FirstWorld(group);
        var before = group.Store.Access(saved.Id)!;
        var code = Code(group, "host", saved.Id);
        File.Delete(DeviceFile(group, "host"));
        group.Network.PortBusy = true;
        using (var blocked = group.Choose(1, code))
        {
            Assert.Equal(FlowStage.Wizard, blocked.Stage);
            Assert.NotNull(blocked.Wizard.Notice);
        }
        Assert.Equal(before.Revision, group.Store.Access(saved.Id)!.Revision);
        Assert.False(File.Exists(DeviceFile(group, "host")));

        group.Network.PortBusy = false;
        using var retry = group.Choose(1, code);
        Assert.Equal(FlowStage.Room, retry.Stage);
        Assert.NotEqual(before.Revision, group.Store.Access(saved.Id)!.Revision);
    }

    [Fact]
    public void CampaignIdentityOnlyTheOriginalHostCodeCanReplaceTheHost()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var saved = FirstWorld(group);
        var code = Code(group, "host", saved.Id);
        var old = File.ReadAllBytes(DeviceFile(group, "host"));
        File.Delete(DeviceFile(group, "host"));
        using (var missing = group.Choose(1)) Assert.Equal(FlowStage.Wizard, missing.Stage);
        using (var other = group.Choose(1, Code(group, "Bo", saved.Id))) Assert.Equal(FlowStage.Wizard, other.Stage);
        using (var host = group.Choose(1, code))
        using (var guest = group.Ready(host, "Bo", import: false))
        {
            var game = group.Start(host, guest).Game!;
            Assert.Equal(81u, game.Seats[1].Town!.Party.Guild.Unique);
        }
        var fresh = File.ReadAllBytes(DeviceFile(group, "host"));
        Assert.NotEqual(old, fresh);
        File.WriteAllBytes(DeviceFile(group, "host"), old);
        using (var former = group.Choose(2)) Assert.Equal(FlowStage.Wizard, former.Stage);
        using (var reuse = group.Choose(1, code)) Assert.Equal(FlowStage.Wizard, reuse.Stage);
        File.WriteAllBytes(DeviceFile(group, "host"), fresh);
        using var current = group.Host(2);
        Assert.True(current.Host!.Offer!.Recovery);
    }

    [Fact]
    public void CampaignIdentityReplacementSurvivesALostReplyAndIssuesANewCode()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var saved = FirstWorld(group);
        var code = Code(group, "Bo", saved.Id);
        using var stale = group.Host(1);
        using var before = group.Ready(stale, "Bo", import: false);
        using (var host = group.Host(1))
        using (var guest = Claim(group, host, "New", code))
        {
            Assert.NotNull(host.Host!.Approval);
            Assert.True(host.Host.AnswerRecovery(true));
            // No guest poll after the host's decision. A restart has to use the staged new key.
        }
        stale.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Room, stale.Stage);
        var next = Code(group, "New", saved.Id);
        Assert.NotEqual(code, next);
        using (var host = group.Host(1))
        using (var back = group.Ready(host, "New", import: false))
        {
            using var occupied = Claim(group, host, "Other", next);
            Assert.Equal(FlowStage.Wizard, occupied.Stage);
            Assert.Null(host.Host!.Approval);
            Assert.Equal(1, group.Start(host, back).Game!.Seats[1].Number);
        }

        using var again = group.Host(1);
        using var retired = Claim(group, again, "Bo", next);
        Assert.Equal(FlowStage.Wizard, retired.Stage);
        using var second = Claim(group, again, "Third", next);
        Decide(again, second, true);
        Assert.Equal(FlowStage.Room, second.Stage);
        using var spent = Claim(group, again, "Fourth", next);
        Assert.Equal(FlowStage.Wizard, spent.Stage);
        Assert.Equal(4, group.Store.Access(saved.Id)!.Retired.Length);
    }

    [Theory]
    [InlineData("timeout")]
    [InlineData("connection")]
    [InlineData("write")]
    [InlineData("corrupt")]
    public void CampaignIdentityFailureLeavesEveryOriginalKeyUsable(string fault)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var saved = FirstWorld(group);
        var original = group.Store.Access(saved.Id)!;
        var code = Code(group, "Bo", saved.Id);
        var fail = false;
        group.OpenTemporary = path => fail ? new FaultyFile(path, corrupt: fault == "corrupt")
            : File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using (var host = group.Host(1))
        using (var guest = Claim(group, host, "New", code))
        {
            Assert.NotNull(host.Host!.Approval);
            if (fault == "timeout") host.Turn(ms: 61000);
            else if (fault == "connection")
            {
                MemoryNetwork.Cut(group.Network.Ends.Last());
                host.Turn();
            }
            else
            {
                fail = true;
                Decide(host, guest, true);
                Assert.Equal(FlowStage.Wizard, guest.Stage);
                fail = false;
            }
            Assert.Null(host.Host.Approval);
            Assert.Equal(original.Revision, group.Store.Access(saved.Id)!.Revision);
            Assert.Equal(saved.Revision, group.Store.Load(saved).Info.Revision);
        }

        using (var host = group.Host(1))
        using (var bo = group.Ready(host, "Bo", import: false))
        {
            Assert.Equal(81u, group.Start(host, bo).Game!.Seats[1].Town!.Party.Guild.Unique);
        }
        using var retry = group.Host(1);
        using var again = Claim(group, retry, "New", code);
        Decide(retry, again, true);
        Assert.Equal(FlowStage.Room, again.Stage);
    }

    [Fact]
    public void CampaignIdentityFirstSaveWaitsForTheAccessMarkerAndCanRetry()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        host.Click(MenuCommand.StartGame);
        Assert.Equal(FlowStage.Hosting, host.Stage);
        var session = host.Host!;
        var id = session.Offer!.Id;
        var marker = Directory.CreateDirectory(Path.Combine(group.Folder("host"), id.ToString("N"), "access.required"));
        session.Tick(SeatsTests.Idle(1));
        Assert.NotNull(session.AutomaticSaveNotice);
        Assert.Empty(group.Store.List(group.Log.Add));

        marker.Delete();
        Assert.Equal(1, group.Save(session).Generation);
        Assert.True(File.Exists(marker.FullName));
        Assert.Null(session.AutomaticSaveNotice);
    }

    [Fact]
    public void CampaignIdentityDoesNotRebuildMissingOrDamagedAccessFromABackup()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var saved = FirstWorld(group);
        var path = Path.Combine(group.Folder("host"), $"{saved.Id:N}.access");
        var bytes = File.ReadAllBytes(path);
        // An interrupted first enrolment can leave a valid list without the marker.
        var marker = Path.Combine(group.Folder("host"), saved.Id.ToString("N"), "access.required");
        File.Delete(marker);
        using (var resumed = group.Host(1)) Assert.True(File.Exists(marker));
        Assert.Equal(bytes, File.ReadAllBytes(path));
        File.Delete(path);
        using (var host = group.Choose(2)) Assert.Equal(FlowStage.Wizard, host.Stage);
        bytes[^1] ^= 1;
        File.WriteAllBytes(path, bytes);
        using var broken = group.Choose(1, Code(group, "host", saved.Id));
        Assert.Equal(FlowStage.Wizard, broken.Stage);
        Assert.NotNull(broken.Wizard.Layout);
        Assert.Equal(bytes, File.ReadAllBytes(path));
    }

    [Fact]
    public void CampaignIdentityTheSameNameAndCodeNeverWorkInADifferentWorld()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var first = FirstWorld(group);
        var code = Code(group, "Bo", first.Id);
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var second = group.Start(host, bo).Offer!.Id;
            Assert.NotEqual(first.Id, second);
            Assert.NotEqual(code, Code(group, "Bo", second));
        }
        using var other = group.Host(1);
        Assert.NotEqual(first.Id, other.Host!.Offer!.Id);
        using var claim = Claim(group, other, "New", code);
        Assert.Equal(FlowStage.Wizard, claim.Stage);
        Assert.Null(other.Host.Approval);
    }

    [Fact]
    public void CampaignIdentitySignedResponseCannotBeReusedOrAlteredAndContainsNoCode()
    {
        var folder = Directory.CreateTempSubdirectory("deep7-proof-");
        try
        {
            var store = new CampaignStore(folder.FullName);
            var offer = new CampaignOffer(Guid.NewGuid(), Guid.NewGuid(), 2, false, false);
            var code = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16));
            using var login = new CampaignLogin(store, offer.Id, false, code);
            var hello = new Hello(Messages.Protocol, new SessionRules("test", "Fixed", []),
                "Bo", login.Play, null, new Dictionary<string, byte[]>()) { Campaign = offer };
            var challenge = CampaignProof.Challenge([]);
            var packet = login.Answer(hello, challenge);
            static CampaignProof? Verify(byte[] challenge, byte[] packet)
            {
                var (_, reader) = Messages.Open(packet);
                using (reader)
                {
                    var greeting = Messages.ReadHello(reader, signed: true);
                    return CampaignProof.Verify(greeting.Token, reader, challenge, packet);
                }
            }

            var proof = Verify(challenge, packet)!;
            Assert.Equal(login.Replacing, proof.Replacing);
            Assert.Empty(proof.Legacy);
            Assert.Equal(-1, packet.AsSpan().IndexOf(File.ReadAllBytes(Path.Combine(folder.FullName, "player.key"))));
            Assert.Equal(-1, packet.AsSpan().IndexOf(System.Text.Encoding.ASCII.GetBytes(code)));
            Assert.Equal(-1, packet.AsSpan().IndexOf(Convert.FromHexString(code)));
            Assert.Equal(-1, packet.AsSpan().IndexOf(File.ReadAllBytes(Assert.Single(Directory.GetFiles(folder.FullName, "rescue-*.txt")))));
            Assert.Null(Verify(CampaignProof.Challenge([]), packet));
            Assert.Null(Verify(challenge, [.. packet, 0]));
            Assert.Null(Verify(challenge, packet[..^1]));
            packet[^1] ^= 1;
            Assert.Null(Verify(challenge, packet));
            packet[^1] ^= 1;
            packet[^65] ^= 1;
            Assert.Null(Verify(challenge, packet));
        }
        finally { folder.Delete(recursive: true); }
    }

    [Fact]
    public void CampaignIdentityOriginalKeysEnrolAnOlderWorldWithoutChangingItsOwners()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var world = Guid.NewGuid();
        Guid[] owners;
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, bo);
            var game = session.Game!;
            Guid Owner(string pc) => CampaignStore.Identity(new CampaignStore(group.Folder(pc)).Credential(world, false));
            owners = [Owner("host"), Owner("Bo")];
            var previous = CampaignInfo.New("Old world") with { Id = world };
            var header = new CampaignInfo(world, Guid.NewGuid(), 1, previous.Name, DateTime.UtcNow, ["Gwen", "Bo"]);
            group.Store.Commit(previous, WW.Runner.Walk.CampaignSave.Capture(header, game, owners, 0));
        }

        Assert.Null(group.Store.Access(world));
        // A damaged marker must not be mistaken for a world without access controls.
        var marker = Directory.CreateDirectory(Path.Combine(group.Folder("host"), world.ToString("N"), "access.required"));
        using (var blocked = group.Choose(1)) Assert.Equal(FlowStage.Wizard, blocked.Stage);
        Assert.False(File.Exists(Path.Combine(group.Folder("host"), $"{world:N}.access")));
        marker.Delete();
        using (var upgraded = group.Host(1))
        {
            Assert.Equal(world, upgraded.Host!.Offer!.Id);
            var enrolled = group.Store.Access(world)!;
            Assert.Equal(owners[0], enrolled.Seats[0].Owner);
            Assert.Empty(enrolled.Seats[1].Play);
            using var unknown = Claim(group, upgraded, "Stranger", new string('A', 32));
            Assert.Equal(FlowStage.Wizard, unknown.Stage);
            using var bo = group.Ready(upgraded, "Bo", import: false);
            var session = group.Start(upgraded, bo);
            Assert.True(session.SaveCampaign().Saved);
            var save = Assert.Single(group.Store.List(group.Log.Add), s => s.Id == world);
            Assert.Equal(owners, group.Store.Load(save).Owners());
        }
        var code = Code(group, "Bo", world);
        using var reopened = group.Host(1);
        using var changed = Claim(group, reopened, "Other", code);
        Decide(reopened, changed, true);
        Assert.Equal(FlowStage.Room, changed.Stage);
        Assert.Equal(owners[1], group.Store.Access(world)!.Seats[1].Owner);
    }

    [Fact]
    public void CampaignIdentityTwoRoomsCannotApproveTheSameCodeEvenAfterRestart()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        var proof = Environment.GetEnvironmentVariable("WW_CAMPAIGN_KEY_PROOF");
        using var group = new CampaignGroup(fixture, proof);
        if (!Directory.Exists(group.Folder("host")))
        {
            var saved = FirstWorld(group);
            var code = Code(group, "Bo", saved.Id);
            // Give each lobby its own in-memory listener over the same host profile.
            using var first = group.Host(1);
            using var accepted = Claim(group, first, "Replacement", code);
            Assert.NotNull(first.Host!.Approval);
            using var stale = group.Host(1);
            using var duplicate = Claim(group, stale, "Duplicate", code);
            Assert.NotNull(stale.Host!.Approval);
            Decide(first, accepted, true);
            Decide(stale, duplicate, true);
            Assert.Equal(FlowStage.Room, accepted.Stage);
            Assert.Equal(FlowStage.Wizard, duplicate.Stage);
            Assert.Equal(saved.Revision, group.Store.Load(saved).Info.Revision);
            if (proof is not null) return;
        }

        using var resumed = group.Host(1);
        using var old = group.Open("Bo", import: false);
        old.Join("Bo", "secret-room", () => resumed.Turn());
        Settle(resumed, old);
        Assert.Equal(FlowStage.Wizard, old.Stage);
        using var other = group.Open("Duplicate", import: false);
        other.Join("Bo", "secret-room", () => resumed.Turn());
        Settle(resumed, other);
        Assert.Equal(FlowStage.Wizard, other.Stage);
        using var back = group.Ready(resumed, "Replacement", import: false);
        var session = group.Start(resumed, back);
        Assert.Equal(81u, session.Game!.Seats[1].Town!.Party.Guild.Unique);
        Assert.Equal(3, group.Save(session).Generation);
    }
}
