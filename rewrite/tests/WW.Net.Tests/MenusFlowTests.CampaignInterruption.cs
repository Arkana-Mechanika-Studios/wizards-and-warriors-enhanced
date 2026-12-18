using System.Diagnostics;
using WW.Runner.Menus;
using WW.Runner.Tests;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    // Only the disposable writer runs this entry point. VSTest loads the tests as a library.
    internal static int Main(string[] args)
    {
        if (args is ["--full-volume"]) return CheckFullVolume();
        if (args is not ["--interrupt", "partial" or "flushed" or "published"]) return 2;
        var folder = new DirectoryInfo(Environment.CurrentDirectory);
        if (!Console.IsInputRedirected || !folder.Name.StartsWith("deep7-tests-", StringComparison.Ordinal)) return 2;
        var fixture = Side.Make(new MemorySessionNetwork(), "host")!;
        using var group = new CampaignGroup(fixture, folder.FullName);
        group.OpenTemporary = path => Path.GetFileName(path) == "writing.tmp"
            ? new PausingFile(path, args[1]) : File.Open(path, FileMode.CreateNew);
        using var host = group.Host(1);
        using var bo = group.Ready(host, "Bo", import: false);
        var session = group.Start(host, bo);
        EnterCrypt(session, EnterThroughGate(session, 2));
        Assert.Equal(4, session.Offer!.Generation);
        Pause("published");
        return 1;
    }

    private static void Pause(string stage)
    {
        Console.WriteLine(stage);
        Console.ReadLine(); // The parent holds the pipe open until it terminates this process.
        throw new IOException("The test parent closed its pipe.");
    }

    private sealed class PausingFile(string path, string stage)
        : FileStream(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None)
    {
        public override void Write(byte[] buffer, int offset, int count)
        {
            if (stage == "partial" && count > 4096)
            {
                base.Write(buffer, offset, count / 2);
                base.Flush(true);
                Pause("partial");
            }
            base.Write(buffer, offset, count);
        }

        public override void Flush(bool flushToDisk)
        {
            base.Flush(flushToDisk);
            if (stage == "flushed" && flushToDisk) Pause("flushed");
        }
    }

    [Theory]
    [InlineData("partial")]
    [InlineData("flushed")]
    [InlineData("published")]
    public async Task CampaignInterruptedWriterKeepsOnlyCommittedProgress(string stage)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        using var group = new CampaignGroup(fixture);
        CampaignInfo latest;
        using (var host = group.Host())
        using (var bo = group.Ready(host, "Bo"))
        {
            var session = group.Start(host, bo);
            group.Save(session);
            session.Game!.Seats[1].Town!.Party.Guild.Unique = 71;
            latest = group.Save(session);
        }

        var directory = Path.Combine(group.Folder("host"), latest.Id.ToString("N"));
        var current = Path.Combine(directory, "world.d7w");
        var backup = Path.Combine(directory, "previous.d7w");
        var pending = Path.Combine(directory, "writing.tmp");
        var before = File.ReadAllBytes(current);
        var previous = File.ReadAllBytes(backup);
        await InterruptWriter(group.Root, stage);

        var published = stage == "published";
        Assert.Equal(!published, File.Exists(pending));
        Assert.Equal(published ? before : previous, File.ReadAllBytes(backup));
        if (!published)
        {
            Assert.Equal(before, File.ReadAllBytes(current));
            Assert.True(new FileInfo(pending).Length > 0);
        }
        var saved = Assert.Single(group.Store.List(group.Log.Add));
        Assert.Equal(published ? 4 : 3, saved.Generation);
        Assert.Equal(published ? 1 : (int?)null, saved.Level);
        using var resumed = group.Host(1);
        using var back = group.Ready(resumed, "Bo", import: false);
        var running = group.Start(resumed, back);
        Assert.Equal(71u, running.Game!.Seats[1].Town!.Party.Guild.Unique);
        if (published)
        {
            running.Game.World.Events!.DeedState.Segment = TownSeatTests.CryptExit;
            running.Tick(SeatsTests.Idle(2));
            running.Tick(SeatsTests.Idle(3));
        }
        else
        {
            // Inspect a copy in isolation. Even a complete, readable temporary file
            // must never appear in the real campaign list before replacement.
            var inspect = group.Folder("inspect");
            var copy = Directory.CreateDirectory(Path.Combine(inspect, latest.Id.ToString("N")));
            File.Copy(pending, Path.Combine(copy.FullName, "world.d7w"));
            var choices = new CampaignStore(inspect).List(_ => { });
            if (stage == "flushed") Assert.Equal(4, Assert.Single(choices).Generation);
            else Assert.Empty(choices);
            EnterCrypt(running, EnterThroughGate(running, 2));
        }
        Assert.Equal(saved.Generation + 1, LevelCheckpoint(group, running, published ? 0 : 1).Generation);
        Assert.False(File.Exists(pending));
    }

    private static async Task InterruptWriter(string folder, string stage)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            ArgumentList = { typeof(MenusFlowTests).Assembly.Location, "--interrupt", stage },
            WorkingDirectory = folder,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            CreateNoWindow = true,
        };
        using (var child = Process.Start(start)!)
        {
            try
            {
                Assert.Equal(stage, await child.StandardOutput.ReadLineAsync().WaitAsync(TimeSpan.FromMinutes(1)));
                Assert.False(child.HasExited);
            }
            finally
            {
                if (!child.HasExited) child.Kill();
                await child.WaitForExitAsync();
            }
        }
    }
}
