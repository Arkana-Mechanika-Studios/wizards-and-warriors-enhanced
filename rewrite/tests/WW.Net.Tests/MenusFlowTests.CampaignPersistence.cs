using WW.Core.RuleSets;

namespace WW.Net.Tests;

public sealed partial class MenusFlowTests
{
    // By default run all three sessions in one test. For a cold restart proof, give
    // three successive test processes the same empty root and passes 0, 1 and 2.
    private static void AcrossRestarts(string name, RulePreset preset,
        Action<CampaignGroup, Rig, NetGuest, int> play)
    {
        if (Side.Make(new MemorySessionNetwork(), "host") is not { } fixture) return;
        var root = Environment.GetEnvironmentVariable("WW_CAMPAIGN_RESTART_PROOF");
        var folder = root is null ? null : Path.Combine(root, name, RulePresets.Name(preset));
        using var group = new CampaignGroup(fixture, folder) { Preset = preset };
        if (folder is null)
        {
            for (var pass = 0; pass <= 2; pass++) Run(pass);
            return;
        }
        var selected = Environment.GetEnvironmentVariable("WW_CAMPAIGN_RESTART_PASS");
        Assert.True(int.TryParse(selected, out var step) && step is >= 0 and <= 2);
        Run(step);

        void Run(int pass)
        {
            if (pass == 0) Assert.False(Directory.Exists(group.Folder("host")));
            using var host = group.Host(pass == 0 ? 0 : 1);
            using var bo = group.Ready(host, "Bo", import: pass == 0);
            var session = group.Start(host, bo);
            Assert.Equal(pass + 1, session.Offer!.Generation);
            Assert.Equal(preset, session.Game!.World.GameRules.Preset);
            var frame = 2u;
            if (pass == 0)
            {
                CheckPouches(session.Game);
                frame = EnterThroughGate(session, frame, bo);
                frame = EnterThroughGate(session, frame);
            }
            using var rig = new Rig(session, fixture.Files, frame);
            play(group, rig, bo.Guest!, pass);
            Assert.Equal(Math.Min(pass + 2, 3), session.Offer.Generation);
            Assert.True(host.Flow.Leave());
        }
    }
}
