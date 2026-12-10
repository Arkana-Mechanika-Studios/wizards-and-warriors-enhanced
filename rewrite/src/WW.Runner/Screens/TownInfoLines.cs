using System.Globalization;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Core.Text;

namespace WW.Runner.Screens;

/// <summary>
/// The info bar's lines of a town building's screen, from the original's string table: the line when the pointer is on nothing ("infobar"), and the
/// line of each ball, portrait and list entry under the pointer (its value "Command@left,top.hover"). Read only, after the frame.
/// </summary>
// orig: Deep6Mage_ (townmage.c), Deep6Temple_ (towntmpl.c), Deep6Tavern_ (towntvrn.c), Deep6Smit_ (townsmit.c)
// orig: Deep6BushiDojo_ (towndojo.c), Deep6Pawn_ (townpawn.c), Deep6Yard_ (townyard.c), Deep6Hall_ (townhall.c)
// orig: Deep6Bank_ (townhall.c), Deep6WorkBank_ (townhall.c), Deep6BuySellMage_ (townmage.c)
// their hover branches and default lines (scratch spec): a ball's line by its operation, 8610 on a portrait, 8614 on nothing
internal static class TownInfoLines
{
    // shopstr and the town's strings (D6STRING 8500 and up)
    private const int Selects = 8610, PoolTo = 8611, Review = 8612, HasGold = 8614, NoRoom = 8615, BuyFor = 8616, Rites = 8654, StudyGold = 8649,
        RoleGold = 8650, HelpWho = 8653, Employment = 8627, HallEmployment = 8625, News = 8624, InBank = 8511, NoGoldToDeposit = 8509, BagsToDeposit = 8510,
        Drunk = 8602, Ale = 8603, AskFor = 8626, NoShip = 8628, Ship = 8605, NoDonation = 8593, Donation = 8594, EliteRole = 8645, TrainFor = 8646,
        Quests = 8647, Specials = 8648, BuyOne = 8629, BuySome = 8630, MayNotUse = 8631, MayNotWearA = 8632, MayNotWear = 8633, SellOne = 8634,
        SellSome = 8635, Repaired = 8541, RepairFor = 8542, Identified = 8544, IdentifyFor = 8543, Uncursed = 8660, UncurseFor = 8661, GoldBag = 8537,
        Studying = 8578, NoFurther = 8579, StudyLevel = 8580, Completed = 8581, StudyTrait = 8662;

    // the enchanting and blessing screens' lines: the hover's way (enchant, bless) and its line; the idle lines, none offered then some
    private const int EnchantWay = 8519, BlessWay = 8520, EnchantFor = 8521, NoEnchant = 8522, EnchantGold = 8523, NoBlessing = 8586, BlessGold = 8587;

    // the rites' portrait lines: free; past saving (status above 3); status 3; 1 or 2; else (MorgueRitesText_)
    private const int RiteFree = 8589, RiteLost = 8655, RiteThree = 8590, RiteOneTwo = 8591, RiteOther = 8592, EnchantNames = 9300;

    // the counted lines: none, one, more (SellText_, RepairText_, IdentifyText_, EnchantText_, BlessText_, UncurseText_)
    private const int SellCounts = 8569, RepairCounts = 8572, IdentifyCounts = 8575, EnchantCounts = 8529, BlessCounts = 8599, UncurseCounts = 8657;

    // BuySellText_: the list's line by its mode (buy, sell, repair, identify, enchant, bless), none listed then some
    private const int ListLines = 8553;

    // the guilds' lines by Training's guild number (smith, mage, temple, pawn, dojo): "Is A Level %d", "Induct", "Is Not Allowed" (+0, +2, +3)
    private static ReadOnlySpan<int> GuildLines => [8565, 8525, 8595, 8532, 8500];
    private const int Induct = 2, NotAllowed = 3;

