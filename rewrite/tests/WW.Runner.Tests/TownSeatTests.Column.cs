using WW.Core.Events;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using WW.Runner.Walk;
using static WW.Runner.Tests.SeatsTests;

namespace WW.Runner.Tests;

// v18i: a session's party column (the user's play test: in the inn and the town a player's column showed its own member alone, in the world both): every
// player's member in every column, in one order (the world's party in its order, then each player in its town in seat order); another player's row is
// shown and never steers or opens anything.
public sealed partial class TownSeatTests
{
    private const PointerButtons RightClick = PointerButtons.RightPressed | PointerButtons.RightHeld;

    // the names a frame's town column shows, in its rows, and the row each portrait field stands on (its argument, which pairs it with its panel)
    private static string[] Names(in FrameOutput output)
    {
        var names = new List<string>();
        foreach (var m in output.Party.MemberSpan)
        {
            names.Add(output.Party.NameOf(m).ToString());
        }
        return [.. names];
    }

    private static (int Row, int Top)[] Portraits(in ScreenFrame screen) =>
        [.. screen.ElementSpan.ToArray().Where(e => e.Kind == HostApi.ScreenElementKind.Portrait && e.Left >= 540).Select(e => (e.Argument, (int)e.Top)).OrderBy(p => p.Argument)];

    /// <summary>
    /// The guest in its town's hub while the host walks: its column shows the host's member (the world's) first, its own second, the fields at their rows; the
    /// host's world column shows the guest's member after its own. Then the host's player in its town too: both columns show the host's member and the guest's,
    /// in seat order.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void EveryPlayersMemberShowsInEveryColumn()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var host = game.World.World.Party[0];
        var hostName = game.Overlay().Members[0].Name;
        Assert.NotEqual("", hostName);
        var guestName = town.Party.Records[town.Party.Order[0]]!.NameText;
        game.AddSeat(town);
        var outputs = Step(game, Idle(0), Idle(0));
        Assert.Equal(ScreenKind.TownHub, outputs[1].Screen.Kind);
        Assert.Equal([hostName, guestName], Names(outputs[1]));
        Assert.Equal([(0, 0), (1, 80)], Portraits(outputs[1].Screen));
        Assert.Equal([hostName, guestName], game.Seats[0].LastOverlay.Members.Select(m => m.Name));
        Assert.Contains(game.Seats[0].LastOverlay.Interface, e => e.Command == nameof(WorldCommand.Member) && e.Argument == 1 && e.Top == 80);

        // the host's player in its town as well: seat order
        var deed = game.World.Events!.DeedState;
        (deed.TownNumber, deed.GameState) = (0, EventDeedState.LeaveLevelState);
        Step(game, Idle(0), Idle(0));
        outputs = Step(game, Idle(0), Idle(0));
        Assert.True(game.Seats[0].InTown);
        Assert.Equal([hostName, guestName], Names(outputs[0]));
        Assert.Equal([hostName, guestName], Names(outputs[1]));
        Assert.Equal([(0, 0), (1, 80)], Portraits(outputs[0].Screen));
    }

    /// <summary>
    /// A click on another player's row of the town's column does nothing in the player's town (no sheet, its own member steered as before); a click on its own
    /// row acts on its own member, as single play's click on a portrait does. In the world a click on another player's portrait does not steer it.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AnotherPlayersRowSteersNothing()
    {
        if (HostWithOneMember() is not { } game || GuestTown() is not { } town)
        {
            return;
        }
        var host = game.World.World.Party[0];
        var seat = game.AddSeat(town);
        Step(game, Idle(0), Idle(0));

        // the host's row (0), right-clicked: no sheet in the player's town
        Step(game, Idle(0), Idle(0, 590, 40, RightClick));
        Step(game, Idle(0), Idle(0, 590, 40));
        Assert.Null(town.Sheet);
        Assert.Equal(ScreenKind.TownHub, Step(game, Idle(0), Idle(0, 590, 40))[1].Screen.Kind);

        // its own row (1), right-clicked: its own member's sheet
        Step(game, Idle(0), Idle(0, 590, 120, RightClick));
        Step(game, Idle(0), Idle(0, 590, 120));
        Assert.NotNull(town.Sheet);
        Assert.Equal(town.Party.Order[0], town.Sheet!.Sheet.Current.Member);
        // the sheet closed by its member's picture (the sheet's exit)
        for (var i = 0; i < 40 && town.Sheet is not null; i++)
        {
            Step(game, Idle(0), Idle(0, 460, 63, i % 2 == 0 ? Click : PointerButtons.None));
        }
        Assert.Null(town.Sheet);

        // in the world: the guest's click on the host's portrait leaves the host's member the host's and the guest's its own
        ThroughGate(game, seat);
        var guest = seat.Steered;
        var portrait = game.Seats[1].LastOverlay.Interface.First(e => e.Command == nameof(WorldCommand.Member) && e.Argument == 0);
        var (x, y) = ((short)((portrait.Left + portrait.Right) / 2), (short)((portrait.Top + portrait.Bottom) / 2));
        Step(game, Idle(0), Idle(0, x, y, Click));
        Step(game, Idle(0), Idle(0, x, y));
        Assert.Equal(guest, seat.Steered);
        Assert.Equal(host, game.World.Steered);
        Assert.Equal(2, game.World.Creatures[seat.Steered].Player);
    }
}
