using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The inn's review, played as a host plays it over the creation tour's roster (four members). The party is assembled, the review ball opens the
/// member's sheet at the inventory with the inn's balls (rename, delete, pool, close); the delete asks, strikes the member off the roster and hands its gold
/// to the member steered; the sheet closes to the inn. The rename edits the name in the record and raises it.
/// </summary>
public sealed class TownSheetTests
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const uint FrameMs = 45;

    private static (TownGame Town, List<byte[]> Written)? Open()
    {
        var game = WalkGameTests.GameFolder();
        var roster = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "creation-tour-20261115", GameArchive.RosterFile));
        if (game is null || roster is null || !File.Exists(roster))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the creation tour's roster");
            Console.WriteLine("NOT RUN: the creation tour's roster");
            return null;
        }
        var written = new List<byte[]>();
        var town = TownGame.Open(new FolderGameFiles(game), File.ReadAllBytes(roster), written.Add, 1);
        RosterRules.ResetToInn(town.Roster);
        town.OpenHub(0);
        town.OpenInn();
        return (town, written);
    }

    private static ScreenFrame Turn(TownGame town, short x = 0, short y = 0, PointerButtons buttons = PointerButtons.None, string typed = "") =>
        town.Turn(x, y, buttons, FrameMs, [.. typed.Select(c => (byte)c)]);

    // a click on the frame's element with a command name and argument, then turns until it acts (a ball's press is 200 ms, a request's 500)
    private static ScreenFrame Press(TownGame town, ScreenFrame frame, string command, int argument = -1)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && (argument < 0 || e.Argument == argument));
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        Turn(town, x, y, Click);
        for (var n = 0; n < 14; n++)
        {
            frame = Turn(town, x, y);
        }
        return frame;
    }

    private static ScreenFrame Assembled(TownGame town)
    {
        var frame = Turn(town);
        foreach (var slot in RosterRules.Listed(town.Roster).ToList())
        {
            frame = Press(town, frame, "Roster", slot);
        }
        Assert.Equal(4, town.Party.Count);
        return frame;
    }

    [Fact]
    public void TheInnsReviewDeletesAMemberAndHandsOnItsGold()
    {
        if (Open() is not { } opened)
        {
            return;
        }
        var town = opened.Town;
        var frame = Assembled(town);
        var second = town.Party.Member(1);
        frame = Press(town, frame, "Member", 1);
        Assert.Equal(second, town.Party.Steered);
        var gold = Core.Items.Inventory.GoldIn(town.Party.Records[second]!) + Core.Items.Inventory.GoldIn(town.Party.Records[town.Party.Member(0)]!);
        var slot = town.Party.Records[second]!.RosterSlot;

        frame = Press(town, frame, "Ball", (int)InnBall.Review);
        Assert.Equal(ScreenKind.MemberSheet, frame.Kind);
        Assert.Equal((int)SheetBook.Inventory, frame.PictureSet);
        var balls = frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "StatusBall").Select(e => e.Argument).ToList();
        Assert.Equal([0, 1, 3, 4], balls);

        frame = Press(town, frame, "StatusBall", 1);
        Assert.Equal(ScreenKind.Request, frame.Kind);
        frame = Press(town, frame, "Left");
        // the gold's warning
        Assert.Equal(ScreenKind.Request, frame.Kind);
        frame = Press(town, frame, "Left");
        for (var n = 0; n < 4; n++)
        {
            frame = Turn(town);
        }
        Assert.True(frame.Kind == ScreenKind.Inn, $"{frame.Kind}: {string.Join(" | ", frame.ElementSpan.ToArray().Select(e => ScreenCommandNames.Of(frame.Kind, e.Command)))}; party {town.Party.Count}, slot place {town.Roster.Places[slot]}");
        Assert.Equal(3, town.Party.Count);
        Assert.Equal(0, town.Roster.Places[slot]);
        Assert.DoesNotContain(slot, RosterRules.Listed(town.Roster));
        Assert.Equal(town.Party.Member(0), town.Party.Steered);
        Assert.Equal(gold, Core.Items.Inventory.GoldIn(town.Party.Records[town.Party.Steered]!));
        Assert.Equal(town.Roster.Bytes(), opened.Written[^1]);
    }

    [Fact]
    public void TheInnsReviewRenamesAMember()
    {
        if (Open() is not { } opened)
        {
            return;
        }
        var town = opened.Town;
        var frame = Press(town, Assembled(town), "Ball", (int)InnBall.Review);
        var steered = town.Party.Steered;
        frame = Press(town, frame, "StatusBall", 0);
        Assert.Equal(ScreenKind.Request, frame.Kind);
        // the town's request ignores Ctrl+L: the name taken back with backspaces, a new one typed and entered
        Turn(town, 0, 0, PointerButtons.None, new string('\b', 14));
        Turn(town, 0, 0, PointerButtons.None, "bo jo\r");
        frame = Turn(town);
        Assert.Equal(ScreenKind.MemberSheet, frame.Kind);
        Assert.Equal("Bo Jo", town.Party.Records[steered]!.NameText);
        Assert.Empty(town.Sheet!.Asked);
    }
    /// <summary>
    /// The tavern of the village, played through its frames: the guildmaster (Galliwag) greets the member steered through its script; a round of ale waits
    /// its 200 ms press, takes 10 gold, counts a round and tires the member; the chat and the exit talk to the guildmaster, and only its script's EXIT leaves
    /// (the party's records written back, the hub again).
    /// </summary>
    [Fact]
    public void TheTavernServesAleAndItsGuildmasterLetsThePartyLeave()
    {
        if (Open() is not { } opened)
        {
            return;
        }
        var town = opened.Town;
        Assembled(town);
        var steered = town.Party.Records[town.Party.Steered]!;
        var gold = steered.Gold;
        var fatigue = steered.Fatigue;
        town.OpenBuilding(GameStage.Tavern);
        var frame = Turn(town);
        for (var n = 0; n < 600 && (town.Building!.Talk.Queued || town.Building.Talk.Blocked > 0); n++)
        {
            frame = Turn(town);
        }
        Assert.Equal(ScreenKind.Building, frame.Kind);
        var building = town.Building!;
        Assert.Equal("Galliwag", building.Talk.Name);
        Assert.NotEmpty(building.Talk.Lines);
        var balls = frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Ball").Select(e => e.Argument).ToList();
        Assert.Equal([0, 1, 2, 3, 4], balls);

        frame = Press(town, frame, "Ball", 0);
        for (var n = 0; n < 600 && (town.Building!.Talk.Queued || town.Building.Talk.Blocked > 0); n++)
        {
            frame = Turn(town);
        }
        Assert.Equal(gold - Tavern.Price, steered.Gold);
        Assert.InRange(steered.Fatigue, Math.Min(fatigue + 10, steered.FatigueLimit), Math.Min(fatigue + 19, steered.FatigueLimit));

        var said = building.Talk.Lines.Count;
        frame = Press(town, frame, "Ball", 1);
        for (var n = 0; n < 600 && town.Building!.Talk.Queued && town.Building.Talk.Replies[town.Party.Steered] is null; n++)
        {
            frame = Turn(town);
        }
        // the question's answers are registered at the next turn's fields (the lock comes at the queue's turn, after them)
        frame = Turn(town);
        Assert.True(building.Talk.Lines.Count > said, string.Join(" / ", building.Talk.Lines));
        // answer a question if the chat asked one
        while (frame.Kind == ScreenKind.Building && frame.ElementSpan.ToArray().Any(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Answer"))
        {
            frame = Press(town, frame, "Answer", 0);
            for (var n = 0; n < 600 && (town.Building!.Talk.Queued || town.Building.Talk.Blocked > 0); n++)
            {
                frame = Turn(town);
            }
        }
        var writes = opened.Written.Count;
        frame = Press(town, frame, "Ball", 4);
        for (var n = 0; n < 2000 && frame.Kind == ScreenKind.Building; n++)
        {
            frame = Turn(town);
        }
        Assert.True(frame.Kind == ScreenKind.TownHub, string.Join(" / ", building.Talk.Lines) + " | asked " + string.Join(", ", town.Asked));
        Assert.True(opened.Written.Count > writes);
        Assert.Equal(steered.Gold, town.Roster.Read(steered.RosterSlot).Gold);
    }
}