    // the operations of the balls (gShopOpVal)
    private const int Done = 1, BuyBall = 3, SellBall = 4, RepairBall = 5, IdentifyBall = 7, NoticeBall = 8, WithdrawBall = 10, ShipBall = 12, Exit = 20,
        RitesBall = 53, BlessBall = 54, DonateBall = 55, GuildBall = 56, RoleBall = 57, TrainBall = 58, QuestBall = 59, SpecialsBall = 60, EnchantBall = 61,
        DrinkBall = 63, ChatBall = 64, UncurseBall = 73;

    /// <summary>The lines of <paramref name="b"/>'s screen in <paramref name="home"/>'s town.</summary>
    public static Walk.PanelValues Of(TownGame home, TownBuilding b)
    {
        var texts = new Dictionary<string, string>();
        var s = home.Strings;
        var m = b.Steered;
        var screen = b.Rules.Screen;
        var balls = b.Rules.Balls(b);
        var mode = balls.Select(x => ShopListKind.ModeOf(x.Operation)).FirstOrDefault(x => x is not null);
        // the default line only while the loop's bar holds it (empty from the building's first frame until a portrait or ball was pointed at: Tools 2)
        texts[CreationHelp.InfoBar] = b.DefaultLineShown ? Default(home, b, screen, mode, s) : "";
        foreach (var e in b.Layout.Elements)
        {
            var key = $"{(BuildingCommand)e.Command}@{Number(e.Area.Left)},{Number(e.Area.Top)}{CreationHelp.Hover}";
            var line = (BuildingCommand)e.Command switch
            {
                BuildingCommand.Member when e.Argument < b.Party.Count => F(s, Selects, b.Party.Members[e.Argument].NameText),
                BuildingCommand.Ball when balls.FirstOrDefault(x => x.Number == e.Argument) is { } ball => BallLine(home, b, screen, ball.Operation, s),
                // orig: BankItemText_ (townhall.c); the live gold amount in this bank entry
                BuildingCommand.Item when b.Rules is BankWorkScreen bank => F(s, 8504, bank.Items.Counts[e.Argument]),
                BuildingCommand.Item when b.Rules is IItemScreen list && mode is { } shown => ItemLine(home, m, list.Items, e.Argument, shown, s),
                BuildingCommand.Item when b.Rules is EnchantScreen en && e.Argument < en.Offers.Count => EnchantLine(home, m, en, en.Offers[e.Argument], s),
                BuildingCommand.Patient when b.Rules is RitesScreen rites && (uint)e.Argument < (uint)rites.Members.Length => RiteLine(rites, e.Argument, s),
                BuildingCommand.Item when b.Rules is GuildRolesScreen r => RoleLine(r.Training, b.Party.Steered, b.Steered, e.Argument, s),
                BuildingCommand.Item when b.Rules is GuildTrainingScreen t && e.Argument < t.Training.Offers.Count =>
                    TrainLine(t.Training, b.Party.Steered, t.Guild, m, t.Training.Offers[e.Argument], s),
                _ => "",
            };
            if (line.Length > 0)
            {
                texts[key] = line;
            }
            if (e.Command == (int)BuildingCommand.Ball && e.Text.Length > 0)
            {
                texts[key.Replace(CreationHelp.Hover, CreationHelp.Tag, StringComparison.Ordinal)] = e.Text;     // its tag: the original's bopstr text
            }
        }
        var pictures = new Dictionary<string, IReadOnlyList<Walk.PanelPicture>>();
        if (b.Dialog.Active)
        {
            pictures[TownDialogLines.Expanded] = TownDialogLines.Top;
        }
        if (b.Rules is IItemScreen boxed && mode is { } listed && home.OpenTrade is { } trade)
        {
            ItemBoxValues.Add(b, boxed, listed, trade, home.Stock.Slots, s, home.Content.SpellRows, texts, pictures);       // the item box over the view
        }
        return new Walk.PanelValues { Texts = texts, Pictures = pictures };
    }

