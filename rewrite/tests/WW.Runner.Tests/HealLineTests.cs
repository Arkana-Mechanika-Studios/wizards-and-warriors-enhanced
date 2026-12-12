using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Text;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// A heal's line reaches the dialog window when the spell lands, as the original's SpellCollide_ and RadialParty_ send it (NetMsg_COMBMSG_ at once): Heal on the
/// wounded leader, then Healing Realm, each followed by the game's "is healed" line (combatstr[4]) with the leader's name and the hit points healed, before any
/// other spell's lines. On the fixture save100-game00; without the game folder or the fixture the test reports NOT RUN.
/// </summary>
// new: tests WalkMessages.Report(SpellReport) (the spells' lines sent as they are written)
public sealed class HealLineTests
{
    private const uint FrameMs = 45;
    private const int HealedLine = 4; // combatstr[4]: "%s is healed of %d" (HealMonster_)
    private const string OnLevel0 = "save100-game00.sav";

    [Theory]
    [InlineData((int)SpellEffect.Heal)]
    [InlineData((int)SpellEffect.HealingRealm)]
    public void AHealsLineIsSentWhenTheSpellLands(int effect)
    {
        if (Loaded() is not { } walk)
        {
            return;
        }
        walk.Frame(new FrameInput { FrameNumber = 1, ElapsedMilliseconds = FrameMs });
        var leader = walk.World.World.Party[0];
        var row = walk.Start.Spells.ToList().FindIndex(s => s.Id == effect);
        Assert.True(row >= 0, $"no spell {effect} in the spell table");
        var body = walk.World.Creatures[leader];
        body.HitPoints = 1;
        var messages = walk.World.Messages!;
        var before = messages.Sent.Count;
        walk.World.Deeds.Collide.Hit(row, leader, leader, leader);
        var healed = body.HitPoints - 1;
        Assert.True(healed > 0, "the leader was not healed");
        var texts = walk.Start.Texts!;
        var line = CFormat.Sprintf(texts.Strings.Combat(HealedLine), texts.MemberNames[leader], healed);
        Assert.Contains(line, messages.Sent.Skip(before));
    }

    private static WalkGame? Loaded()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", OnLevel0));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: HealLineTests needs the game folder and fixtures/{OnLevel0}");
            return null;
        }
        return new WalkGame(LevelLoader.Load(SaveGameReader.Parse(File.ReadAllBytes(path)), new FolderGameFiles(folder)));
    }
}
