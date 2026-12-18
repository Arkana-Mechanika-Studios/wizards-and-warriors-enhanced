using WW.Core.Composition;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The trap screen (DisarmTrapLoop_) driven through a layout of our own, without the game's files: its entry from the inspect mode, the disarming's draws
/// and its message, the bash, the stop, and the lock's drawn devices. The expected values are as the original behaves.
/// </summary>
public sealed class TrapRequestTests
{
    private const int Member = 0, Tag = 0x08000123, FrameMs = 45;
    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    // a layout of our own: the pointer's column is the command, its row the argument
    private sealed class ColumnLayout : IWorldLayout
    {
        public ScreenLayout Build(WorldInterface ui) => ScreenLayout.Empty;

        public WorldPick Pick(ScreenPointer p) => p.X == 0 ? default : new WorldPick((WorldCommand)p.X, p.Y, 1);

        public bool InView(ScreenPointer p) => p.X == 0;
    }

    private sealed class Party : IWorldParty
    {
        public int Count => 3;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanStepTo(int member) => true;

        public int SelectRefusal(int member) => 0;

        public bool Transformed(int member) => false;

        public bool HasSorcery(int member) => false;

        public IReadOnlyList<string>? Answers(int member) => null;
    }

    private sealed class Seams(int chance) : IWorldInterfaceSeams, ITrapScreenSeams
    {
        public int? OpenedTag { get; set; }

        public bool AlreadyOpened(int tag) => OpenedTag == tag;

        public readonly List<string> Calls = [];

        public void Mode(int member, int mode) => Calls.Add($"mode {mode}");

        public void ScrollList(int member, int step)
        {
        }

        public void PickList(int member, int list)
        {
        }

        public void Option(int member, int value) => Calls.Add($"option {value}");

        public void Steer(int member) => Calls.Add($"steer {member}");

        public void ClearActions(int member) => Calls.Add($"clear {member}");

        public void Sheet(int member, int book) => Calls.Add($"sheet {member}");

        public void DragMember(int member, int place)
        {
        }

        public void Answer(int member, int answer)
        {
        }

        public void DragDialog(int member)
        {
        }

        public void TiltCamera(int member)
        {
        }

        public void Refuse() => Calls.Add("refuse");

        public int DisarmChance(int member, int level) => chance;

        public (int Strength, int ClassCode, int MageLevel) Basher(int member) => (10, 0, 0);

        public void Send(int member, int tag, int practice, int flags) => Calls.Add($"send {tag} {practice} {flags}");

        public void Sound(int sound, int member) => Calls.Add($"sound {sound}");

        public bool CanAct(int member) => true;

        public bool CanTakeMode(int member) => true;

        public void EndDisarming(int member, int sequence)
        {
        }
    }

    // member 0 in the fight mode examines a trap: the inspect mode with the trap's kind, level and tag; the walk's turn end enters the screen
    private static (WorldInterface Ui, TrapRequest Trap, Seams Seams, PartyControls Controls) Inspect(int kind, int level, int chance, uint seed = 7)
    {
        var controls = new PartyControls();
        controls.SetReadyMode(Member, PartyControls.FightMode, 0, 1);
        var seams = new Seams(chance);
        var ui = new WorldInterface(new Party(), controls.Modes, Member, seams, new ColumnLayout());
        var trap = new TrapRequest(ui, controls, new bool[6], new GameRandom(seed), seams);
        ui.Trap = trap;
        controls.SetReadyMode(Member, PartyControls.InspectMode, kind, 1);
        (controls.InspectTrap[Member], controls.InspectLevel[Member], controls.InspectTag[Member]) = (kind, level, Tag);
        trap.Enter(Member);
        return (ui, trap, seams, controls);
    }

    private static ScreenPointer Press(int button) => new((int)WorldCommand.TrapButton, button, Click);

    // turns until the screen ends (at most its ten seconds and a little)
    private static void PlayOut(WorldInterface ui, TrapRequest trap)
    {
        for (var n = 0; n < 300 && trap.Open; n++)
        {
            ui.Turn(default, FrameMs);
        }
        Assert.False(trap.Open);
    }

    [Fact]
    public void AnotherPlayerOpeningThisBoxCancelsAPendingBash()
    {
        var (ui, trap, seams, controls) = Inspect(kind: 2, level: 1, chance: 50);
        ui.Turn(Press(TrapRequest.BashButton), FrameMs);
        seams.OpenedTag = Tag + 1;
        ui.Turn(default, FrameMs);
        Assert.True(trap.Open);
        seams.OpenedTag = Tag;
        ui.Turn(default, FrameMs);
        Assert.False(trap.Open);
        Assert.Equal(0, controls.DisarmLock[Member]);
        Assert.Equal(PartyControls.FightMode, controls.Modes[Member]);
        Assert.DoesNotContain(seams.Calls, call => call.StartsWith("send ", StringComparison.Ordinal));
    }

    [Fact]
    public void TheInspectModeOpensTheScreenWithItsTrapAndTheSmallDialog()
    {
        var (ui, trap, _, controls) = Inspect(kind: 2, level: 4, chance: 50);
        Assert.True(trap.Open);
        Assert.Equal((2, 4, 100), (trap.Kind, trap.Level, trap.Percent));
        Assert.Equal(2, ui.DialogSize);
        Assert.Equal(1, controls.DisarmLock[Member]);
        Assert.All(Enumerable.Range(0, TrapRequest.Devices), d => Assert.Equal(TrapRequest.Normal, trap.Device(d)));
        // nothing runs before a button: the screen stays, the bar full
        for (var n = 0; n < 400; n++)
        {
            ui.Turn(default, FrameMs);
        }
        Assert.True(trap.Open);
        Assert.Equal(100, trap.Percent);
    }