    // the line when the pointer is on nothing: the steered member's gold in a building's main screen; a list's own line in its sub screens
    private static string Default(TownGame home, TownBuilding b, BuildingScreen screen, ShopMode? mode, StringTable s)
    {
        var m = b.Steered;
        return screen switch
        {
            // orig: WorkBankText_ (townhall.c); mode, presence of displayed bags, name and gold on hand
            BuildingScreen.Deposit or BuildingScreen.Withdraw when b.Rules is BankWorkScreen bank =>
                BankWorkLine(s, m, screen == BuildingScreen.Withdraw, bank.Items.Present().Any()),
            BuildingScreen.MageTraining or BuildingScreen.TempleTraining or BuildingScreen.ArmoryTraining or BuildingScreen.PawnTraining
                or BuildingScreen.DojoTraining => F(s, StudyGold, m.NameText, m.Gold),
            BuildingScreen.MageRoles or BuildingScreen.TempleRoles or BuildingScreen.ArmoryRoles or BuildingScreen.PawnRoles or BuildingScreen.DojoRoles =>
                F(s, RoleGold, m.NameText, m.Gold),
            BuildingScreen.TempleRites => F(s, HelpWho, m.NameText, m.Gold),
            // orig: BuyEnchantText_ (townmage.c), BuyBlessText_ (towntmpl.c); the member's name upper-cased, gShopButtN none or some
            _ when b.Rules is EnchantScreen en => en.Offers.Count == 0
                ? F(s, en.Mode == ShopEnchanting ? NoEnchant : NoBlessing, Upper(m.NameText))
                : F(s, en.Mode == ShopEnchanting ? EnchantGold : BlessGold, Upper(m.NameText), m.Gold),
            _ when b.Rules is IItemScreen list && mode is { } shown && (int)shown <= (int)ShopMode.Bless => ListLine(list.Items, b, (int)shown, s),
            BuildingScreen.MageSpecials or BuildingScreen.TempleSpecials or BuildingScreen.ArmorySpecials or BuildingScreen.PawnSpecials
                or BuildingScreen.DojoSpecials when b.Rules is IItemScreen specials => ListLine(specials.Items, b, 0, s),
            _ => F(s, HasGold, m.NameText, m.Gold),
        };
    }

    private static string BankWorkLine(StringTable s, PartyMember member, bool withdraw, bool any)
    {
        var emptyLine = withdraw ? 8507 : 8505;
        return any ? F(s, emptyLine + 1, Upper(member.NameText), member.Gold) : F(s, emptyLine, Upper(member.NameText));
    }

    // the mode of the enchanting screen (4; the blessing's is 5)
    private const int ShopEnchanting = 4;

    // an enchantment's line: the item's shop name, the enchantment's name, the way (enchanted or blessed) and the price
    // orig: EnchantItemText_ (townmage.c); SmitItemName_ of gEnchantItemSlot and UpperCaseName_, GetEnchantItemPrice_(pc, kind, mode), tshopstr[21]
    private static string EnchantLine(TownGame home, PartyMember m, EnchantScreen en, int enchantment, StringTable s)
    {
        var trade = home.OpenTrade!;
        var item = Upper(ItemNames.InShop(m, en.Slot, home.ItemKinds));
        var price = trade.Enchanting.Price(m, m.Items[en.Slot].Id, en.Slot, enchantment, en.Mode);
        return F(s, EnchantFor, item, s.Text(EnchantNames + enchantment), s.Text(en.Mode == ShopEnchanting ? EnchantWay : BlessWay), price);
    }

    // a rite's portrait line by its price and status
    // orig: MorgueRitesText_ (towntmpl.c); gRitesName upper-cased, gRitesPrice, gRitesStatus
    private static string RiteLine(RitesScreen rites, int slot, StringTable s)
    {
        var name = Upper(rites.Members[slot]?.NameText ?? "");
        var (price, status) = (rites.Prices[slot], rites.States[slot]);
        var id = price == 0 ? RiteFree : status > 3 ? RiteLost : status == 3 ? RiteThree : status is 1 or 2 ? RiteOneTwo : RiteOther;
        return F(s, id, name, price);
    }

