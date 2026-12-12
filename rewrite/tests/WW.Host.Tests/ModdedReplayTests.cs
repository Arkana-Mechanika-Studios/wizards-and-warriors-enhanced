using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Recording;
using WW.Recording.Marks;
using WW.TestSupport;

namespace WW.Host.Tests;

/// <summary>
/// A replay of a modded session: the program, scripted, plays a save that names a mod installed in its
/// packs folder (<c>--packs</c>) and packs a report; the recording names the mod (id, version, content hash, rules) and no pack file goes into the zip; the
/// headless replay given the packs folder plays it the same; without it the replay is refused plainly, and with <c>--any-packs</c> it plays without the mod
/// and differs.
/// </summary>
// new: tests SessionRecorder.PackPlayed through MenuHost, PackRecords.ForReplay through ReportReplayHost
public sealed class ModdedReplayTests
{
    // the mod: random encounters rolled as often as the program allows in every setting, and an item renamed
    private const string Manifest = """{ "format": 1, "id": "busy", "name": "Busy roads", "author": "Tester", "version": "1.0", "game": "1.1", "capabilities": ["data", "rules"] }""";
    private const string Rules = """
        { "encounters": { "few": { "walk": 1, "calmMs": 1, "rollMs": 1 }, "normal": { "walk": 1, "calmMs": 1, "rollMs": 1 }, "many": { "walk": 1, "calmMs": 1, "rollMs": 1 } } }
        """;

    [Trait("Speed", "Slow")]
    [Fact]
    public void AModdedSessionReplaysTheSameWithItsPackAndIsRefusedWithout()
    {
        var game = TestSettings.Setting("WW_GAME_DIR", "rewrite-game-dir.txt");
        var fixture = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "fixtures", "save100-game00.sav"));
        if (string.IsNullOrEmpty(game) || !Directory.Exists(game) || fixture is null || !File.Exists(fixture))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the modded replay test needs WW_GAME_DIR and the fixture save");
            return;
        }
        var folder = Directory.CreateTempSubdirectory("ww-moddedreplay-").FullName;
        try
        {
            var packs = Path.Combine(folder, "packs");
            var mod = Path.Combine(packs, "mods", "busy");
            Directory.CreateDirectory(Path.Combine(mod, "data"));
            File.WriteAllText(Path.Combine(mod, "mod.json"), Manifest);
            File.WriteAllText(Path.Combine(mod, "rules.json"), Rules);
            File.WriteAllText(Path.Combine(mod, "data", "items.json"), """{ "items": { "164": { "name": "Busy Gem" } } }""");
            // the fixture saved by a game that plays the mod: its rules record and an extras record naming it (as 1.1 writes them)
            var file = SaveFile.Parse(File.ReadAllBytes(fixture));
            file.Gap = SaveGap.Join(RulesRecord.Write(RulePreset.Fixed), ExtrasRecord.Write(null, [new ModMark("busy", "1.0")]));
            var save = Path.Combine(folder, "busy.sav");
            File.WriteAllBytes(save, file.Bytes());

            var run = HostProcess.Output("WW.Host.Sdl.dll", true, "--settings", Path.Combine(folder, "none.json"), "--game", game, "--saves", Path.Combine(folder, "saves"),
                "--new-game", save, "--renderer", "cpu", "--size", "640x480", "--plain-menus", "--no-sound", "--menu-keys", "start:enter;1300:up,enter,up,enter",
                "--report-at", "1200", "--packs", packs);
            var zip = Assert.Single(Directory.GetFiles(Path.Combine(folder, "reports"), "ww-report-*.zip"));
            var recorded = Assert.Single(ReportFile.Read(zip).Recording.Header.Packs);
            Assert.Equal((RecordedPack.ModKind, "busy", "1.0"), (recorded.Kind, recorded.Id, recorded.Version));
            Assert.Equal(Common.Packs.PackFiles.Open(mod, out _)!.Sha256(), recorded.Sha256);
            Assert.Contains("encounters/normal=", string.Join(";", recorded.Rules));
            using (var opened = System.IO.Compression.ZipFile.OpenRead(zip))
            {
                Assert.DoesNotContain(opened.Entries, e => e.FullName.Contains("busy", StringComparison.OrdinalIgnoreCase) && !e.FullName.EndsWith(".sav", StringComparison.Ordinal));
            }

            var same = HostProcess.Exited("WW.Host.Headless.dll", false, "--replay-report", zip, "--game", game, "--any-build", "--packs", packs);
            Assert.True(same.Code == 0 && same.Output.Contains("replay: same"), run + "\n" + same.Output);
            Assert.Contains("packs: the mod busy 1.0", same.Output);
            var refused = HostProcess.Exited("WW.Host.Headless.dll", false, "--replay-report", zip, "--game", game, "--any-build");
            Assert.Equal(3, refused.Code);
            Assert.Contains("replay refused: the recording played the mod busy 1.0", refused.Output);
            var without = HostProcess.Exited("WW.Host.Headless.dll", false, "--replay-report", zip, "--game", game, "--any-build", "--any-packs");
            Assert.True(without.Code == 3 && without.Output.Contains("replay: different"), without.Output);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
