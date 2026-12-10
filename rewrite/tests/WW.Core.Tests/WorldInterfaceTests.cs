using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;
using WW.Core.Composition;

namespace WW.Core.Tests;

/// <summary>
/// The world screen's interface and the member's sheet without the game's files: the rules take named commands from a
/// layout and never a place, so a layout of our own drives them. The expected values are read as MovementLoop_ behaves, ProcessModeOp_, PCNextButton_
/// (d6spoke.c), PCInventory_ and PCStatusSwitchBox_ (pcinvent.c, pcstatus.c); the original's recorded turns are compared by SheetReplayTests.
/// </summary>
public sealed class WorldInterfaceTests
{
    // a layout of our own: the pointer's column is the command, its row the argument
    private sealed class ColumnLayout : IWorldLayout
    {
        public ScreenLayout Build(WorldInterface ui) => ScreenLayout.Empty;

        public WorldPick Pick(ScreenPointer p) => p.X == 0 ? default : new WorldPick((WorldCommand)p.X, p.Y, 1);

        public bool InView(ScreenPointer p) => p.X == 0;
    }

    private sealed class Party(int count) : IWorldParty
    {
        public readonly HashSet<int> Away = [];

        public int Count => count;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanStepTo(int member) => !Away.Contains(member);

        public int SelectRefusal(int member) => Away.Contains(member) ? 2 : 0;

        public bool Transformed(int member) => false;

        public bool HasSorcery(int member) => member == 0;

        public IReadOnlyList<string>? Answers(int member) => null;
    }

    private sealed class Seams : IWorldInterfaceSeams
    {
        public readonly List<string> Calls = [];

        public void Mode(int member, int mode) => Calls.Add($"mode {member} {mode}");

        public void ScrollList(int member, int step) => Calls.Add($"scroll {member} {step}");

        public void PickList(int member, int list) => Calls.Add($"list {member} {list}");

        public void Option(int member, int value) => Calls.Add($"option {value}");

        public void Steer(int member) => Calls.Add($"steer {member}");

        public void ClearActions(int member) => Calls.Add($"clear {member}");

        public void Sheet(int member, int book) => Calls.Add($"sheet {member} {book}");

        public void DragMember(int member, int place) => Calls.Add($"drag {member}");

        public void Answer(int member, int answer) => Calls.Add($"answer {answer}");

        public void DragDialog(int member)
        {
        }

        public void TiltCamera(int member) => Calls.Add("tilt");

        public void Refuse() => Calls.Add("refuse");
    }

    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld, Right = ScreenButtons.RightPressed | ScreenButtons.RightHeld;

    private static (WorldInterface Ui, Seams Seams, Party Party) Make(int steered = 0)
    {
        var party = new Party(4);
        var seams = new Seams();
        return (new WorldInterface(party, new int[6], steered, seams, new ColumnLayout()), seams, party);
    }

    [Fact]
    public void AModeBallIsItsModeForTheSteeredMember_TheSpellBallRefusesWithoutMana()
    {
        var (ui, seams, _) = Make(steered: 1);
        ui.Turn(new ScreenPointer((int)WorldCommand.Mode, 3, Click), 45);
        ui.Turn(new ScreenPointer((int)WorldCommand.Mode, 1, Click), 45);
        ui.Turn(new ScreenPointer((int)WorldCommand.Mode, 2, ScreenButtons.LeftHeld), 45);
        Assert.Equal(["mode 1 3", "refuse"], seams.Calls);
    }

    [Fact]
    public void AStepButtonSteersTheNextMemberThatCanBeSteered_ARightClickOnAPortraitOpensItsSheet()
    {
        var (ui, seams, party) = Make();
        party.Away.Add(1);
        ui.Turn(new ScreenPointer((int)WorldCommand.StepMember, 1, Click), 45);
        Assert.Equal(2, ui.Steered);
        Assert.Equal(WorldInterface.PressMs, ui.StepPress[1]);
        ui.Turn(new ScreenPointer((int)WorldCommand.StepMember, 0, Click), 45);
        Assert.Equal(0, ui.Steered);
        ui.Turn(new ScreenPointer((int)WorldCommand.Member, 3, Right), 45);
        Assert.Equal(["steer 2", "steer 0", "clear 3", "steer 3", "sheet 3 2"], seams.Calls);
    }

    [Fact]
    public void AClickOnTheSteeredPortraitClearsItsActions_ARefusedMemberIsNotSteered()
    {
        var (ui, seams, party) = Make();
        party.Away.Add(2);
        ui.Turn(new ScreenPointer((int)WorldCommand.Member, 0, Click), 45);
        ui.Turn(new ScreenPointer((int)WorldCommand.Member, 2, Click), 45);
        Assert.Equal(0, ui.Steered);
        Assert.Equal(["clear 0", "refuse"], seams.Calls);
    }