    // UpperCaseName_ over a text (each word's first letter raised)
    private static string Upper(string text)
    {
        var bytes = System.Text.Encoding.Latin1.GetBytes(text);
        WW.Core.Scripts.NpcReplyText.UpperCaseName(bytes);
        return System.Text.Encoding.Latin1.GetString(bytes);
    }

    // orig: BuySellText_ (townsmit.c)
    // the list's line by its mode, as many entries shown or none
    private static string ListLine(ShopList items, TownBuilding b, int mode, StringTable s)
    {
        var m = b.Steered;
        var any = items.Present().Any();
        return !any ? (mode == 0 ? s.Text(ListLines) : F(s, ListLines + (2 * mode), m.NameText)) : F(s, ListLines + (2 * mode) + 1, m.NameText, m.Gold);
    }

    // a ball's line by its operation, as the building's hover branch picks it (a return ball's text by the screen)
    // orig: BuyText_, SellText_, RepairText_, IdentifyText_, GuildOptionText_ (townsmit.c)
    // orig: DonateText_, BlessText_, UncurseText_ (towntmpl.c), EnchantText_ (townmage.c); tshopstr by count
    private static string BallLine(TownGame home, TownBuilding b, BuildingScreen screen, int op, StringTable s)
    {
        var m = b.Steered;
        var n = m.NameText;
        var kinds = home.ItemKinds;
        return op switch
        {
            TownBuilding.Review => s.Text(Review),
            TownBuilding.Pool => F(s, PoolTo, n),
            Exit => s.Text(ExitLine(screen)),
            Done => s.Text(ReturnLine(screen)),
            BuyBall when screen is BuildingScreen.Bank or BuildingScreen.Deposit or BuildingScreen.Withdraw => DepositLine(m, s, kinds),
            SellBall when screen is BuildingScreen.Bank or BuildingScreen.Deposit or BuildingScreen.Withdraw => Withdrawal(s, m),
            BuyBall => m.Items.Take(PackSlots).Any(i => i.Id == 0) ? F(s, BuyFor, n) : F(s, NoRoom, n),
            SellBall => Counted(s, SellCounts, n, Listed(l => ShopSelling.PackToList(m, l, new int[ShopList.Entries], kinds))),
            RepairBall => Counted(s, RepairCounts, n, Listed(l => ShopServices.RepairList(m, l, new int[ShopList.Entries], kinds))),
            IdentifyBall => Counted(s, IdentifyCounts, n, Listed(l => ShopServices.IdentifyList(m, l, new int[ShopList.Entries], kinds))),
            UncurseBall => Counted(s, UncurseCounts, n, Listed(l => ShopServices.UncurseList(m, l, new int[ShopList.Entries]))),
            EnchantBall or BlessBall when home.OpenTrade is { } trade => Counted(s, op == EnchantBall ? EnchantCounts : BlessCounts, n,
                Listed(l => ShopServices.EnchantList(m, l, new int[ShopList.Entries], kinds, trade.Enchanting, op == EnchantBall ? EnchantMode : BlessMode))),
            RitesBall => s.Text(Rites),
            DonateBall when home.OpenTrade is { } trade => (m.TrainingsTaken & DonatedMark) != 0 ? F(s, NoDonation, n)
                : F(s, Donation, n, TempleRites.DonationPrice(m, trade.Training(b), b.Party.Steered)),
            GuildBall when home.OpenTrade is { } trade && GuildOf(screen) is var guild and >= 0 => GuildLine(trade.Training(b), b.Party.Steered, m, guild, s),
            RoleBall => F(s, EliteRole, n),
            TrainBall => F(s, TrainFor, n),
            QuestBall => s.Text(screen == BuildingScreen.Shipyard ? Employment : screen == BuildingScreen.TownHall ? HallEmployment : Quests),
            SpecialsBall => s.Text(Specials),
            DrinkBall => Tavern.DrinkPrice(m, home.Tavern?.DrinksServed ?? 0) is var price and > 0 ? F(s, Ale, n, price) : F(s, Drunk, n),
            ChatBall => F(s, AskFor, b.Talk.Name),
            // orig: NoticeText_ (townhall.c); use the current town's hall keeper
            NoticeBall => F(s, News, b.Talk.Name),
            WithdrawBall => Withdrawal(s, m),
            // orig: BuyShipText_ (townyard.c); the line changes as soon as the ship is bought
            ShipBall => b.Party.HasWarship ? s.Text(NoShip) : F(s, Ship, Shipyard.ShipPrice),
            _ => "",
        };
    }

