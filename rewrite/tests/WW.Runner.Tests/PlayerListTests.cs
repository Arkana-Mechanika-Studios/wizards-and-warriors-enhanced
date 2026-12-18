using WW.Core.Screens;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The host's player list and its question before a kick (round R6 of the project's design notes), and a session's menus that do not pause (D29):
/// every player's row (name, character, place, ping), 6009 Kick User on the other players still in the session only; the question takes a reason typed and
/// gives the kick once (Kick User, Enter, Ban User), 6028 Cancel and Escape go back; Back closes the list; the session menus' entries and tooltips.
/// </summary>
// new: no original counterpart; tests of PlayerList and ListMenu.InSession
public sealed class PlayerListTests
{
    private const byte Return = 13, Escape = 27, Backspace = 8;

    private static readonly MultiplayerWords Words = MultiplayerWords.English;

    private static PlayerList List() => new(Words)
    {
        Players =
        [
            new SessionPlayer(0, "Gwen", "Aldo", SeatPlace.World, 0),
            new SessionPlayer(1, "Bo", "Brea", SeatPlace.Town, 23),
            new SessionPlayer(2, "Cy", null, SeatPlace.Away, 0),
            new SessionPlayer(3, "Dee", "Dorn", SeatPlace.Away, 0, Banned: true),
        ],
    };

    private static IReadOnlyList<string> Texts(ScreenLayout layout) => [.. layout.Elements.Select(e => e.Text)];

    [Fact]
    public void TheListShowsEveryPlayerAndKicksOnlyThoseInTheSession()
    {
        var list = List();
        var layout = list.Layout();
        var texts = Texts(layout);
        Assert.Contains(Words.Game(8512), texts);
        Assert.Contains("Gwen", texts);
        Assert.Contains("Aldo", texts);
        Assert.Contains(Words["mp.room.host"], texts);
        Assert.Contains(Words["mp.players.inWorld"], texts);
        Assert.Contains("Brea", texts);
        Assert.Contains(Words["mp.players.inTown"], texts);
        Assert.Contains(Words.Of("settings.value.milliseconds", "23"), texts);
        Assert.Contains(Words["mp.players.none"], texts);
        Assert.Contains(Words["mp.players.away"], texts);
        Assert.Contains(Words["mp.players.banned"], texts);
        var kicks = layout.Fields.Where(f => f.Command == (int)MenuCommand.Kick).Select(f => f.Argument).ToArray();
        Assert.Equal([1], kicks);                                           // not the host, not an away or banned player
        Assert.Equal(Words.Game(6009), layout.Fields.First(f => f.Command == (int)MenuCommand.Kick).Text);
        Assert.Contains($"{MenuCommand.Kick}:1", list.Tips.Keys);

        list.Click(MenuCommand.Kick, 0);                                    // the host's own row: nothing
        list.Click(MenuCommand.Kick, 2);                                    // away: nothing
        Assert.Null(list.Asking);
        list.Click(MenuCommand.Back, 0);
        Assert.True(list.Closed);
    }

    [Fact]
    public void TheQuestionTakesAReasonAndGivesTheKickOnce()
    {
        var list = List();
        list.Click(MenuCommand.Kick, 1);
        Assert.Equal("Bo", list.Asking!.Name);
        var layout = list.Layout();
        Assert.Contains(Words.Of("mp.kick.title", "Bo"), Texts(layout));
        Assert.Contains(Words["mp.kick.typeReason"], Texts(layout));
        Assert.Equal([Words.Game(6009), Words.Game(6010), Words.Game(6028)],
            layout.Fields.Where(f => f.Kind == ScreenElementKind.Button).Select(f => f.Text));
        Assert.Equal(3, list.Tips.Count);

        list.Type([.. "spamx"u8, Backspace, (byte)'!']);
        Assert.Equal("spam!", list.Reason);
        Assert.Contains(Words.Of("mp.kick.reason", "spam!_"), Texts(list.Layout()));
        list.Type([Return]);
        Assert.Equal((1, "spam!", false), list.TakeKick());
        Assert.Null(list.TakeKick());
        Assert.Null(list.Asking);

        // Ban User; Cancel and Escape go back without a kick
        list.Click(MenuCommand.Kick, 1);
        list.Type([.. " flood "u8]);
        list.Click(MenuCommand.Ban, 1);
        Assert.Equal((1, "flood", true), list.TakeKick());
        list.Click(MenuCommand.Kick, 1);
        list.Click(MenuCommand.Back, 0);
        Assert.Null(list.Asking);
        Assert.False(list.Closed);
        list.Click(MenuCommand.Kick, 1);
        list.Type([Escape]);
        Assert.Null(list.Asking);
        Assert.Null(list.TakeKick());
        list.Type([Escape]);
        Assert.True(list.Closed);
    }

    [Fact]
    public void TheSessionMenusOfferTheirEntriesWithTooltips()
    {
        var texts = MenuTexts.English;
        var host = ListMenu.InSession(texts, Words.Game(8512));
        Assert.Equal([MenuCommand.Resume, MenuCommand.Players, MenuCommand.Settings, MenuCommand.MainMenu], host.Items.Select(i => i.Command));
        var player = ListMenu.InSession(texts, null);
        Assert.Equal([MenuCommand.Resume, MenuCommand.Leave], player.Items.Select(i => i.Command));
        Assert.Equal(texts["mp.menu.leave"], player.Items[1].Label);
        Assert.Equal(MenuCommand.Resume, player.Press(MenuKey.Back));
        var tips = ListMenu.SessionTips(texts);
        Assert.Equal(texts["mp.tip.leave"], tips[$"{MenuCommand.Leave}:0"]);
        Assert.Equal(texts["mp.tip.players"], tips[$"{MenuCommand.Players}:0"]);
    }
}
