namespace WW.Core.Screens;

/// <summary>
/// The original's places of a town building's screens: the party panel on the right, the item list's strip and arrows under the view (the buy and bank
/// screens), the screen's balls on the left panel (each at its place, the size of its picture), the step buttons, the dialog's skull, and the guildmaster's
/// answers under the dialog, each as wide as its text. The fields come out in the order the buildings' <c>XReq_</c> registers them.
/// </summary>
// orig: TavernReq_, SetTAVERNButtons_ (towntvrn.c)
// orig: LPCStatusUpdate_ (d6pc.c), SetPCNEXTButtons_, SetDialogSkull_ (d6spoke.c)
// orig: GMReplyReq_, GMSetReplyButts_ (guild.c); the answers at (11, 348 + 9 n), cut to 80 pixels in font 8
// orig: YardReq_, SetYARDButtons_, BuySellYardReq_, SetYARDBUYSELLButtons_ (townyard.c)
// orig: HallReq_, SetHALLButtons_, BankReq_, SetBANKButtons_, WorkBankReq_
// orig: SetWORKBANKButtons_
// orig: NewITEMREQ_, MakeARROWButt_ (townsmit.c)
// the items at (156 + 70 i, 307), 48 by 43; the arrows at (116, 315) and (496, 315), 28 by 28
// orig: NewROLEREQ_, NewTRAINREQ_, NewENCHANTREQ_ (townsmit.c)
// the roles, the offers and the enchantments at the items' places
// orig: SetSMITButtons_ (townsmit.c), SetMAGEButtons_ (townmage.c), SetTEMPLEButtons_ (towntmpl.c); the eight places
// orig: TEMPLEMorgueReq_, MakePCButt_ (towntmpl.c); the rites' portraits at (115 + 69 (n % 6), 260 - 85 (n / 6)), 59 by 65
// tests: TavernTests, BuildingTests, the tours' replay (every field table)
public sealed class ClassicBuildingLayout(Text.FontMetrics panelFont) : IBuildingLayout
{
    private const int MostAnswers = 8, AnswerCut = 80, SkullSize = 0, SkullScroll = 0;
    private const int ItemLeft = 156, ItemStep = 70, ItemTop = 307, ItemWidth = 48, ItemHeight = 43, LeftArrowX = 116, RightArrowX = 496, ArrowY = 315;
    private static readonly ScreenSize Large = new(41, 40), Small = new(29, 29), Arrow = new(28, 28);
    // the rites' portraits: gPicButt (59 by 65), six to a row
    private const int PortraitLeft = 115, PortraitTop = 260, PortraitRow = 6, PortraitGapX = 10, PortraitGapY = 20;
    private static readonly ScreenSize Portrait = new(59, 65);