    // orig: WithdrawText_ (townhall.c); the account belongs to the member under review
    private static string Withdrawal(StringTable s, PartyMember m) => F(s, InBank, Upper(m.NameText), m.HallGold);

    // orig: GUILDRoleText_ (towntmpl.c)
    // a role's line by its state: taken, in training, offered (its level and price), short of abilities (each one's shortfall), or another in training
    private static string RoleLine(Training training, int member, PartyMember m, int role, StringTable s)
    {
        const int Roles = 1400, ShortNames = 1200, Taken = 8581, InTraining = 8582, LevelTraining = 8583, Improve = 8584, OnQuest = 8585;
        var state = training.Roles[role];
        var what = s.Text(Roles + role);
        if (role == m.ClassCode || m.RoleLevels[role] > 0 || state == Training.Taken)
        {
            return F(s, Taken, m.NameText, what);
        }
        if (m.RoleMarks[role] < 0 || state == Training.Closed)
        {
            return F(s, InTraining, m.NameText, what);
        }
        if (state == Training.Short)
        {
            var shortfalls = training.Shortfalls[role].Select((v, i) => v > 0 ? $"{s.Text(ShortNames + i)}+{Number(v)}" : "").Where(t => t.Length > 0);
            return F(s, Improve, m.NameText) + string.Join(" ", shortfalls);
        }
        if (state == Training.Unavailable)
        {
            var other = Enumerable.Range(0, training.Roles.Length).FirstOrDefault(r => m.RoleMarks[r] < 0 || training.Roles[r] == Training.Closed);
            return F(s, OnQuest, m.NameText, s.Text(Roles + other));
        }
        // UNCERTAIN: the level shown (the original's esi + edi, not traced) is taken as the role's mark plus one, the mark the price counts
        return state == Training.Offered ? F(s, LevelTraining, what, m.RoleMarks[role] + 1, training.RolePrice(member, role)) : "";
    }

    // the pack's slots (the 56 the shops' lists read)
    private const int PackSlots = 56, EnchantMode = 4, BlessMode = 5;

    // the temple's mark of a donation given (bit 0x80 of the trainings' word, pc +0x27BC)
    private const uint DonatedMark = 0x80;

    // how many entries a list builder makes over a scratch list (the count the counting helpers make of the same items)
    private static int Listed(Action<ShopList> make)
    {
        var list = new ShopList();
        make(list);
        return list.Present().Count();
    }

    // a counted line: none, one, more ("%s Has No ...", "%s Has %d Item ...", "%s Has %d Items ...")
    private static string Counted(StringTable s, int first, string name, int count) =>
        count == 0 ? F(s, first, name) : F(s, first + (count == 1 ? 1 : 2), name, count);

    // orig: DepositText_ (townhall.c)
    // the gold bags in the pack
    private static string DepositLine(PartyMember m, StringTable s, IReadOnlyList<ItemKind> kinds)
    {
        var bags = m.Items.Take(PackSlots).Count(i => i.Id > 0 && i.Id < kinds.Count && kinds[i.Id].Category == ItemKind.Gold && i.Charges > 0);
        return bags == 0 ? F(s, NoGoldToDeposit, m.NameText) : F(s, BagsToDeposit, m.NameText, bags);
    }