    [Fact]
    public void HoldingTheTrapSkullScrollsSixLinesAndPausesTheDeviceClock()
    {
        var (ui, trap, _, _) = Inspect(kind: 2, level: 1, chance: 95);
        ui.Turn(Press(TrapRequest.DisarmButton), FrameMs);
        ui.Turn(new((int)WorldCommand.DialogSkull, 452, Click), FrameMs);
        var percent = trap.Percent;
        ui.Turn(new(0, 320, ScreenButtons.LeftHeld), 15000);
        Assert.Equal((68, 68, 6), (ui.Drag.Pixels, ui.Drag.FirstLine, ui.Drag.Rows));
        Assert.Equal(percent, trap.Percent);
        Assert.True(trap.Open);
        ui.Turn(default, FrameMs);
        Assert.False(ui.Drag.Active);
        Assert.Equal((0, 0, 2), (ui.Drag.Pixels, ui.Drag.FirstLine, ui.DialogSize));
    }

    [Fact]
    public void ASureHandDisarmsTheTrapAndTheKeptModeComesBack()
    {
        var (ui, trap, seams, controls) = Inspect(kind: 2, level: 1, chance: 95);
        ui.Turn(Press(TrapRequest.DisarmButton), FrameMs);
        Assert.True(trap.Pressed(TrapRequest.DisarmButton));
        PlayOut(ui, trap);
        Assert.Equal($"send {Tag} 2 0", Assert.Single(seams.Calls, c => c.StartsWith("send", StringComparison.Ordinal)));
        Assert.Equal(PartyControls.FightMode, controls.Modes[Member]);
        Assert.Equal(0, ui.DialogSize);
        Assert.Equal(0, controls.DisarmLock[Member]);
    }

    [Fact]
    public void AClumsyHandSetsTheTrapOffWithItsKind()
    {
        var (ui, trap, seams, _) = Inspect(kind: 5, level: 9, chance: 0);
        ui.Turn(Press(TrapRequest.DisarmButton), FrameMs);
        PlayOut(ui, trap);
        Assert.Equal($"send {Tag} 5 1", Assert.Single(seams.Calls, c => c.StartsWith("send", StringComparison.Ordinal)));
    }

    [Fact]
    public void TheBashSoundsHitsEveryDeviceAndAlwaysSetsTheTrapOff()
    {
        var (ui, trap, seams, _) = Inspect(kind: 3, level: 0, chance: 50);
        ui.Turn(Press(TrapRequest.BashButton), FrameMs);
        Assert.Equal(0, trap.Percent);                          // the bash shows the bar empty
        Assert.Equal("sound 686", seams.Calls.First(c => c.StartsWith("sound", StringComparison.Ordinal)));
        Assert.Contains(seams.Calls.Where(c => c.StartsWith("sound", StringComparison.Ordinal)).Skip(1).First(),
            new[] { 1, 16, 17, 21, 2, 19, 563, 564 }.Select(s => $"sound {s}"));
        // the stop does nothing during a bash; the bash ends after its 1,200 ms with a set-off (2, or 6 when every live device was hit)
        ui.Turn(Press(TrapRequest.StopButton), FrameMs);
        Assert.True(trap.Open);
        PlayOut(ui, trap);
        Assert.Matches($"^send {Tag} 3 [26]$", Assert.Single(seams.Calls, c => c.StartsWith("send", StringComparison.Ordinal)));
    }

    [Fact]
    public void TheStopButtonLeavesWithNothingSent()
    {
        var (ui, trap, seams, controls) = Inspect(kind: 1, level: 2, chance: 50);
        ui.Turn(Press(TrapRequest.StopButton), FrameMs);
        Assert.False(trap.Open);
        Assert.DoesNotContain(seams.Calls, c => c.StartsWith("send", StringComparison.Ordinal));
        Assert.Equal(PartyControls.FightMode, controls.Modes[Member]);
    }

    [Fact]
    public void ALocksDevicesAreDrawnByItsLevelThenTheFirstDevice()
    {
        const uint Seed = 12345;
        // InitTrapDevices_: clamp(6 / 2 + 2, 2, 9) = 5 distinct devices, a draw on a taken one drawn again; then one draw of the current device
        var expected = new GameRandom(Seed);
        var mask = 0;
        for (var left = 5; left > 0;)
        {
            var d = expected.Next(TrapRequest.Devices);
            if ((mask & (1 << d)) == 0)
            {
                mask |= 1 << d;
                left--;
            }
        }
        expected.Next(TrapRequest.Devices);
        Assert.Equal(expected.Next(1000), NextAfterEntry(Seed));
    }

    // the generator's next draw after the screen's entry with a seed (the entry's own draws taken)
    private static int NextAfterEntry(uint seed)
    {
        var controls = new PartyControls();
        var seams = new Seams(50);
        var ui = new WorldInterface(new Party(), controls.Modes, Member, seams, new ColumnLayout());
        var random = new GameRandom(seed);
        var trap = new TrapRequest(ui, controls, new bool[6], random, seams);
        (controls.InspectTrap[Member], controls.InspectLevel[Member]) = (0, 6);
        trap.Enter(Member);
        return random.Next(1000);
    }
}
