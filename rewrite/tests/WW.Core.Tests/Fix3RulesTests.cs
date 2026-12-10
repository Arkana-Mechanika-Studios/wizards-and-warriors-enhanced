using WW.Core.Characters;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// The rounds of guild training (switch 8.10) on hand-made members: a level gained without a guild's training keeps its round, a guild trains once per round,
/// the rounds a guild used end with the next level as the original's word does; Classic (no rounds) keeps the original's one round a level.
/// </summary>
// new: tests TrainingRounds and Training.AlreadyTrained
public sealed class Fix3RulesTests
{
    private const int Slot = 3;

    private static PartyMember Member() => new() { RosterSlot = Slot };

    [Fact]
    public void ALevelGainedUntrainedKeepsItsRound()
    {
        var extras = new GameExtras();
        var rounds = new TrainingRounds(extras);
        var member = Member();
        rounds.LevelGained(member);                         // level 1's round, never used: kept
        member.TrainingsTaken = 0;
        rounds.LevelGained(member);                         // level 2's, too
        member.TrainingsTaken = 0;
        Assert.Equal([0u, 0u], extras.TrainingRounds[Slot]);
        // the smiths train three times (level 3's word, then the two kept rounds), then refuse; the mages still have three
        for (var round = 0; round < 3; round++)
        {
            Assert.False(rounds.Trained(member, Training.Smith));
            rounds.Take(member, Training.Smith);
        }
        Assert.True(rounds.Trained(member, Training.Smith));
        Assert.False(rounds.Trained(member, Training.Mage));
        Assert.Equal([1u, 1u], extras.TrainingRounds[Slot]);
    }

    [Fact]
    public void RoundsAGuildUsedEndWithTheNextLevel()
    {
        var extras = new GameExtras();
        var rounds = new TrainingRounds(extras);
        var member = Member();
        extras.TrainingRounds[Slot].AddRange([1u, 0u]);     // one kept round used by the smiths, one untouched
        member.TrainingsTaken = 1u << Training.Mage;
        rounds.LevelGained(member);                         // the word was used: no round kept; the used round ends
        Assert.Equal([0u], extras.TrainingRounds[Slot]);
        // the temple's donation mark is no training: a level with only a donation counts as untrained
        member.TrainingsTaken = 0x80;
        rounds.LevelGained(member);
        Assert.Equal([0u, 0u], extras.TrainingRounds[Slot]);
    }

    [Fact]
    public void ClassicTrainsOncePerLevel()
    {
        var member = Member();
        member.TrainingsTaken = 1u << Training.Smith;
        var extras = new GameExtras();
        extras.TrainingRounds[Slot].Add(0);
        var classic = new Training([member], null!, null!, null!, null!);
        var fixedRules = new Training([member], null!, null!, null!, null!) { Rounds = new TrainingRounds(extras) };
        Assert.True(classic.AlreadyTrained(0, Training.Smith));
        Assert.False(fixedRules.AlreadyTrained(0, Training.Smith));
        Assert.False(classic.AlreadyTrained(0, Training.Mage));
    }

    [Fact]
    public void ANewMemberOfASlotHasNoRounds()
    {
        var extras = new GameExtras();
        extras.TrainingRounds[Slot].Add(0);
        extras.KeepPicks(Slot, 2);
        extras.NewMember(Slot);
        Assert.Empty(extras.TrainingRounds[Slot]);
        Assert.Equal(0, extras.WaitingPicks[Slot]);
        Assert.True(extras.IsEmpty);
    }
}