    // orig: MageGuildText_ (townmage.c), TempleGuildText_ (towntmpl.c), DojoGuildText_ (towndojo.c)
    // orig: PawnGuildText_ (townpawn.c), SmitGuildText_ (townsmit.c)
    // the member's level in the guild, or the induction and its price, or not allowed
    private static string GuildLine(Training training, int member, PartyMember m, int guild, StringTable s) =>
        m.GuildRanks[guild] > 0 ? F(s, GuildLines[guild], m.NameText, m.GuildRanks[guild])
        : training.MayJoin(member, guild) ? F(s, GuildLines[guild] + Induct, m.NameText, Training.JoinPrice)
        : F(s, GuildLines[guild] + NotAllowed, m.NameText);

    // orig: GUILDTrainText_ (towntmpl.c)
    // an offer's line: trained by this guild this level, at its top, its next level's price; a trait's done or its price
    // C: the test is the guild's bit of pc +0x27BC (1 << guild, the function's third argument); in Fixed every round counts (Training.AlreadyTrained, 8.10)
    private static string TrainLine(Training training, int member, int guild, PartyMember m, TrainingOffer offer, StringTable s)
    {
        const int TopLevel = 17, AbilityNames = 1100, SkillNames = 1800, TraitNames = 2400, AbilityKind = 1, SkillKind = 2;
        if (training.AlreadyTrained(member, guild))
        {
            return F(s, Studying, m.NameText);
        }
        if (offer.Kind == AbilityKind || offer.Kind == SkillKind)
        {
            var (level, what, price) = offer.Kind == AbilityKind
                ? (m.Abilities[offer.Value], s.Text(AbilityNames + offer.Value), training.AbilityPrice(member, offer.Value))
                : (m.BaseSkillLevel(offer.Value), s.Text(SkillNames + offer.Value), training.SkillPrice(member, offer.Value));
            return level > TopLevel ? F(s, NoFurther, m.NameText, what) : F(s, StudyLevel, level + 1, what, price);
        }
        return m.HasTrait((Trait)offer.Value) ? F(s, Completed, m.NameText, s.Text(TraitNames + offer.Value))
            : F(s, StudyTrait, s.Text(TraitNames + offer.Value), training.TraitPrice(offer.Value));
    }

    // orig: ItemText_ (townsmit.c)
    // a list entry's line by the list's mode: its price to buy (or why the member may not use it), to sell, to repair,
    // to identify, to uncurse; a bag of gold its gold
    private static string ItemLine(TownGame home, PartyMember m, ShopList items, int entry, ShopMode mode, StringTable s)
    {
        var kind = items.Ids[entry];
        if (kind <= 0 || kind >= home.ItemKinds.Count || home.OpenTrade is not { } trade)
        {
            return "";
        }
        var k = home.ItemKinds[kind];
        var what = Name(k.Name);
        var slot = mode == ShopMode.Buy ? -1 : home.Stock.Slots[entry];
        var count = (k.Charges.Count * k.Charges.Sides) + k.Charges.Bonus;          // a stack's quantity, as the item box shows it
        if (k.Category == ItemKind.Gold)
        {
            return F(s, GoldBag, count);
        }
        var stacks = (k.Flags & ItemKind.Stacks) != 0;
        return mode switch
        {
            ShopMode.Buy when trade.Equipment.MayUse(m, kind) => stacks ? F(s, BuySome, count, what, trade.Prices.Price(m, kind, slot, PriceFor.Buy))
                : F(s, BuyOne, what, trade.Prices.Price(m, kind, slot, PriceFor.Buy)),
            ShopMode.Buy when k.Category == ItemKind.Armor && k.WeaponKind == WearSubclass => F(s, MayNotWearA, m.NameText, Prefix(what), what),
            ShopMode.Buy when k.Category == ItemKind.Armor => F(s, MayNotWear, m.NameText, what),
            ShopMode.Buy => F(s, MayNotUse, m.NameText, Prefix(what), what),
            ShopMode.Sell => stacks ? F(s, SellSome, count, what, trade.Prices.Price(m, kind, slot, PriceFor.Sale))
                : F(s, SellOne, what, trade.Prices.Price(m, kind, slot, PriceFor.Sale)),
            ShopMode.Repair => RepairLine(m, k, what, slot, trade.Prices.Price(m, kind, slot, PriceFor.Repair), s),
            ShopMode.Identify => (m.Items[slot].Flags & InventoryItem.Identified) != 0 ? F(s, Identified, what)
                : F(s, IdentifyFor, what, trade.Prices.Price(m, kind, slot, PriceFor.Identify)),
            ShopMode.Uncurse => (m.Items[slot].Flags & Cursed) == 0 ? F(s, Uncursed, what) : F(s, UncurseFor, what, items.Pads[entry]),
            _ => what,
        };
    }

