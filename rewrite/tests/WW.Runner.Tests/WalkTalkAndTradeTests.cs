using WW.Core.Items;
using WW.Core.PartyMovement;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk on the user's save: the NPCs' talk and trade through the scripts' C#. The lexicon and the NPCs' D6NPC.DAT
/// records are read at the start, and each NPC's stock is rolled (<c>LoadNPCInventory_</c>'s C#). A click greets an NPC (<c>NPCGreet_</c>), a keyword said from
/// the host's list is answered by <c>ProcessNPCTalk_</c>'s C# with the lexicon, the NPC's lines go through its message queue into the dialog window, and
/// "Trade" opens Kerielle's trade, whose buy and sell are <c>NPCBuyItem_</c>'s and <c>NPCSellItem_</c>'s C# over the party's inventory.
/// </summary>
// new: replaces nothing in the original; the walk's check of the talk and the trade
public sealed class WalkTalkAndTradeTests
{
    private const int Traveler = 18, Kerielle = 101, MostGold = 1200;
    private const uint CreatureTag = 0x20000000;

    private static void Frames(WalkGame game, ref uint n, int count)
    {
        for (var i = 0; i < count; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
    }

    // 1,200 units south of an NPC, facing it
    internal static float[] SouthOf(WalkStart start, int npc)
    {
        var at = new WalkGame(start).World.Creatures[npc].Position;
        var z = at.Z - 1200f;
        return [at.X, at.Y + 1000f, z, CreatureMotion.Heading((int)at.X, (int)z, (int)at.X, (int)at.Z)];
    }

    private static void Pick(WalkGame game, ref uint n, int index) => game.Frame(InterfaceClicks.Answer(n++, 33, index));

    /// <summary>The lexicon and the NPC records are read: "Hail" is a keyword; the Traveler (NPC 1) has its purse of 500 and a stock rolled from record 204.</summary>
    [Fact]
    public void TheLexiconAndTheNpcRecordsAreRead()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        Assert.True(start.Game.Lexicon.Count > 100);
        Assert.True(start.Game.Lexicon.Find("hail"u8) >= 0);
        Assert.Equal(new StartingNpcRecord(500, 204, 50, 100, 0), start.Game.NpcRecords[1]);
        var game = new WalkGame(start);
        var traveler = game.World.Creatures[Traveler];
        Assert.Equal(500, traveler.Mind!.Purse);
        Assert.Contains(traveler.NpcStock, k => k > 0);
        var keywords = traveler.Mind.Script.Keywords;
        Assert.Contains("hail", Enumerable.Range(0, keywords.Count).Select(k => System.Text.Encoding.Latin1.GetString(keywords[k]).ToLowerInvariant()));
    }

