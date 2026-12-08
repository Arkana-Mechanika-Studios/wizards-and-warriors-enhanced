using WW.Core.Items;
using WW.Core.World;
using Xunit;

namespace WW.Core.Tests;

/// <summary>
/// A box that holds a chest monster, shaped as the shipped trap files have them (untrapped, chance 100, a monster record, kind 1 or 2: spoke 4's object
/// 100050 holds record 171 of kind 1, spoke 1's object 100406 record 268 of kind 2): the first touch opens it and lets the creature out.
/// </summary>
// new: tests TrapRules.Decide's chest monster (FixTheTrap_, ChestMonster_, InitTrapMonster_, NetMsg_ADDOEXT_, UpdateChestMonster_)
public sealed class ChestMonsterTests
{
    private const int Slot = 12, Member = 2, Monster = 40;

    [Fact]
    public void AKindOneMonsterRisesOutOfTheBoxAndFollowsIt()
    {
        var (rules, seams, trap) = Box(171, 1);
        rules.Decide(Member, 0, (int)ObjectRef.PropTag | Slot);
        Assert.Equal(
        [
            $"open {Slot}", $"sound {Slot}", $"monster {Member} (100, 240, 300) (0, 2, 0) 171", $"ready {Monster} 250", $"extension {Slot} {Monster} 3",
            $"follow {Slot}",
        ], seams.Calls);
        Assert.Equal(Trap.Open, trap.State);
    }

    [Fact]
    public void AKindTwoMonsterComesWithItsOwnSequenceAndStaysWhereItIs()
    {
        var (rules, seams, trap) = Box(268, 2);
        rules.Decide(Member, 0, (int)ObjectRef.PropTag | Slot);
        Assert.Equal([$"open {Slot}", $"sound {Slot}", $"monster {Member} (100, 100, 300) (0, 2, 0) 268", $"ready {Monster} 251"], seams.Calls);
        Assert.Equal(Trap.Open, trap.State);
    }

    [Fact]
    public void AnArmedBoxHoldsNoMonster()
    {
        var (rules, seams, trap) = Box(171, 1, kinds: 1, absent: 0);
        rules.Decide(Member, 0, (int)ObjectRef.PropTag | Slot);
        Assert.Empty(seams.Calls);
        Assert.Equal(Trap.Decided, trap.State);
    }

    private static (TrapRules Rules, Seams Seams, Trap Trap) Box(short type, int kind, int kinds = 0, byte absent = 100)
    {
        var trap = new Trap
        {
            ObjectId = 100050, Kinds = kinds, State = Trap.Undecided, AbsentChance = absent, MonsterChance = 100, MonsterType = type, MonsterKind = kind,
        };
        var objects = new LevelObjects();
        objects.Slots[Slot] = new LevelObject { Place = new Vec3(100f, 100f, 300f), Turn = new Vec3(0f, 2f, 0f) };
        var seams = new Seams();
        var rules = new TrapRules([trap], null!, objects, null!, null!, null!, null!, [], null!, null!, null!, null!, new GameRandom(1), seams);
        return (rules, seams, trap);
    }

    private sealed class Seams : ITrapSeams
    {
        public List<string> Calls { get; } = [];

        public int ChestMonster(int member, Vec3 place, Vec3 turn, int type)
        {
            Calls.Add($"monster {member} ({place.X}, {place.Y}, {place.Z}) ({turn.X}, {turn.Y}, {turn.Z}) {type}");
            return Monster;
        }

        public void OpenAnimation(int slot) => Calls.Add($"open {slot}");

        public void OpenSound(int slot) => Calls.Add($"sound {slot}");

        public void ReadyChestMonster(int mon, int sequence) => Calls.Add($"ready {mon} {sequence}");

        public void AddExtension(int slot, int other, int kind) => Calls.Add($"extension {slot} {other} {kind}");

        public void UpdateChestMonster(int slot) => Calls.Add($"follow {slot}");

        public void Line(TrapLine line, int member, int kind, bool toPlayer) => throw new InvalidOperationException();

        public void Talk(int member, int cry) => throw new InvalidOperationException();

        public void TrapSpell(int effect, Vec3 from, Vec3 toward, int member, int power, int spellRow) => throw new InvalidOperationException();

        public void Sound(int sound, Vec3 at) => throw new InvalidOperationException();

        public void HideLid(int slot) => throw new InvalidOperationException();

        public void HitSwitch(int member, int tag, int power) => throw new InvalidOperationException();

        public void RateLine(int member, int tag) => throw new InvalidOperationException();

        public void StartDisarming(int member) => throw new InvalidOperationException();

        public IReadOnlyList<TreasureEntry> TreasureRecord(int record) => throw new InvalidOperationException();
    }
}