    // an armour's subclass that takes the article ("May Not Wear A ...": +0x2E == 5), a pack item's cursed flag
    private const short WearSubclass = 5;
    private const byte Cursed = 2;

    // the repair's line: whole, or its price and how damaged (the share of its most condition, 1 to 99 percent)
    private static string RepairLine(PartyMember m, ItemKind k, string what, int slot, int price, StringTable s)
    {
        var most = (k.Durability.Count * k.Durability.Sides) + k.Durability.Bonus;
        var now = m.Items[slot].Condition;
        return now >= most || most <= 0 ? F(s, Repaired, what, '%') : F(s, RepairFor, what, price, Math.Clamp(100 - (now * 100 / most), 1, 99), '%');
    }

    // orig: PrefixString_ (langutil.c)
    // the article before a name: "An" before a vowel, else "A"
    private static string Prefix(string name) => name.Length > 0 && "AEIOUaeiou".Contains(name[0], StringComparison.Ordinal) ? "An" : "A";

    // the guild a building's main screen holds (Training's number), or -1
    private static int GuildOf(BuildingScreen screen) => screen switch
    {
        BuildingScreen.Armory => Training.Smith,
        BuildingScreen.MagicShop => Training.Mage,
        BuildingScreen.Temple => Training.Temple,
        BuildingScreen.PawnShop => Training.Pawn,
        BuildingScreen.Dojo => Training.Dojo,
        _ => -1,
    };

    // the main screens' exit lines (8613 the magic shop's ... 8623 the shipyard's; the bank's is the town hall's return)
    private static int ExitLine(BuildingScreen screen) => screen switch
    {
        BuildingScreen.MagicShop => 8613,
        BuildingScreen.Armory => 8617,
        BuildingScreen.Temple => 8618,
        BuildingScreen.PawnShop => 8619,
        BuildingScreen.Dojo => 8620,
        BuildingScreen.TownHall => 8621,
        BuildingScreen.Tavern => 8622,
        BuildingScreen.Shipyard => 8623,
        _ => 8641,
    };

    // the sub screens' return lines: to the building's main menu (the dojo's guild menu returns "To Town Hall", as the original's string), to the guild's
    // menu, to the enchant or bless menu
    private static int ReturnLine(BuildingScreen screen) => screen switch
    {
        BuildingScreen.MageList or BuildingScreen.MageGuild => 8637,
        BuildingScreen.TempleList or BuildingScreen.TempleGuild => 8638,
        BuildingScreen.ArmoryList or BuildingScreen.ArmoryGuild => 8636,
        BuildingScreen.PawnTrade or BuildingScreen.PawnGuild => 8639,
        BuildingScreen.DojoTrade => 8640,
        BuildingScreen.DojoGuild or BuildingScreen.Bank or BuildingScreen.Deposit or BuildingScreen.Withdraw => 8641,
        BuildingScreen.YardBuy => 8643,
        BuildingScreen.MageEnchant => 8651,
        BuildingScreen.TempleBless => 8652,
        _ => 8644,
    };

    // an item kind's name, up to its first NUL
    private static string Name(byte[] name) => System.Text.Encoding.Latin1.GetString(name).Split('\0')[0];

    private static string F(StringTable s, int id, params object[] args) => CFormat.Sprintf(s.Text(id), args);

    private static string Number(int n) => n.ToString(CultureInfo.InvariantCulture);
}
