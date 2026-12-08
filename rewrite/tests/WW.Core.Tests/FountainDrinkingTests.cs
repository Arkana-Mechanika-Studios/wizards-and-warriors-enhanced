using WW.Core;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.PartyMovement;

namespace WW.Core.Tests;

/// <summary>
/// A drink at a fountain (FountainDrink_): found by its object's tag, only a fountain prop works and only from standing or walking; the fountains' minute
/// (FountainUpdate_) runs every timer down to 0. The deeds a click asks (the single-play NetMsg_ and ProcMsg pairs) go in the member's action queue.
/// </summary>
public sealed class FountainDrinkingTests
{
    private const uint FountainTag = 0x08000005, OtherTag = 0x08000006;

    private sealed class Lines : IFountainSeams
    {
        public List<(int Member, int Line)> Said { get; } = [];
        public int Dice(int count, int sides, int bonus) => bonus;
        public ITraitQueries Traits { get; } = new TraitAnswers((_, _) => false, (_, _) => false);
        public void SetAffliction(int mon, int kind, int value) { }
        public bool Poison(int mon, int by, int power, int time) => false;
        public void AddAffliction(int mon, int kind, int amount) { }
        public void Disable(int mon, int milliseconds) { }
        public void TellMember(int member) { }
        public void DropArrows(int mon) { }
        public void Message(int member, int line) => Said.Add((member, line));
    }

    private static (FountainDrinking Drinking, Lines Lines, CreatureTable Table, Fountain Fountain) Make(bool isFountain)
    {
        var table = new CreatureTable();
        table[0].InUse = 1;
        var fountain = new Fountain { Object = 100510 };
        var lines = new Lines();
        var rules = new FountainRules(table, new PartyMember?[Party.Size], [fountain], new bool[Party.Size], new GameRandom(1), lines);
        return (new FountainDrinking(table, [fountain], rules, id => id == 100510 ? FountainTag : 0, _ => isFountain), lines, table, fountain);
    }

    [Fact]
    public void ADrinkFindsTheFountainByItsObjectsTag()
    {
        var (drinking, lines, table, _) = Make(isFountain: true);
        Assert.Equal(-1, drinking.Drink(0, OtherTag));
        Assert.Empty(lines.Said);
        // a fountain with no effect: the "nothing happens" line
        Assert.Equal(0, drinking.Drink(0, FountainTag));
        Assert.Equal([(0, 129)], lines.Said);
        // a member busy with another action does not drink
        table[0].Action = 2;
        Assert.Equal(-1, drinking.Drink(0, FountainTag));
        Assert.Single(lines.Said);
    }

    [Fact]
    public void AnObjectThatIsNoFountainPropAnswersFoundButDoesNothing()
    {
        var (drinking, lines, _, _) = Make(isFountain: false);
        Assert.Equal(0, drinking.Drink(0, FountainTag));
        Assert.Empty(lines.Said);
    }

    [Fact]
    public void TheMinuteRunsTheTimersDownWhereTheRulesRun()
    {
        var (drinking, _, _, fountain) = Make(isFountain: true);
        fountain.Timer[0] = 2;
        fountain.Timer[3] = 1;
        drinking.Minute(rulesHere: false);
        Assert.Equal(2, fountain.Timer[0]);
        drinking.Minute(rulesHere: true);
        drinking.Minute(rulesHere: true);
        Assert.Equal([0, 0, 0, 0, 0, 0], fountain.Timer);
    }

    [Fact]
    public void AClicksDeedsGoInTheActionQueue()
    {
        var table = new CreatureTable();
        var motion = new PartyMotion();
        var deeds = new DeedRequests(motion, table);
        deeds.Fight(1, 40, 1);
        Assert.Equal(new QueuedDeed(DeedRequests.FightDeed, 40, 0, 1), motion.ActionQueue[1]);
        Assert.Equal(40, table[1].Target);
        Assert.True(motion.PanelDirty[1]);
        deeds.UseItem(2, 41, 3);
        Assert.Equal(new QueuedDeed(DeedRequests.UseDeed, 41, 3, 0), motion.ActionQueue[2]);
        deeds.Special(3, 42, 2, 0);
        Assert.Equal(new QueuedDeed(DeedRequests.SpecialDeed, 42, 2, 0), motion.ActionQueue[3]);
        deeds.Hide(4);
        Assert.Equal(new QueuedDeed(DeedRequests.HideDeed, 4, 0, 0), motion.ActionQueue[4]);
        deeds.Steal(5, 43);
        Assert.Equal(new QueuedDeed(DeedRequests.StealDeed, 43, 0, 0), motion.ActionQueue[5]);
        deeds.Bite(0, 44, 0);
        Assert.Equal(new QueuedDeed(DeedRequests.BiteDeed, 44, 0, 0), motion.ActionQueue[0]);
    }
}
