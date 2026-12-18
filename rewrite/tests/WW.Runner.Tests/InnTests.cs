using WW.TestSupport;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Screens;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The inn's branches the creation tour does not reach, driven through its layout: a full party refuses a seventh member, a member of another town
/// cannot join, a member at the morgue keeps the party in (the warning), the step buttons go around the party, a removed member is written back at the inn.
/// </summary>
public sealed class InnTests
{
    private const int Turn = 45;

    // the screens the inn opens, noted
    private sealed class Seams : IInnSeams
    {
        public List<string> Asked { get; } = [];

        public void Create(int slot, Action done) => done();

        public void Review(int slot, Action done) => done();

        public void Ask(string text, bool question, Action<int> answered)
        {
            Asked.Add(text);
            answered(1);
        }

        public void Revert()
        {
        }
    }

    private static (Inn Inn, RosterFile Roster, Seams Seams)? Make(int members, Action<int, PartyMember>? shape = null)
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Console.WriteLine("NOT RUN: no game folder");
            return null;
        }
        var content = CreationContent.Load(new FolderGameFiles(folder));
        var roster = new RosterFile(null);
        for (var slot = 0; slot < members; slot++)
        {
            var m = NewMember.Blank();
            m.Name[0] = (byte)('A' + slot);
            m.Petrified = 0;
            m.RosterSlot = slot;
            shape?.Invoke(slot, m);
            roster.Write(slot, m, Inn.AtTheInn);
        }
        var seams = new Seams();
        return (new Inn(roster, new TownParty(), new ClassicInnLayout(), seams, content.InnTexts, content.Inventory(new GameRandom(1)), 0, 1, false), roster, seams);
    }

    // a click on the element with a command and argument (the layout of the last turn), and a turn after it
    private static void Click(Inn inn, InnCommand command, int argument)
    {
        inn.Turn(new ScreenPointer(0, 0, ScreenButtons.None), Turn);
        var e = inn.Layout.Fields.First(f => f.Command == (int)command && f.Argument == argument);
        var at = new ScreenPointer((e.Area.Left + e.Area.Right) / 2, (e.Area.Top + e.Area.Bottom) / 2, ScreenButtons.LeftPressed | ScreenButtons.LeftHeld);
        inn.Turn(at, Turn);
        for (var n = 0; n < 6; n++)
        {
            inn.Turn(new ScreenPointer(0, 0, ScreenButtons.None), Turn);
        }
    }

    /// <summary>
    /// A network game's inn takes one member into each player's party (each player plays one character), and writes the player's id in it; single play's
    /// takes six. Two players' inns over their own rosters each take their own one.
    /// </summary>
    [Fact]
    public void ANetworkGamesInnTakesOneMemberPerPlayer()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Console.WriteLine("NOT RUN: no game folder");
            return;
        }
        var content = CreationContent.Load(new FolderGameFiles(folder));
        foreach (var player in new[] { 1, 2 })
        {
            if (Make(3) is not var (_, roster, seams))
            {
                return;
            }
            var inn = new Inn(roster, new TownParty(), new ClassicInnLayout(), seams, content.InnTexts, content.Inventory(new GameRandom(1)), 0, player, false,
                multiPlayer: true);
            for (var slot = 0; slot < 3; slot++)
            {
                Click(inn, InnCommand.Roster, slot);
            }
            Assert.Equal(1, inn.Party.Count);
            Assert.Equal([2, 0, 0], roster.Values.Take(3));
            Assert.Equal(player, inn.Party.Records[inn.Party.Order[0]]!.Player);
        }
    }

    [Fact]
    public void AFullPartyTakesNoSeventhMember()
    {
        if (Make(7) is not var (inn, roster, _))
        {
            return;
        }
        for (var slot = 0; slot < 7; slot++)
        {
            Click(inn, InnCommand.Roster, slot);
        }
        Assert.Equal(6, inn.Party.Count);
        Assert.Equal([2, 2, 2, 2, 2, 2, 0], roster.Values.Take(7));
        Assert.Equal(Inn.AtTheInn, roster.Values[6]);
        Assert.Equal(1, inn.Party.Records[0]!.Player);
    }

    [Fact]
    public void AMemberOfAnotherTownCannotJoin()
    {
        if (Make(2, (slot, m) => m.HomeTown = slot) is not var (inn, _, _))
        {
            return;
        }
        Click(inn, InnCommand.Roster, 1);
        Assert.Equal(0, inn.Party.Count);
        Assert.Equal(3, inn.Status.Statuses[1]);
        Click(inn, InnCommand.Roster, 0);
        Assert.Equal(1, inn.Party.Count);
    }

    [Fact]
    public void AMemberAtTheMorgueKeepsThePartyIn()
    {
        if (Make(1, (_, m) => m.Petrified = 3) is not var (inn, _, seams))
        {
            return;
        }
        inn.Turn(new ScreenPointer(0, 0, ScreenButtons.None), Turn);
        Assert.Equal((4, true), (inn.Status.Statuses[0], inn.Status.Selectable[0]));
        Click(inn, InnCommand.Roster, 0);
        Assert.Equal(1, inn.Party.Count);
        Click(inn, InnCommand.Ball, (int)InnBall.Exit);
        Assert.False(inn.Left);
        Assert.Single(seams.Asked);
    }

    [Fact]
    public void TheStepButtonsGoAroundAndARemovedMemberIsWrittenBack()
    {
        if (Make(3) is not var (inn, roster, _))
        {
            return;
        }
        for (var slot = 0; slot < 3; slot++)
        {
            Click(inn, InnCommand.Roster, slot);
        }
        Assert.Equal(0, inn.Party.Steered);
        Click(inn, InnCommand.StepMember, 0);
        Assert.Equal(2, inn.Party.Steered);
        Click(inn, InnCommand.StepMember, 1);
        Assert.Equal(0, inn.Party.Steered);
        Click(inn, InnCommand.Member, 1);
        Assert.Equal(1, inn.Party.Steered);
        Click(inn, InnCommand.Ball, (int)InnBall.Remove);
        Assert.Equal([0, 2], inn.Party.Order);
        Assert.Equal(0, inn.Party.Steered);
        Assert.Equal(Inn.AtTheInn, roster.Values[1]);
        Assert.Equal(1, roster.Read(1).Player);
        Click(inn, InnCommand.Ball, (int)InnBall.Exit);
        Assert.True(inn.Left);
    }
}
