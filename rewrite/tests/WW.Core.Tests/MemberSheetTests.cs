using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;

namespace WW.Core.Tests;

/// <summary>
/// The member's sheet's switch box and shared panel without the game's files: a tab switches the book, a portrait goes to another member, the
/// picture closes the sheet once its 200 ms press has shown. From the original of PCStatusSwitchBox_ (pcstatus.c), PCInventory_ and PCSTATUSNextButton_ (pcinvent.c);
/// the recorded turns are compared by SheetReplayTests.
/// </summary>
public sealed class MemberSheetTests
{
    private sealed class Party : ISheetParty
    {
        public readonly HashSet<int> Away = [];
        private readonly PartyMember[] _records = [.. Enumerable.Range(0, 4).Select(_ => new PartyMember { NextLevelExperience = 100 })];

        public int Count => 4;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanShow(int member) => !Away.Contains(member);

        public PartyMember Record(int member) => _records[member];

        public Creature Creature(int member) => new();
    }

    private sealed class Seams : ISheetSeams
    {
        public int Refused;

        public void LevelUp(int member)
        {
        }

        public void Refuse() => Refused++;
    }

    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    // the classic layout's places: a tab at (108 + 34 * tab, 88), a portrait at (540, 80 * place), the picture at (392, 8), the next member's button at (64, 176)
    private static ScreenPointer At(int x, int y) => new(x + 1, y + 1, Click);

    private static (MemberSheet Sheet, Party Party, Seams Seams) Open(int member, SheetBook book, Action<int>? left = null)
    {
        var party = new Party();
        var seams = new Seams();
        var panel = new SheetPanel(party, seams);
        var layout = new ClassicSheetLayout(null, WW.Core.Text.FontMetrics.None);
        return (new MemberSheet(member, book, (b, m) => new PanelBook(b, m, party, panel, layout)) { Left = left }, party, seams);
    }

    [Fact]
    public void ATabSwitchesTheBook_APortraitGoesToItsMember()
    {
        var (sheet, _, _) = Open(0, SheetBook.Statistics);
        sheet.Turn(At(108 + 34 * 3, 88), 45);
        Assert.Equal((SheetBook.Skills, 0), (sheet.Current.Book, sheet.Current.Member));
        sheet.Turn(At(540, 80 * 2), 45);
        Assert.Equal((SheetBook.Skills, 2), (sheet.Current.Book, sheet.Current.Member));
        Assert.False(sheet.Closed);
    }

    [Fact]
    public void TheNextMemberSkipsOneTheSheetCannotShow_AShownOneRefusesToBeShown()
    {
        var (sheet, party, seams) = Open(0, SheetBook.Statistics);
        party.Away.Add(1);
        sheet.Turn(At(64, 176), 45);
        Assert.Equal(2, sheet.Current.Member);
        sheet.Turn(At(540, 80), 45);
        Assert.Equal((2, 1), (sheet.Current.Member, seams.Refused));
    }

    [Fact]
    public void ThePictureClosesTheSheetAfterItsPress()
    {
        var (sheet, _, _) = Open(1, SheetBook.Statistics);
        sheet.Turn(At(392, 8), 45);
        Assert.False(sheet.Closed);
        for (var turn = 0; turn < 4; turn++)
        {
            sheet.Turn(new ScreenPointer(0, 0, ScreenButtons.None), 45);
            Assert.False(sheet.Closed);
        }
        sheet.Turn(new ScreenPointer(0, 0, ScreenButtons.None), 45);
        Assert.True(sheet.Closed);
        Assert.False(sheet.Moved);
    }

    /// <summary>A return that switches no book leaves its member (the town records it, RecordPC_): going to another member and closing; a tab does not.</summary>
    [Fact]
    public void GoingToAnotherMemberOrClosingLeavesTheMember_ATabDoesNot()
    {
        var left = new List<int>();
        var (sheet, _, _) = Open(0, SheetBook.Statistics, left.Add);
        sheet.Turn(At(108 + 34 * 3, 88), 45);
        Assert.Empty(left);
        sheet.Turn(At(540, 80 * 2), 45);
        Assert.Equal([0], left);
        sheet.Turn(At(392, 8), 45);
        for (var turn = 0; turn < 5; turn++)
        {
            sheet.Turn(new ScreenPointer(0, 0, ScreenButtons.None), 45);
        }
        Assert.True(sheet.Closed);
        Assert.Equal([0, 2], left);
    }
}
