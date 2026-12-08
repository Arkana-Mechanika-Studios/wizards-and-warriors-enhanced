using WW.Core.Screens;
using WW.Core.Sound;

namespace WW.Core.Tests.Sound;

/// <summary>The interface sounds the town hub and party creation's balls ask for: the same ones, at the same moments, as the original's screen loops.</summary>
public sealed class ScreenSoundsTests
{
    private static readonly TownHubTexts Texts = new(
        ["Valeia Town", "Ishad Town", "Brimloch Town"], ["VALEIA", "ISHAD", "BRIMLOCH"],
        [.. Enumerable.Range(0, 12).Select(i => $"gate line {i}")], [.. Enumerable.Range(0, 17).Select(i => $"shop {i}")],
        "Enter %s", "Quit?", "exit hint", "load hint", "options hint", "Go To %s", "assemble", "Start Adventure", "Select %s", "Pool to %s", "review", "need ship");

    // a layout of our own: the pointer's column names the command (1 a member's portrait, 2 the step button, 3 the sheet ball, 4 the exit option)
    private sealed class ColumnLayout : ITownHubLayout
    {
        public ScreenLayout Build(TownHub hub) => ScreenLayout.Empty;

        public IEnumerable<ScreenElement> Texts(TownHub hub) => [];

        public TownPick Pick(ScreenPointer p) => p.X switch
        {
            1 => new(TownCommand.Member, 1, 1),
            2 => new(TownCommand.StepMember, 1, 2),
            3 => new(TownCommand.MemberSheet, 0, 3),
            4 => new(TownCommand.ExitGame, 0, 4),
            _ => new(TownCommand.None, 0, 0),
        };

        public bool InView(ScreenPointer p) => false;

        public TownSpot SpotAt(ScreenPointer p, int town, int mapFrame) => new(TownSpotKind.Shop, 0, 0);
    }

    private sealed class Party : ITownParty
    {
        public int Count => 3;

        public bool HasWarship => false;

        public int Member(int place) => place;

        public string Name(int member) => $"member {member}";

        public bool CanLead(int member) => true;
    }

    private sealed class Seams : ITownHubSeams
    {
        public void MemberSheet(int member)
        {
        }

        public void PoolGold(int member)
        {
        }

        public void DragMember(int member)
        {
        }

        public int StepMember(int member, bool next) => member + 1;

        public bool Confirm(string question) => false;

        public void GameOptions(int member)
        {
        }

        public void PartyToInn()
        {
        }
    }

    private const ScreenButtons Click = ScreenButtons.LeftPressed | ScreenButtons.LeftHeld;

    // the sounds asked by a click on the column in a hub of three members
    private static int[] HubSounds(int column, ScreenButtons buttons = Click)
    {
        var sounds = new SoundCues();
        var hub = new TownHub(0, new TownView(18), new Party(), new Seams(), new ColumnLayout(), Texts, sounds);
        hub.Turn(new ScreenPointer(column, 0, buttons), 45);
        return [.. sounds.Take().Select(c => c.Sound)];
    }

    /// <summary>A click on a portrait selects its member (43), the step button moves on (42), a ball or an option presses (23); the pointer resting asks nothing.</summary>
    [Fact]
    public void TheHubAsksForTheOriginalsSounds()
    {
        Assert.Equal([InterfaceSounds.SelectMember], HubSounds(1));
        Assert.Equal([InterfaceSounds.NextMember], HubSounds(2));
        Assert.Equal([InterfaceSounds.Click], HubSounds(3));
        Assert.Equal([InterfaceSounds.Click], HubSounds(4));
        Assert.Empty(HubSounds(2, ScreenButtons.None));
    }

    /// <summary>A hub made without cues (a replay) plays nothing and works as before.</summary>
    [Fact]
    public void AHubWithoutCuesIsSilent()
    {
        var hub = new TownHub(0, new TownView(18), new Party(), new Seams(), new ColumnLayout(), Texts);
        hub.Turn(new ScreenPointer(2, 0, Click), 45);
        Assert.Equal(1, hub.Selected);
    }

    /// <summary>A section's ball asks for the click when it is pressed, not when it acts.</summary>
    [Fact]
    public void ACreationBallClicksWhenPressed()
    {
        var sounds = new SoundCues();
        var ball = new CreationBall(sounds);
        ball.Press(CreationCommand.Back);
        Assert.Equal([InterfaceSounds.Click], sounds.Take().Select(c => c.Sound));
        ball.Run(CreationBall.PressMs);
        Assert.Empty(sounds.Take());
    }
}
