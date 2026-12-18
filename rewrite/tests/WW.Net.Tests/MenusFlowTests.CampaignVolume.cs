using WW.Runner.Menus;
using WW.Runner.Tests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    // Run explicitly with TMPDIR set to a small, private Linux tmpfs. Never size a
    // reservation from the free space on a workstation or a shared temp volume.
    private static int CheckFullVolume()
    {
        if (!OperatingSystem.IsLinux()) return 2;
        var path = Path.TrimEndingDirectorySeparator(Path.GetTempPath());
        var volume = DriveInfo.GetDrives().Single(d => d.Name == path);
        Assert.Equal("tmpfs", volume.DriveFormat);
        Assert.InRange(volume.TotalSize, 1, 16 << 20);
        Assert.Empty(Directory.GetFileSystemEntries(path));

        var fixture = Side.Make(new MemorySessionNetwork(), "host")!;
        using var group = new CampaignGroup(fixture);
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, bo);
            group.Save(session);
            var last = group.Save(session);
            var directory = Path.Combine(group.Folder("host"), last.Id.ToString("N"));
            var files = Directory.GetFiles(directory, "*.d7w").ToDictionary(file => file, File.ReadAllBytes);
            var reservation = group.Folder("reservation");
            var free = volume.AvailableFreeSpace;
            Assert.InRange(free, 8192, 16 << 20);
            File.WriteAllBytes(reservation, new byte[free - 4096]);
            Assert.Equal(4096, volume.AvailableFreeSpace);

            var logged = group.Log.Count;
            void CheckFailure()
            {
                bo.Guest!.Poll();
                Assert.Equal(last.Generation, bo.Guest.CampaignGeneration);
                Assert.Equal(last.Generation, session.Offer!.Generation);
                Assert.Equal(last.Revision, group.Store.Load(last).Info.Revision);
                Assert.False(File.Exists(Path.Combine(directory, "writing.tmp")));
                foreach (var (file, bytes) in files) Assert.Equal(bytes, File.ReadAllBytes(file));
                Assert.Equal(4096, volume.AvailableFreeSpace);
                var error = Assert.Single(group.Log.Skip(logged), line => line.Contains("writing.tmp"));
                Console.WriteLine(error);
                logged = group.Log.Count;
            }

            Assert.Equal(MultiplayerWords.English["mp.campaign.failed"], session.SaveCampaign().Notice);
            CheckFailure();
            var frame = EnterCrypt(session, EnterThroughGate(session, 2));
            Assert.Equal(MultiplayerWords.English["mp.campaign.levelFailed"], session.AutomaticSaveNotice);
            CheckFailure();

            // Use the last block and prove a new device can retry after a genuine ENOSPC.
            var finalBlock = group.Folder("last-block");
            File.WriteAllBytes(finalBlock, new byte[4096]);
            Assert.Equal(0, volume.AvailableFreeSpace);
            var device = new CampaignStore(group.Folder("new-device"));
            var failure = Assert.Throws<IOException>(() => device.DeviceKey(create: true));
            Assert.Equal(28, failure.HResult); // Linux ENOSPC
            Assert.Empty(Directory.GetFiles(group.Folder("new-device")));
            Console.WriteLine(failure.Message);

            File.Delete(finalBlock);
            File.Delete(reservation);
            Assert.Equal(device.DeviceKey(create: true), device.DeviceKey(create: false));
            session.Game!.World.Events!.DeedState.Segment = TownSeatTests.CryptExit;
            session.Tick(SeatsTests.Idle(frame++));
            session.Tick(SeatsTests.Idle(frame));
            Assert.Equal(4, LevelCheckpoint(group, session, 0).Generation);
            bo.Guest!.Poll();
            Assert.Equal(4, bo.Guest.CampaignGeneration);
        }

        using var resumed = group.Host(1);
        using var back = group.Ready(resumed, "Bo", import: false);
        Assert.Equal(4, group.Start(resumed, back).Offer!.Generation);
        Console.WriteLine($"Passed on {volume.TotalSize} bytes with 4096 bytes free. Reopened checkpoint 4.");
        return 0;
    }
}
