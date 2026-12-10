using WW.Core.Characters;
using WW.Core.Events;
using WW.Core.RuleSets;
using WW.Core.Scripts;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// Switch 8.5 on the five kill quests whose guild reads the level's own mark of the creature's death (a special of the level) instead of the kill's state:
/// in Fixed the quest is still offered when the creature is dead, and a holder away at the kill is paid. Classic keeps the original's refusal.
/// </summary>
// new: tests KillQuests (DeathMarks)
public sealed class KillQuestDeathMarkTests
{
    // the Werewolf's quest (GM 8): flag 35; level 3's special S4 marks his death in state 3,42; his kill's own state is 3,200
    private const int WerewolfFlag = 35, WerewolfMark = 3 * 256 + 42, WerewolfKill = 3 * 256 + 200;

    [Theory]
    [InlineData(RulePreset.Classic, 35, 3 * 256 + 42, 1)]
    [InlineData(RulePreset.Fixed, 35, 3 * 256 + 42, 0)]         // q35 the Werewolf
    [InlineData(RulePreset.Fixed, 40, 3 * 256 + 41, 0)]         // q40 Doshi-Gin
    [InlineData(RulePreset.Fixed, 43, 11 * 256 + 35, 0)]        // q43 Bloodbeard
    [InlineData(RulePreset.Fixed, 65, 2 * 256 + 165, 0)]        // q65 Xydusa
    [InlineData(RulePreset.Fixed, 69, 11 * 256 + 53, 0)]        // q69 the Hydra
    public void TheDeathMarkReadsAsAliveUntilTheQuestIsTaken(RulePreset preset, int flag, int mark, int read)
    {
        var member = new PartyMember();
        Assert.Equal(read, KillQuests.StateRead(mark, 1, member.QuestFlags, GameRules.Of(preset)));
        member.QuestFlags[flag] = 1;                                // taken: the mark reads as it is
        Assert.Equal(1, KillQuests.StateRead(mark, 1, member.QuestFlags, GameRules.Of(preset)));
    }

    [Theory]
    [InlineData(RulePreset.Classic, 1)]
    [InlineData(RulePreset.Fixed, 2)]
    public void AHolderAwayIsCaughtUpByTheMark(RulePreset preset, int flag)
    {
        var states = new WorldStates(new byte[4096], 0);
        states.All[WerewolfMark] = 1;                               // only the level's mark is set
        var member = new PartyMember();
        member.QuestFlags[WerewolfFlag] = 1;
        KillQuests.CatchUp(member, states, GameRules.Of(preset));
        Assert.Equal(flag, member.QuestFlags[WerewolfFlag]);
        Assert.Equal(0, states.All[WerewolfKill]);
    }
}