    [Fact]
    public void AClickOnNoElementGoesIntoTheView()
    {
        var (ui, seams, _) = Make();
        ui.Turn(new ScreenPointer(0, 100, Click), 45);
        Assert.True(ui.ViewClick);
        ui.Turn(new ScreenPointer((int)WorldCommand.Option, 50, Click), 45);
        Assert.False(ui.ViewClick);
        Assert.True(ui.OptionPressed(2));
        Assert.Equal(["option 50"], seams.Calls);
    }
}

/// <summary>The mode balls' rules over plain facts: the ready modes they set, the spells remembered (from the original of d6spoke.c).</summary>
public sealed class ModeBallsTests
{
    private sealed class Facts : IModeFacts
    {
        public readonly PartyMember Member = new();
        public readonly Creature Body = new();

        public PartyMember Record(int member) => Member;

        public Creature Creature(int member) => Body;

        public IReadOnlyList<int> UseList(PartyMember record, int list) => list == 0 ? [3, 7] : [0, 3, 7];

        public int ItemSpell(int id) => -1;

        public int Targeting(int spell) => spell + 100;

        public int School(int spell) => spell % 6;

        public bool HasTrait(int member, int trait) => trait == 62;
    }

    private sealed class Seams : IModeSeams
    {
        public readonly List<string> Calls = [];

        public void Sheet(int member, int book, Action? closed)
        {
            Calls.Add($"sheet {book}");
            closed?.Invoke();
        }

        public void ShowMode(int member)
        {
        }

        public bool MapLoaded => true;

        public void LetGoTarget(int member) => Calls.Add("let go");
    }

    [Fact]
    public void TheFightBallSetsTheFight_AgainItOpensTheInventory()
    {
        var controls = new PartyControls();
        var seams = new Seams();
        var balls = new ModeBalls(controls, new bool[6], new Facts(), seams);
        balls.Press(0, 0);
        Assert.Equal(ModeBalls.FightMode, controls.Modes[0]);
        balls.Press(0, 0);
        Assert.Equal(["let go", "let go", "sheet 2"], seams.Calls);
    }

    [Fact]
    public void TheUseBallReadiesTheListsFirst_TheScrollStepsIt_TheRepeatButtonTakesTheWholePack()
    {
        var controls = new PartyControls();
        var facts = new Facts();
        var balls = new ModeBalls(controls, new bool[6], facts, new Seams());
        balls.Press(0, 3);
        Assert.Equal((ModeBalls.UseMode, 3), (controls.Modes[0], controls.Data[0]));
        balls.ScrollUse(0, 1);
        Assert.Equal(7, controls.Data[0]);
        balls.ScrollUse(0, 1);
        Assert.Equal(3, controls.Data[0]);
        balls.PickList(0, 1);
        Assert.Equal((ModeBalls.UseAllMode, 0), (controls.Modes[0], controls.Data[0]));
    }

    [Fact]
    public void TheSpecialBallTakesTheMembersOperation_TheSpellMemoryTurnsToASpellWithMana()
    {
        var controls = new PartyControls();
        var facts = new Facts();
        var balls = new ModeBalls(controls, new bool[6], facts, new Seams());
        balls.Press(0, 6);
        Assert.Equal((ModeBalls.SpecialMode, 1), (controls.Modes[0], controls.Data[0]));
        balls.AddSpellMemory(0, 10);
        balls.AddSpellMemory(0, 11);
        balls.AddSpellMemory(0, 10);
        Assert.Equal([10, 11, -1, -1, -1], balls.SpellMemory[0]);
        facts.Member.Mana[11 % 6] = 5;
        balls.AdvanceSpellMemory(0, 1);
        // the original's condensing (as the original behaves) moves on after a shift, so one gap stays: 10 ends third, not second
        Assert.Equal([11, -1, 10, -1, -1], balls.SpellMemory[0]);
        Assert.Equal((11, 11), (controls.Data[0], balls.KeptSpell[0]));
    }

    /// <summary>
    /// 1.2.5, on in both modes: a memory whose first entry is empty, with spells behind it and no mana for any, made the original's
    /// step loop turn for ever; the step now stops after one round of the memory. Before the fix this call never returned.
    /// </summary>
    [Fact]
    public async Task TheSpellMemoryStepEndsWhenNoSpellHasManaAndTheFirstEntryIsEmpty()
    {
        foreach (var rules in new[] { RuleSets.GameRules.Classic, RuleSets.GameRules.Fixed })
        {
            var controls = new PartyControls();
            var balls = new ModeBalls(controls, new bool[6], new Facts(), new Seams()) { GameRules = rules };
            int[] memory = [-1, 10, 11, -1, -1];
            memory.CopyTo(balls.SpellMemory[0], 0);
            var step1 = Task.Run(() => balls.AdvanceSpellMemory(0, 1));
            Assert.True(step1 == await Task.WhenAny(step1, Task.Delay(TimeSpan.FromSeconds(10))), $"the step hangs ({rules})");
            var stepBack1 = Task.Run(() => balls.AdvanceSpellMemory(0, -1));
            Assert.True(stepBack1 == await Task.WhenAny(stepBack1, Task.Delay(TimeSpan.FromSeconds(10))), $"the step back hangs ({rules})");
        }
    }
}