    // the balls' places by screen and ball: the large balls (41 by 40: ICBEER, ICCHAT, ICLBUY, ICWARSH, ICNEWS, ICBANK, ICDEPOS, ICWITHD) at the top, the small
    // ones (29 by 29) under them
    private static readonly IReadOnlyDictionary<BuildingScreen, IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)>> Places =
        new Dictionary<BuildingScreen, IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)>>
        {
            // SetTAVERNButtons_: ale, chat, review, pool, exit
            [BuildingScreen.Tavern] = Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 67, 252, Small), (3, 35, 286, Small), (4, 67, 286, Small)),
            // SetYARDButtons_ and SetHALLButtons_: buy or news, ship or bank, employment, review, pool, exit
            [BuildingScreen.Shipyard] = Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 3, 252, Small), (3, 67, 252, Small), (4, 35, 286, Small), (5, 67, 286, Small)),
            [BuildingScreen.TownHall] = Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 3, 252, Small), (3, 67, 252, Small), (4, 35, 286, Small), (5, 67, 286, Small)),
            // SetYARDBUYSELLButtons_: buy, review, pool, done
            [BuildingScreen.YardBuy] = Table((0, 7, 208, Large), (3, 67, 252, Small), (4, 35, 286, Small), (5, 67, 286, Small)),
            // SetBANKButtons_ and SetWORKBANKButtons_: deposit, withdraw, review, leave or done, pool
            [BuildingScreen.Bank] = Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 67, 252, Small), (3, 67, 286, Small), (4, 35, 286, Small)),
            [BuildingScreen.Deposit] = Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 67, 252, Small), (3, 67, 286, Small), (4, 35, 286, Small)),
            [BuildingScreen.Withdraw] = Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 67, 252, Small), (3, 67, 286, Small), (4, 35, 286, Small)),
            // SetPAWNButtons_ and SetDOJOButtons_: buy, sell, review, the guild, pool, exit
            [BuildingScreen.PawnShop] = Shop,
            [BuildingScreen.Dojo] = Shop,
            // SetPAWNBUYSELLButtons_, SetDOJOBUYSELLButtons_: buy or sell, review, pool, done
            [BuildingScreen.PawnTrade] = Trade,
            [BuildingScreen.DojoTrade] = Trade,
            // SetPAWNGUILDButtons_, SetDOJOGUILDButtons_: roles, training, quests, specials, review, pool, done
            [BuildingScreen.PawnGuild] = GuildMenu,
            [BuildingScreen.DojoGuild] = GuildMenu,
            // SetGUILDBUYSELLButtons_: buy, review, pool, done
            [BuildingScreen.PawnSpecials] = GuildSpecials,
            [BuildingScreen.DojoSpecials] = GuildSpecials,
            // SetPAWNGUILDRoleButtons_, SetDOJOGUILDRoleButtons_: the role ascension, review, pool, done (the specials' places)
            [BuildingScreen.PawnRoles] = Specials,
            [BuildingScreen.DojoRoles] = Specials,
            // SetPAWNGUILDTrainButtons_, SetDOJOGUILDTrainButtons_: the training, review, pool, done (the guild menu's places)
            [BuildingScreen.PawnTraining] = GuildMenu,
            [BuildingScreen.DojoTraining] = GuildMenu,
            // SetSMITButtons_, SetMAGEButtons_, SetTEMPLEButtons_ and their list, enchantment and rites screens: eight places
            [BuildingScreen.Armory] = Eight,
            [BuildingScreen.MagicShop] = Eight,
            [BuildingScreen.Temple] = Eight,
            [BuildingScreen.ArmoryList] = Eight,
            [BuildingScreen.MageList] = Eight,
            [BuildingScreen.MageEnchant] = Eight,
            [BuildingScreen.TempleList] = Eight,
            [BuildingScreen.TempleBless] = Eight,
            [BuildingScreen.TempleRites] = Eight,
            // the Warriors', Wizards' and Priests' guilds: as the Thieves'
            [BuildingScreen.ArmoryGuild] = GuildMenu,
            [BuildingScreen.MageGuild] = GuildMenu,
            [BuildingScreen.TempleGuild] = GuildMenu,
            [BuildingScreen.ArmorySpecials] = GuildSpecials,
            [BuildingScreen.MageSpecials] = GuildSpecials,
            [BuildingScreen.TempleSpecials] = GuildSpecials,
            [BuildingScreen.ArmoryRoles] = Specials,
            [BuildingScreen.MageRoles] = Specials,
            [BuildingScreen.TempleRoles] = Specials,
            [BuildingScreen.ArmoryTraining] = GuildMenu,
            [BuildingScreen.MageTraining] = GuildMenu,
            [BuildingScreen.TempleTraining] = GuildMenu,
        };

    // the eight places of the magic shop's, the armory's and the temple's screens: two large balls at the top, then three and three small ones
    private static IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)> Eight =>
        Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 3, 252, Small), (3, 35, 252, Small), (4, 67, 252, Small), (5, 3, 286, Small), (6, 35, 286, Small),
            (7, 67, 286, Small));

    private static IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)> Shop =>
        Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 67, 252, Small), (3, 3, 286, Small), (4, 35, 286, Small), (5, 67, 286, Small));

    private static IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)> Trade =>
        Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 67, 252, Small), (4, 35, 286, Small), (5, 67, 286, Small));

    private static IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)> GuildMenu =>
        Table((0, 7, 208, Large), (1, 52, 208, Large), (2, 3, 252, Small), (3, 35, 252, Small), (4, 67, 252, Small), (5, 35, 286, Small), (6, 67, 286, Small));

    private static IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)> Specials =>
        Table((0, 7, 208, Large), (4, 67, 252, Small), (5, 35, 286, Small), (6, 67, 286, Small));

    // SetGUILDBUYSELLButtons_: the buy ball (picture 7) at the first place, then the review, the pool, DONE
    private static IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)> GuildSpecials =>
        Table((7, 7, 208, Large), (4, 67, 252, Small), (5, 35, 286, Small), (6, 67, 286, Small));

    private static IReadOnlyDictionary<int, (int X, int Y, ScreenSize Size)> Table(params (int Ball, int X, int Y, ScreenSize Size)[] balls) =>
        balls.ToDictionary(b => b.Ball, b => (b.X, b.Y, b.Size));

    /// <inheritdoc/>
    public ScreenArea DialogWindow => ClassicInterface.DialogWindow;

    /// <inheritdoc/>
    // orig: SmitReq_, BuySellSmitReq_, BuySellGuildReq_ (townsmit.c); the fields in their order
    // orig: TempleReq_, BuySellTempleReq_, TEMPLEBLESSITEMReq_ (towntmpl.c); the same, the balls by the screen's table
    // orig: MageReq_, BuySellMageReq_ (townmage.c), DojoReq_ (towndojo.c); the same
    // orig: PawnReq_ (townpawn.c); the host's own pawn floor, party controls and keeper reply fields
    // orig: UpdateShopBallButton_, UpdateShopBalls_ (shopball.c); the host's own ball layout and picture selection
    // orig: RefreshShopBalls_, EraseShopBalls_ (shopball.c); the host's own current set of building controls
    public ScreenLayout Build(BuildingScreen screen, int partyCount, IReadOnlyList<BuildingBall> balls, IReadOnlyList<int>? items, IReadOnlyList<string> answers,
        IReadOnlyList<int>? portraits = null)
    {
        var e = new List<ScreenElement>();
        for (var place = 0; place < partyCount; place++)
        {
            e.Add(new((int)BuildingCommand.DragMember, place, ClassicInterface.NameBar(place), ScreenElementKind.NameBar));
        }
        for (var place = 0; place < partyCount; place++)
        {
            e.Add(new((int)BuildingCommand.Member, place, ClassicInterface.Portrait(place), ScreenElementKind.Portrait));
        }
        if (items is not null)
        {
            for (var shown = 0; shown < items.Count; shown++)
            {
                var x = ItemLeft + (ItemStep * shown);
                e.Add(new((int)BuildingCommand.Item, items[shown], new ScreenArea(x, ItemTop, x + ItemWidth, ItemTop + ItemHeight), ScreenElementKind.Button));
            }
            e.Add(new((int)BuildingCommand.Arrow, 0, ScreenArea.OfPicture(LeftArrowX, ArrowY, Arrow), ScreenElementKind.Button, "<"));
            e.Add(new((int)BuildingCommand.Arrow, 1, ScreenArea.OfPicture(RightArrowX, ArrowY, Arrow), ScreenElementKind.Button, ">"));
        }
        if (portraits is not null)
        {
            // TEMPLEMorgueReq_: six to a row from (115, 260), each row up by the picture's height and 20
            for (var shown = 0; shown < portraits.Count; shown++)
            {
                var (x, y) = (PortraitLeft + ((shown % PortraitRow) * (Portrait.Width + PortraitGapX)), PortraitTop - ((shown / PortraitRow) * (Portrait.Height + PortraitGapY)));
                e.Add(new((int)BuildingCommand.Patient, portraits[shown], ScreenArea.OfPicture(x, y, Portrait), ScreenElementKind.Button));
            }
        }
        var places = Places[screen];
        foreach (var ball in balls)
        {
            var (x, y, size) = places[ball.Number];
            e.Add(new((int)BuildingCommand.Ball, ball.Number, ScreenArea.OfPicture(x, y, size), ScreenElementKind.Button, ball.Text));
        }
        for (var button = 0; button < 2; button++)
        {
            e.Add(new((int)BuildingCommand.StepMember, button, ClassicInterface.Step(button), ScreenElementKind.Button, button == 0 ? "<" : ">"));
        }
        e.Add(new((int)BuildingCommand.DialogSkull, 0, ClassicInterface.Skull(SkullSize, SkullScroll), ScreenElementKind.Button));
        for (var line = 0; line < answers.Count && line < MostAnswers; line++)
        {
            var text = answers[line];
            text = text[..panelFont.StrMax(text, 0, AnswerCut)];
            var width = panelFont.StrWidth(text);
            e.Add(new((int)BuildingCommand.Answer, line, ClassicInterface.Answer(line, width), ScreenElementKind.Text, text));
        }
        return new ScreenLayout(e);
    }
}
