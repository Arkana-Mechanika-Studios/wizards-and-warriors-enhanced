using WW.Core.RuleSets;

namespace WW.Core.Characters;

/// <summary>
/// The rounds of guild training a member has (switch 8.10, Fixed): each level gives one. The original keeps one round, the trainings' word (pc +0x27BC, a bit
/// per guild), which every level gained clears; ours also keeps, in the game's own record, a round for each level gained without a guild's training. A guild
/// trains again while any round has its bit free; the word is used first, then the spare rounds in order.
/// </summary>
// new: not in the original; original-register 8.10
// orig: PCLevelUp_ (pccreate.c) clears pc +0x27BC in its loop over the levels; GUILDTrain_ (towntmpl.c) sets the guild's bit
public sealed class TrainingRounds(GameExtras extras)
{
    /// <summary>The guilds' bits of the trainings' word (<see cref="Training.Smith"/> to <see cref="Training.Dojo"/>); the temple's donation mark (0x80) is no training.</summary>
    public const uint GuildBits = (1u << (Training.Dojo + 1)) - 1;

    /// <summary>
    /// A level is gained (before the word clears): the spare rounds a guild used are over, as the word is; a round the member had no training of is kept as a
    /// spare round.
    /// </summary>
    public void LevelGained(PartyMember member)
    {
        if (extras.Rounds(member.RosterSlot) is not { } rounds)
        {
            return;
        }
        rounds.RemoveAll(r => (r & GuildBits) != 0);
        if ((member.TrainingsTaken & GuildBits) == 0 && rounds.Count < GameExtras.MostRounds)
        {
            rounds.Add(0);
        }
    }

    /// <summary>Whether the guild of bit <paramref name="bit"/> has trained the member in every round it has.</summary>
    public bool Trained(PartyMember member, int bit)
    {
        var mark = 1u << bit;
        return (member.TrainingsTaken & mark) != 0 && (extras.Rounds(member.RosterSlot)?.TrueForAll(r => (r & mark) != 0) ?? true);
    }

    /// <summary>The guild of bit <paramref name="bit"/> trains the member: its bit set in the word, or else in the first spare round that has it free.</summary>
    public void Take(PartyMember member, int bit)
    {
        var mark = 1u << bit;
        if ((member.TrainingsTaken & mark) == 0)
        {
            member.TrainingsTaken |= mark;
            return;
        }
        var rounds = extras.Rounds(member.RosterSlot);
        var free = rounds?.FindIndex(r => (r & mark) == 0) ?? -1;
        if (free >= 0)
        {
            rounds![free] |= mark;
        }
    }
}
