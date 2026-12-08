using WW.TestSupport;
using WW.Content.Saves;
using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The shipyard and the town hall, played as a host plays them over the creation tour's roster (four members joined at the inn). The yard makes its
/// stock file on the first visit, its buy screen sells the Underwater Helm once and writes the stock back; the warship is refused without 10,000 gold; the
/// hall's bank deposits the steered member's gold bags into its account and withdraws them as bags again; only the guildmaster's EXIT leaves.
/// </summary>
public sealed class BuildingTests
{
    private const PointerButtons Click = PointerButtons.LeftPressed | PointerButtons.LeftHeld;
    private const uint FrameMs = 45;
    private const short UnderwaterHelm = 213;

    internal static TownGame? Open()
    {
        var game = WalkGameTests.GameFolder();
        var roster = game is null ? null : Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", "creation-tour-20261115", GameArchive.RosterFile));
        if (game is null || roster is null || !File.Exists(roster))
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: the creation tour's roster");
            Console.WriteLine("NOT RUN: the creation tour's roster");
            return null;
        }
        var town = TownGame.Open(new FolderGameFiles(game), File.ReadAllBytes(roster), _ => { }, 1);
        Assert.True(town.HubWithMembers(4));
        town.SpeechOff = true;
        return town;
    }

    internal static ScreenFrame Turn(TownGame town, short x = 0, short y = 0, PointerButtons buttons = PointerButtons.None) => town.Turn(x, y, buttons, FrameMs, []);

    // turns until the guildmaster's lines are said and the input is free
    internal static ScreenFrame Quiet(TownGame town, ScreenFrame frame)
    {
        for (var n = 0; n < 1000 && town.Building is { } b && (b.Talk.Queued || b.Talk.Blocked > 0); n++)
        {
            frame = Turn(town);
        }
        return Turn(town);
    }

    // a click on the frame's element with a command name and argument, then turns until it acts and the talk is quiet
    internal static ScreenFrame Press(TownGame town, ScreenFrame frame, string command, int argument = -1)
    {
        var e = frame.ElementSpan.ToArray().First(e => ScreenCommandNames.Of(frame.Kind, e.Command) == command && (argument < 0 || e.Argument == argument));
        var (x, y) = ((short)((e.Left + e.Right) / 2), (short)((e.Top + e.Bottom) / 2));
        Turn(town, x, y, Click);
        for (var n = 0; n < 14; n++)
        {
            frame = Turn(town, x, y);
        }
        return Quiet(town, frame);
    }

    // the member's gold: its purse (slot 0) holds it all
    internal static void SetGold(Core.Characters.PartyMember member, int gold)
    {
        Assert.Equal(GoldKind, member.Items[0].Id);
        member.Items[0].Charges = gold;
        member.Gold = gold;
    }

    private const short GoldKind = 50;

    internal static List<int> Balls(ScreenFrame frame) =>
        [.. frame.ElementSpan.ToArray().Where(e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Ball").Select(e => e.Argument)];

    [Fact]
    public void TheShipyardSellsItsHelmOnceAndKeepsItsStockFile()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 5000);
        town.OpenBuilding(GameStage.Shipyard);
        var frame = Quiet(town, Turn(town));
        Assert.Equal((int)BuildingScreen.Shipyard, frame.PictureSet);
        Assert.Equal("Buckly", town.Building!.Talk.Name);
        Assert.Equal([0, 1, 2, 3, 4, 5], Balls(frame));
        // the first visit makes the stock file: one Underwater Helm
        Assert.Equal(ShopStockFile.Length, town.ShopFiles.Written[Shipyard.FileName(0)].Length);
        Assert.Equal(UnderwaterHelm, town.Shipyard!.Stock.Ids[0]);

        // the warship is refused under 10,000 gold
        frame = Press(town, frame, "Ball", 1);
        Assert.False(town.Party.HasWarship);
        Assert.Equal(5000, steered.Gold);

        // the buy screen: the helm on its first page, bought once
        frame = Press(town, frame, "Ball", 0);
        Assert.Equal((int)BuildingScreen.YardBuy, frame.PictureSet);
        Assert.Equal([0, 3, 4, 5], Balls(frame));
        frame = Press(town, frame, "Item", 0);
        Assert.Equal(0, town.Shipyard.Stock.Ids[0]);
        Assert.True(steered.Gold < 5000);
        Assert.NotEqual(-1, Inventory.Find(steered, UnderwaterHelm));
        Assert.DoesNotContain(frame.ElementSpan.ToArray(), e => ScreenCommandNames.Of(frame.Kind, e.Command) == "Item");

        // done: the yard again; the exit through the guildmaster writes the stock back
        frame = Press(town, frame, "Ball", 5);
        Assert.Equal((int)BuildingScreen.Shipyard, frame.PictureSet);
        frame = Press(town, frame, "Ball", 5);
        for (var n = 0; n < 2000 && frame.Kind == ScreenKind.Building; n++)
        {
            frame = Turn(town);
        }
        Assert.Equal(ScreenKind.TownHub, frame.Kind);
        var file = new ShopList();
        ShopStockFile.Read(town.ShopFiles.Written[Shipyard.FileName(0)], file, "yard");
        Assert.Equal(0, file.Ids[0]);
    }

    [Fact]
    public void TheShipyardSellsTheWarshipForTenThousandGold()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 12000);
        town.OpenBuilding(GameStage.Shipyard);
        var frame = Quiet(town, Turn(town));
        frame = Press(town, frame, "Ball", 1);
        Assert.True(town.Party.HasWarship);
        Assert.Equal(2000, steered.Gold);
        // a second ship: the ball only sounds
        Press(town, frame, "Ball", 1);
        Assert.Equal(2000, steered.Gold);
    }

    [Fact]
    public void TheBankKeepsTheGoldDepositedAndGivesItBackInBags()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var steered = town.Party.Records[town.Party.Steered]!;
        var gold = steered.Gold;
        Assert.True(gold > 0);
        town.OpenBuilding(GameStage.TownHall);
        var frame = Quiet(town, Turn(town));
        Assert.Equal((int)BuildingScreen.TownHall, frame.PictureSet);
        Assert.Equal([0, 1, 2, 3, 4, 5], Balls(frame));

        frame = Press(town, frame, "Ball", 1);
        Assert.Equal((int)BuildingScreen.Bank, frame.PictureSet);
        Assert.Equal([0, 1, 2, 3, 4], Balls(frame));

        // the deposit: the purse's gold into the account
        frame = Press(town, frame, "Ball", 0);
        Assert.Equal((int)BuildingScreen.Deposit, frame.PictureSet);
        Assert.Equal([0, 2, 3, 4], Balls(frame));
        frame = Press(town, frame, "Item", 0);
        Assert.Equal(gold, steered.HallGold);
        Assert.Equal(0, steered.Gold);

        // back to the bank, then the withdrawal: one bag of the whole account
        frame = Press(town, frame, "Ball", 3);
        Assert.Equal((int)BuildingScreen.Bank, frame.PictureSet);
        frame = Press(town, frame, "Ball", 1);
        Assert.Equal((int)BuildingScreen.Withdraw, frame.PictureSet);
        Assert.Equal([1, 2, 3, 4], Balls(frame));
        Assert.Equal(gold, town.Stock.List[ShopStock.Scratch].Counts[0]);
        frame = Press(town, frame, "Item", 0);
        Assert.Equal(0, steered.HallGold);
        Assert.Equal(gold, steered.Gold);

        // done, leave: the hall again
        frame = Press(town, frame, "Ball", 3);
        frame = Press(town, frame, "Ball", 3);
        Assert.Equal((int)BuildingScreen.TownHall, frame.PictureSet);
    }

    [Fact]
    public void ThePawnShopBuysAndSellsAndItsGuildTakesAMember()
    {
        if (Open() is not { } town)
        {
            return;
        }
        var steered = town.Party.Records[town.Party.Steered]!;
        SetGold(steered, 2000);
        town.OpenBuilding(GameStage.PawnShop);
        var frame = Quiet(town, Turn(town));
        Assert.Equal((int)BuildingScreen.PawnShop, frame.PictureSet);
        Assert.Equal([0, 1, 2, 3, 4, 5], Balls(frame));
        var shop = (GuildShop)town.Building!.Rules;
        Assert.Equal(780, shop.Stock.Ids[0]);
        Assert.Equal(ShopStockFile.Length, town.ShopFiles.Written["D6PAWN00.DAT"].Length);

        // the buy screen: the side dagger (the fifth entry) bought, the stock one less
        const int Entry = 4;
        const short SideDagger = 18;
        frame = Press(town, frame, "Ball", 0);
        Assert.Equal((int)BuildingScreen.PawnTrade, frame.PictureSet);
        Assert.Equal(SideDagger, shop.Stock.Ids[Entry]);
        var count = shop.Stock.Counts[Entry];
        frame = Press(town, frame, "Item", Entry);
        Assert.Equal(count - 1, shop.Stock.Counts[Entry]);
        Assert.NotEqual(-1, Inventory.Find(steered, SideDagger));
        var gold = steered.Gold;
        Assert.True(gold < 2000);
        frame = Press(town, frame, "Ball", 5);

        // the sell screen: the dagger sold back, the stock one more
        frame = Press(town, frame, "Ball", 1);
        Assert.Equal((int)BuildingScreen.PawnTrade, frame.PictureSet);
        var entry = Array.IndexOf(town.Stock.List[ShopStock.Scratch].Ids, SideDagger);
        Assert.True(entry >= 0);
        frame = Press(town, frame, "Item", entry);
        Assert.Equal(-1, Inventory.Find(steered, SideDagger));
        Assert.True(steered.Gold > gold);
        Assert.Equal(count, shop.Stock.Counts[Entry]);
        frame = Press(town, frame, "Ball", 5);

        // the guild: a member of a role the Thieves Guild admits joins for 500 gold and enters its menu (the member kept); another's ball only sounds
        var admitted = steered.ClassCode is 3 or 5 or 8 or 10 or 12;
        gold = steered.Gold;
        frame = Press(town, frame, "Ball", 3);
        Assert.Equal(admitted ? 1 : 0, steered.GuildRanks[Core.Characters.Training.Pawn]);
        Assert.Equal(admitted ? gold - 500 : gold, steered.Gold);
        Assert.Equal((int)(admitted ? BuildingScreen.PawnGuild : BuildingScreen.PawnShop), frame.PictureSet);
    }
}