    /// <summary>
    /// A talk with the Traveler runs through the message queue: the save's script greets the member on reach, each line waits its turn in the dialog window
    /// (one queued at a time, as each SAY waits for its line's end), a question locks the member's reply until it is answered, and when all is said the queue
    /// is empty, no reply is locked and every awaited message id is done.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheTalkRunsThroughTheMessageQueue()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [242021f, 4000f, 73730f, 512f]));
        var npcs = game.World.Npcs;
        uint n = 0;
        var spoken = 0;
        for (var i = 0; i < 1500 && npcs.Replies is null; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
            Assert.True(npcs.Messages.Queue.Count <= 1);
            spoken += npcs.Messages.Speaking ? 1 : 0;
        }
        Assert.True(spoken > 0);
        Assert.Equal(1, npcs.Messages.Replies[start.Game.Steered].Waiting);
        Assert.Equal(NpcChoiceKind.Answers, npcs.Choices().Kind);
        Pick(game, ref n, 0);
        Frames(game, ref n, 900);
        Assert.Equal(0, npcs.Messages.Replies[start.Game.Steered].Waiting);
        Assert.Empty(npcs.Messages.Queue);
        Assert.All(npcs.Messages.Ids, id => Assert.Equal(0, id));
        Assert.Contains("\u0007Traveler: \u0001Sssurprisssse...", npcs.Lines);
        Assert.Empty(npcs.Faults);
    }

    /// <summary>
    /// "Trade" opens Kerielle's trade (her stock as the save left it): the member buys her first offer (its gold and her purse change by the price, the item is
    /// in its pack, the stock entry empties), and once the deal's animation is over sells it back for what she pays, and she keeps it in stock at 125 percent
    /// of that.
    /// </summary>
    [Fact]
    public void KerielleTrades()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, SouthOf(start, Kerielle)));
        var steered = start.Game.Steered;
        uint n = 0;
        Frames(game, ref n, 30);
        WalkAttachmentsAndEffectsTests.Frame(game, ref n, WalkButtons.Use, WalkAttachmentsAndEffectsTests.PickOf(game, CreatureTag | Kerielle));
        Frames(game, ref n, 100);
        WalkNpcTalkTests.SayKeyword(game, ref n, "Trade");
        Frames(game, ref n, 400);
        var npcs = game.World.Npcs;
        // the trade is the shop mode: the steered member's ready mode, with the stock's first entry shown on the parchment
        Assert.Equal(WW.Core.Screens.ModeBalls.ShopMode, game.World.Controls.Modes[steered]);
        var kerielle = game.World.Creatures[Kerielle];
        var entry = Array.FindIndex(kerielle.NpcStock, k => k > 0);
        var item = kerielle.NpcStock[entry];
        var price = kerielle.NpcPrices[entry];
        Assert.Equal(0, npcs.TradeList.ListKind(steered));
        Assert.True(npcs.TradeList.Count > 0);
        var member = npcs.Npc.Record(steered);
        var purse = kerielle.Mind!.Purse;
        Assert.Equal(MostGold, member.Gold);
        // a click on her trades the entry shown (OpBuySellItem_)
        npcs.TradeEntry(steered, Kerielle, 0, npcs.TradeList.Picked);
        Assert.Equal(MostGold - price, member.Gold);
        Assert.Equal(MostGold - price, Inventory.GoldIn(member));
        Assert.Equal(purse + price, kerielle.Mind.Purse);
        Assert.Equal(0, kerielle.NpcStock[entry]);
        var slot = Inventory.Find(member, item);
        Assert.True(slot >= 0);
        // the deal plays the member's giving set as its action 15 (OpBuySellItem_); the next deal waits for the member to be idle again
        Assert.Equal(15, (int)game.World.Creatures[steered].Action);
        for (var i = 0; i < 300 && game.World.Creatures[steered].Action is not (WW.Core.Creatures.CreatureAction.Ready or WW.Core.Creatures.CreatureAction.Walking); i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
        npcs.TradeList.Choose(steered, 1);
        Assert.Contains(slot, Enumerable.Range(0, npcs.TradeList.Count).Select(i => { npcs.TradeList.Choose(steered, 1); return npcs.TradeList.Picked; }).Append(npcs.TradeList.Picked));
        npcs.TradeEntry(steered, Kerielle, 1, slot);
        Assert.Equal(-1, Inventory.Find(member, item));
        Assert.True(member.Gold > MostGold - price);
        Assert.Contains(item, kerielle.NpcStock);
        Assert.Equal(2, npcs.Trades);
    }

    /// <summary>
    /// The trade's parchment stays through a drag of the dialog's skull: the original's drag loop (<c>ScrollDialog_</c>) runs only <c>CheckW95Msg_</c>,
    /// <c>GetMonsterRamping_</c> and <c>D6ProcessSpoke_</c> and draws the window, never the parchment (<c>DrawReadyData_</c>) or the TALK list
    /// (<c>LexiReq_</c>, called by <c>MovementLoop_</c>, <c>InputKeyStr_</c>, <c>DragPC_</c> and <c>ScrollCamUD_</c> only), and no code ends the shop mode (0x23)
    /// by itself: the member's ready mode is still the shop's after the release. The capture that showed the TALK list after a drag (captures 1,
    /// <c>npc.txt</c>) came from a run whose click on "Trade" missed: the trade never opened there (its <c>t001</c> and <c>t002</c> show the TALK list).
    /// </summary>
    // orig: ScrollDialog_ (d6spoke.c); InitShopOption_ (d6spoke.c)
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheTradeStaysThroughADialogDrag()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, SouthOf(start, Kerielle)));
        var steered = start.Game.Steered;
        uint n = 0;
        Frames(game, ref n, 30);
        WalkAttachmentsAndEffectsTests.Frame(game, ref n, WalkButtons.Use, WalkAttachmentsAndEffectsTests.PickOf(game, CreatureTag | Kerielle));
        Frames(game, ref n, 100);
        WalkNpcTalkTests.SayKeyword(game, ref n, "Trade");
        Frames(game, ref n, 400);
        Assert.Equal(WW.Core.Screens.ModeBalls.ShopMode, game.World.Controls.Modes[steered]);
        // the skull taken and pulled up, as the capture's script did (519,431 to 519,280), then let go
        var skull = WW.Core.Screens.ClassicInterface.Skull(game.Interface.Screen.DialogSize, game.Interface.Screen.DialogScroll);
        var (x, y) = ((short)(skull.Left + 1), (short)(skull.Top + 1));
        game.Frame(new FrameInput(n++, 45, 0, 0, 0, -1) with { MouseX = x, MouseY = y, Pointer = PointerButtons.LeftPressed | PointerButtons.LeftHeld });
        Assert.Equal(1, game.Interface.Screen.DialogSize);
        for (var dy = 0; dy < 150; dy += 10)
        {
            game.Frame(new FrameInput(n++, 45, 0, 0, 0, -1) with { MouseX = x, MouseY = (short)(y - dy), Pointer = PointerButtons.LeftHeld });
            Assert.Equal(WW.Core.Screens.ModeBalls.ShopMode, game.World.Controls.Modes[steered]);
        }
        game.Frame(new FrameInput(n++, 45, 0, 0, 0, -1) with { MouseX = x, MouseY = (short)(y - 150), Pointer = PointerButtons.None });
        Frames(game, ref n, 20);
        Assert.Equal(0, game.Interface.Screen.DialogSize);
        Assert.Equal(WW.Core.Screens.ModeBalls.ShopMode, game.World.Controls.Modes[steered]);
        Assert.Equal(0, game.World.Npcs.TradeList.ListKind(steered));
    }

    /// <summary>
    /// A give order reaching Kerielle (<c>ProcMsgGIVEITEM_</c> in single play, then <c>OpGiveItem_</c> and <c>NPCGiveItem_</c>): the member's gold (its first
    /// slot, emptied of its count) goes into her purse; the action lock is released.
    /// </summary>
    [Fact]
    public void AGiveOrderHandsKerielleAnItem()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, SouthOf(start, Kerielle)));
        var steered = start.Game.Steered;
        uint n = 0;
        Frames(game, ref n, 30);
        var member = game.World.Npcs.Npc.Record(steered);
        var slot = Array.FindIndex(member.Items, i => i.Id == Inventory.GoldKind);
        var gold = member.Items[slot].Charges;
        var kerielle = game.World.Creatures[Kerielle];
        var purse = kerielle.Mind!.Purse;
        game.World.Clicks!.Give!(steered, Kerielle, slot);
        Assert.Equal(0, member.Items[slot].Charges);
        Assert.Equal(purse + gold, kerielle.Mind.Purse);
        Assert.Equal(0, game.World.Motion.ActionLock[steered]);
    }

    /// <summary>
    /// A member's own line (<c>NetMsg_PCTALK_</c>: line 0x1F of its talk file, its '$' the creature's name) reaches the dialog window as the member's line,
    /// "name: " in the member's colour.
    /// </summary>
    [Fact]
    public void AMembersOwnLineReachesTheWindow()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, SouthOf(start, Kerielle)));
        var steered = start.Game.Steered;
        Assert.NotEmpty(start.Game.Texts!.TalkPaks);
        uint n = 0;
        Frames(game, ref n, 5);
        game.World.MemberTalk(steered, 0x1F, "Kerielle");
        Frames(game, ref n, 200);
        var name = start.Game.Texts.MemberNames[steered];
        const char MemberColour = (char)10, TextColour = (char)1;
        Assert.Contains(game.World.Messages!.Sent, l => l.StartsWith($"{MemberColour}{name}: {TextColour}", StringComparison.Ordinal) && l.Contains("Kerielle", StringComparison.Ordinal));
    }

    /// <summary>A trade's frames are deterministic: the same start and picks give the same frames' hashes.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheTradeIsDeterministic()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var place = SouthOf(start, Kerielle);
        ulong Run()
        {
            var game = new WalkGame(LevelLoader.Placed(WalkAttachmentsAndEffectsTests.Load()!, place));
            var pick = WalkAttachmentsAndEffectsTests.PickOf(game, CreatureTag | Kerielle);
            ulong combined = 0;
            for (uint n = 0; n < 900; n++)
            {
                // the click, "Trade" (her second keyword), a buy, a sell
                // the keywords are listed in the talk mode (its ball at frame 100), the picks are clicks on the lines (were the answer keys)
                var key = n == 131 ? 2 : n == 540 ? 1 : n == 600 ? 3 : 0;
                var input = key > 0 ? InterfaceClicks.Answer(n, 33, key - 1) : n == 100 ? InterfaceClicks.Ball(n, 33, InterfaceClicks.Talk)
                    : new FrameInput(n, 33, (ushort)(n == 30 ? WalkButtons.Use : WalkButtons.None), 0, 0, n == 30 ? pick : -1);
                combined = combined * 31 + game.Frame(input).StateHash;
            }
            return combined;
        }
        Assert.Equal(Run(), Run());
    }
}
