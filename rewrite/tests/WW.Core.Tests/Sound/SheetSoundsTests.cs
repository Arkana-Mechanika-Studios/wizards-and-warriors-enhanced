using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;
using WW.Core.Sound;

namespace WW.Core.Tests.Sound;

/// <summary>The interface sounds the member's sheet, the requests and the level-up ask for: the same ones, at the same moments, as the original's loops.</summary>
public sealed class SheetSoundsTests
{
    private static readonly ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    private sealed class Party : ISheetParty
    {
        private readonly PartyMember[] _records = [.. Enumerable.Range(0, 4).Select(_ => new PartyMember { NextLevelExperience = 100 })];

        public int Count => 4;

        public int Member(int place) => place;

        public bool InPlay(int member) => true;

        public bool CanShow(int member) => true;

        public PartyMember Record(int member) => _records[member];

        public Creature Creature(int member) => new();
    }

    private sealed class Seams : ISheetSeams
    {
        public void LevelUp(int member)
        {
        }

        public void Refuse()
        {
        }
    }

    // the classic layout's places, as MemberSheetTests: a tab at (108 + 34 * tab, 88), a portrait at (540, 80 * place), the next member's button at (64, 176)
    private static ScreenPointer At(int x, int y) => new(x + 1, y + 1, Click);

    private static (MemberSheet Sheet, SoundCues Sounds) Open(int member)
    {
        var party = new Party();
        var sounds = new SoundCues();
        var panel = new SheetPanel(party, new Seams(), sounds);
        var layout = new ClassicSheetLayout(null, WW.Core.Text.FontMetrics.None);
        return (new MemberSheet(member, SheetBook.Statistics, (b, m) => new PanelBook(b, m, party, panel, layout), sounds), sounds);
    }

    private static int[] Heard(SoundCues sounds) => [.. sounds.Take().Select(c => c.Sound)];

    [Fact]
    public void ATabClickGivesTheClick_AnotherMembersPortraitTheSelectSound_TheShownOnesTheSameSound()
    {
        var (sheet, sounds) = Open(0);
        sheet.Turn(At(108 + 34 * 3, 88), 45);
        Assert.Equal([InterfaceSounds.Click], Heard(sounds));
        sheet.Turn(At(540, 80 * 2), 45);
        Assert.Equal([InterfaceSounds.SelectMember], Heard(sounds));
        sheet.Turn(At(540, 80 * 2), 45);
        Assert.Equal([InterfaceSounds.SelectMember], Heard(sounds));
    }

    [Fact]
    public void TheStepButtonGivesTheNextMemberSoundThenTheSelectSound()
    {
        var (sheet, sounds) = Open(0);
        sheet.Turn(At(64, 176), 45);
        Assert.Equal([InterfaceSounds.NextMember, InterfaceSounds.SelectMember], Heard(sounds));
    }

    [Fact]
    public void ARequestsButtonsGiveTheReadySoundOnceAndTheDoneSoundAtAClick()
    {
        var sounds = new SoundCues();
        var layout = new ClassicRequestLayout();
        var left = layout.Build("", -1).Field(1)!.Area;
        var request = new ButtonRequest("Quit?", layout, sounds);
        request.Turn(default, 45);
        Assert.Equal([InterfaceSounds.Ready], Heard(sounds));
        request.Turn(new ScreenPointer(left.Left + 1, left.Top + 1, Click), 45);
        Assert.Equal([InterfaceSounds.Done], Heard(sounds));
        request.Turn(default, 45);
        Assert.Empty(Heard(sounds));
    }

    [Fact]
    public void ATextRequestsButtonGivesTheDoneSound()
    {
        var sounds = new SoundCues();
        var layout = new ClassicRequestLayout();
        var left = layout.Build("", -1).Field(1)!.Area;
        var request = new TextRequest("Name?", "", 8, layout, sounds: sounds);
        request.Turn(new ScreenPointer(left.Left + 1, left.Top + 1, Click), 45, []);
        Assert.Equal([InterfaceSounds.Done], Heard(sounds));
    }
}
