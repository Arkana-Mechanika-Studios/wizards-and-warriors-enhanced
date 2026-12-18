using WW.Runner.Menus;
using WW.Runner.Tests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    // Fail at the last disk flush or damage the flushed payload before readback.
    // The full disk case is simulated. Never consume free space on the test machine.
    private sealed class FaultyFile(string path, bool corrupt = false)
        : FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)
    {
        public override void Flush(bool flushToDisk)
        {
            if (flushToDisk)
            {
                if (!corrupt)
                {
                    SetLength(17);
                    throw new IOException("Simulated full disk", unchecked((int)0x80070070));
                }
                Position = Length - 1;
                var last = ReadByte();
                Position--;
                WriteByte((byte)(last ^ 1));
            }
            base.Flush(flushToDisk);
        }
    }

    [Fact]
    public void CampaignKeyCreationCanRetryWithoutReplacingAnExistingIdentity()
    {
        var folder = Directory.CreateTempSubdirectory("deep7-key-");
        try
        {
            var id = Guid.NewGuid();
            var broken = new CampaignStore(folder.FullName) { OpenTemporary = path => new FaultyFile(path) };
            Assert.Throws<IOException>(() => broken.Credential(id, create: true));
            Assert.Empty(folder.GetFiles());
            var store = new CampaignStore(folder.FullName);
            var first = store.Credential(id, create: true);
            Assert.Equal(first, broken.Credential(id, create: true));
            Assert.NotEqual(first, store.Credential(Guid.NewGuid(), create: false));
            var key = Path.Combine(folder.FullName, "player.key");
            byte[] damaged = [1, 2, 3];
            File.WriteAllBytes(key, damaged);
            Assert.Throws<InvalidDataException>(() => store.Credential(id, create: true));
            Assert.Equal(damaged, File.ReadAllBytes(key));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public void CampaignReportsWriteErrorsAndOnlyAnnouncesVerifiedSaves()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        var fault = "";
        group.OpenTemporary = path => fault switch
        {
            "space" => new FaultyFile(path),
            "checksum" => new FaultyFile(path, corrupt: true),
            _ => File.Open(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None),
        };
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        var first = group.Save(session);
        var second = group.Save(session);
        guest.Guest!.Poll();
        var directory = Path.Combine(group.Folder("host"), first.Id.ToString("N"));
        var current = Path.Combine(directory, "world.d7w");
        var backup = Path.Combine(directory, "previous.d7w");
        var before = File.ReadAllBytes(current);
        var previous = File.ReadAllBytes(backup);

        void TryAndFail()
        {
            Assert.Equal(MultiplayerWords.English["mp.campaign.failed"], session.SaveCampaign().Notice);
            guest.Guest.Poll();
            Assert.Equal(second.Generation, session.Offer!.Generation);
            Assert.Equal(second.Generation, guest.Guest.CampaignGeneration);
            Assert.False(File.Exists(Path.Combine(directory, "writing.tmp")));
        }
        foreach (var problem in new[] { "space", "checksum", "locked", "backup" })
        {
            fault = problem;
            if (problem == "backup")
            {
                using var held = File.Open(backup, FileMode.Open, FileAccess.Read, FileShare.None);
                Assert.Equal(second.Revision, group.Store.Load(second).Info.Revision);
                Assert.Equal(second.Revision, group.Store.List(group.Log.Add, includeBackups: true).First().Revision);
                TryAndFail();
            }
            else if (problem == "locked")
            {
                // Windows permits a reader here but refuses to replace the open destination.
                var share = OperatingSystem.IsWindows() ? FileShare.Read : FileShare.None;
                using var held = File.Open(current, FileMode.Open, FileAccess.Read, share);
                TryAndFail();
            }
            else TryAndFail();
            Assert.Equal(before, File.ReadAllBytes(current));
            Assert.Equal(previous, File.ReadAllBytes(backup));
            Assert.Equal(second.Revision, group.Store.Load(second).Info.Revision);
        }
        fault = "";
        Assert.Equal(4, group.Save(session).Generation);
        guest.Guest.Poll();
        Assert.Equal(4, guest.Guest.CampaignGeneration);
    }

    [Fact]
    public void CampaignRecoveryIgnoresUncommittedFilesEvenWhenThePrimaryIsMissing()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        using var host = group.Host();
        using var guest = group.Ready(host, "Bo");
        var session = group.Start(host, guest);
        var first = group.Save(session);
        var latest = group.Save(session);
        var directory = Path.Combine(group.Folder("host"), first.Id.ToString("N"));
        var current = Path.Combine(directory, "world.d7w");
        var pending = Path.Combine(directory, "writing.tmp");
        var backup = Path.Combine(directory, "previous.d7w");

        // Model the files left by an interruption on either side of the final rename.
        File.Move(current, pending);
        var recovery = Assert.Single(group.Store.List(group.Log.Add));
        Assert.True(recovery.Recovery);
        Assert.Equal(first.Revision, recovery.Revision);
        Assert.Throws<InvalidDataException>(() => group.Store.Load(latest));
        File.Move(pending, current);
        Assert.Throws<InvalidDataException>(() => group.Store.Load(recovery));
        Assert.Equal(latest.Revision, group.Store.Load(latest).Info.Revision);

        File.WriteAllBytes(current, [1]);
        File.WriteAllBytes(backup, [2]);
        var automatic = Assert.Single(group.Store.List(group.Log.Add));
        Assert.True(automatic.Recovery && automatic.Automatic);
        Assert.Equal(1, automatic.Generation);
        File.WriteAllBytes(Assert.Single(Directory.GetFiles(directory, "auto-*.d7w")), [3]);
        Assert.Empty(group.Store.List(group.Log.Add));
        Assert.Equal(MultiplayerWords.English["mp.campaign.failed"], session.SaveCampaign().Notice);
        Assert.Equal(new byte[] { 1 }, File.ReadAllBytes(current));
        Assert.Equal(new byte[] { 2 }, File.ReadAllBytes(backup));
    }

    [Fact]
    public void CampaignWithAnActiveRuleModCannotOpenANewRoom()
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture) { RuleMods = ["test-rules"] };
        using var host = group.Choose(0);
        Assert.Equal(FlowStage.Wizard, host.Stage);
        Assert.Null(host.Host);
        Assert.Contains(MultiplayerWords.English["mp.campaign.mods"], host.Wizard.Notice!);
        Assert.Empty(group.Store.List(group.Log.Add));
    }
}
