using WW.Content.Saves;
using WW.Core.RuleSets;
using WW.Core.Text;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// A kill's experience award is told in single play, as the original's (InitPlayers_ sets gLocalPlayer 1, so NetMsg_AWARDEXP_ processes every member's award
/// on this machine: ProcMsgAWARDEXP_ writes combatstr[113], "%s Earns %d Exp", with the member's name and the amount, to the dialog window). A creature
/// killed by the leader: each living member's award line is sent and shown in the window, in Classic and in Fixed (no switch: the original's behaviour).
/// On the fixture save100-game00; without the game folder or the fixture the test reports NOT RUN.
/// </summary>
// new: tests WalkWorld's kill book player (WireLateSeams) and Experience.Tell through WalkItemsInWorld.AwardLine
public sealed class AwardLineTests
{
    private const uint FrameMs = 45;
    private const int AwardLine = 113; // combatstr[113]: the award line (ProcMsgAWARDEXP_)
    private const string OnLevel0 = "save100-game00.sav";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AKillInSinglePlayShowsTheAwardLine(bool fixedRules)
    {
        if (Loaded(fixedRules ? GameRules.Fixed : GameRules.Classic) is not { } walk)
        {
            return;
        }
        uint frame = 1;
        walk.Frame(new FrameInput { FrameNumber = frame++, ElapsedMilliseconds = FrameMs });
        var world = walk.World;
        var leader = world.World.Party[0];
        foreach (var m in world.World.Party)
        {
            Array.Clear(world.Inventory.Members[m]!.TraitWords);    // no learner's tenth: an even share
        }
        var victim = Enumerable.Range(Core.Creatures.CreatureTable.PartySlots, world.Creatures.Count - Core.Creatures.CreatureTable.PartySlots)
            .First(s => world.Creatures[s] is { InUse: not 0, DeathState: 0, Mind: null, Species: 0 } c && c.Type is not null && c.HitPoints > 1);
        const int Value = 1200;
        world.Creatures[victim].ExperienceValue = Value;
        var living = world.World.Party.Where(m => world.Creatures[m].DeathState == 0).ToArray();
        var experience = living.ToDictionary(m => m, m => world.Inventory.Members[m]!.Experience);
        var messages = world.Messages!;
        var before = messages.Sent.Count;
        world.Fight.Damage.Hurt(victim, 30000, leader, -1, -1);
        Assert.NotEqual(0, world.Creatures[victim].DeathState);
        var shown = new List<string>();
        for (var i = 0; i < 120; i++)
        {
            walk.Frame(new FrameInput { FrameNumber = frame++, ElapsedMilliseconds = FrameMs });
            shown.AddRange(messages.Shown);
        }
        var texts = walk.Start.Texts!;
        foreach (var m in living)
        {
            var amount = world.Inventory.Members[m]!.Experience - experience[m];
            Assert.Equal(Value / living.Length, amount);
            var line = CFormat.Sprintf(texts.Strings.Combat(AwardLine), texts.MemberNames[m], amount);
            Assert.Contains(line, messages.Sent.Skip(before));
            Assert.Contains(Plain([line]), Plain(shown));
        }
    }

    private static string Plain(IEnumerable<string> lines) => new([.. string.Concat(lines).Where(ch => ch > ' ')]);

    private static WalkGame? Loaded(GameRules rules)
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", OnLevel0));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: AwardLineTests needs the game folder and fixtures/{OnLevel0}");
            return null;
        }
        var bytes = File.ReadAllBytes(path);
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(bytes) with { GameRules = rules }, new FolderGameFiles(folder)) with { SaveBytes = bytes });
    }
}
