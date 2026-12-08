using WW.Content.Scripts;
using WW.Core.Screens;
using WW.Core.Scripts;
using Xunit;

namespace WW.Runner.Tests;

public sealed class GuildQueueTests
{
    [Fact]
    public void TheGuildLexiconExpandsEscapesAndReturnsTheFirstMatchingKeyOnEachPage()
    {
        var lexicon = new Lexicon(["SHIP"u8.ToArray(), "lost ship"u8.ToArray(), "ship"u8.ToArray()], [1, 2, 3]);
        var keys = new List<int>();
        var lines = new List<string>();
        GuildReplyText.Response("~ship~ $N$@$x@~Lost_Ship~ ~missing~@@end\0unused"u8, "Kora", lexicon, lines.Add, keys.Add);
        Assert.Equal(["ship Kora@x", "Lost Ship missing", "", "end"], lines);
        Assert.Equal([0, 1], keys);
        GuildReplyText.Response([], "", lexicon, lines.Add, keys.Add);
        Assert.Equal(4, lines.Count);
    }

    [Fact]
    public void ReenteringABuildingDropsThePreviousVisitsQuestionsAndText()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        town.OpenBuilding(GameStage.TownHall);
        var previous = town.Building!;
        previous.Talk.Notice("previous visit");
        previous.Talk.Replies[0] = new GuildReply(0, 1, 2);
        previous.Leave();
        BuildingTests.Turn(town);
        Assert.Null(town.Building);
        town.OpenBuilding(GameStage.TownHall);
        var current = town.Building!.Talk;
        Assert.NotSame(previous.Talk, current);
        Assert.All(current.Replies, Assert.Null);
        Assert.DoesNotContain(current.Lines, s => s.Contains("previous visit", StringComparison.Ordinal));
    }

    [Fact]
    public void ANoticeWaitsItsTurnInTheQueueAndIsShownAtOnce()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        town.OpenBuilding(GameStage.TownHall);
        var talk = town.Building!.Talk;
        talk.PurgeMessages();
        for (var turn = 0; turn < 4; turn++)
        {
            talk.QueueTurn(0);
        }
        Assert.False(talk.Queued);
        var before = talk.Lines.Count;
        talk.Notice("first");
        talk.Notice("second");
        // a notice is not in the window until the queue's check reaches it
        Assert.Equal(before, talk.Lines.Count);
        talk.QueueTurn(0);
        Assert.Equal([$"{talk.Name}: first"], talk.Lines.Skip(before));
        // it is done at the next check, which starts the one behind it
        talk.QueueTurn(0);
        Assert.Equal([$"{talk.Name}: first", $"{talk.Name}: second"], talk.Lines.Skip(before));
        talk.QueueTurn(0);
        Assert.Equal(before + 2, talk.Lines.Count);
    }

    [Fact]
    public void ANoticeBehindALineOnShowWaitsForItsTime()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        town.OpenBuilding(GameStage.TownHall);
        var talk = town.Building!.Talk;
        talk.PurgeMessages();
        for (var turn = 0; turn < 4; turn++)
        {
            talk.QueueTurn(0);
        }
        // a line of the guildmaster is shown (the town hall's greeting waits for its time), the notice is queued behind it
        talk.Greet(0);
        for (var turn = 0; turn < 100 && talk.Showing is null; turn++)
        {
            talk.Frame(45);
            talk.QueueTurn(45);
        }
        Assert.NotNull(talk.Showing);
        var before = talk.Lines.Count;
        talk.Notice("later");
        talk.QueueTurn(45);
        Assert.DoesNotContain(talk.Lines.Skip(before), l => l.EndsWith("later", StringComparison.Ordinal));
        for (var turn = 0; turn < 2000 && !talk.Lines.Skip(before).Any(l => l.EndsWith("later", StringComparison.Ordinal)); turn++)
        {
            talk.QueueTurn(45);
        }
        Assert.Contains(talk.Lines.Skip(before), l => l.EndsWith("later", StringComparison.Ordinal));
    }

    [Fact]
    public void PurgingAnOpenGuildQuestionReleasesItsMemberAndDropsFollowingLines()
    {
        if (BuildingTests.Open() is not { } town)
        {
            return;
        }
        town.OpenBuilding(GameStage.TownHall);
        var talk = town.Building!.Talk;
        var slots = DialoguePak.Slots(town.Files.Read(DialoguePak.GuildFile), DialoguePak.GuildSlots, DialoguePak.GuildFile);
        var lexicon = LexiconReader.Read(slots[0], DialoguePak.GuildFile);
        Assert.Equal(10, lexicon.Count);
        var strings = DialoguePak.Guildmaster(slots, talk.Number).Strings;
        var line = Enumerable.Range(0, strings.Count).First(i => strings[i].Length > 0 && !strings[i].Contains((byte)'@'));
        talk.PurgeMessages();
        talk.QueueTurn(0);
        talk.Say(line, 23, 2, 0);
        talk.Say(line, 24, 0, 0);
        talk.QueueTurn(0);
        talk.QueueTurn(0);
        Assert.Contains(talk.Replies, r => r?.Resume == 23);
        var count = talk.Lines.Count;
        talk.PurgeMessages();
        Assert.All(talk.Replies, Assert.Null);
        Assert.True(talk.Queued);
        talk.QueueTurn(1);
        Assert.False(talk.Queued);
        Assert.Equal(count, talk.Lines.Count);
    }
}
