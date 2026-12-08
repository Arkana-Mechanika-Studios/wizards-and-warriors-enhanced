using WW.Content.ExeTables;
using WW.Content.Scripts;
using WW.Content.Text;
using WW.Core.Scripts;
using WW.Core.Text;
using WW.Runner.Assets;

namespace WW.Runner.Screens;

/// <summary>What the town's buildings need of the player's files, read once: the guildmasters' scripts and names, each building's
/// guildmaster by town, the balls' texts and the shipyard's first stock.</summary>
/// <param name="Scripts">The guildmasters' scripts by number (<c>GMDATA.PAK</c>; none where the file is missing).</param>
/// <param name="Names">The guildmasters' names by number (<c>gGMaster</c>, 26 bytes each).</param>
/// <param name="TavernGuildmasters">The tavern's guildmaster of each town (<c>gTavernGM</c>).</param>
/// <param name="TavernBalls">The tavern's balls' texts (<c>bopstr</c> 163 to 167).</param>
// orig: LoadGmPakHead_, GMLoadCode_ (guild.c)
// orig: _gGMaster (guild.c), _gTavernGM (towntvrn.c)
// orig: LoadStrings_ (d6string.c); bopstr[n] is string 8000 + n
// orig: _gYardGM, _gYardInitInv (townyard.c), _gHallGM (townhall.c)
// orig: SetYARDButtons_, SetYARDBUYSELLButtons_
// orig: SetHALLButtons_, SetBANKButtons_, SetWORKBANKButtons_ (townhall.c); the balls' bopstr numbers
// orig: _ACBodyPart (pccreate.c); CalcEnchantItemValue_ (townmage.c) reads it
// orig: _gMageGM, _gMageInitInv (townmage.c), _gSmitGM, _gSmitInitInv (townsmit.c)
// orig: _gTempleGM (towntmpl.c)
// orig: SetMAGEButtons_, SetMAGEGUILDButtons_ (townmage.c), SetSMITButtons_ (townsmit.c)
// orig: SetTEMPLEButtons_ (towntmpl.c)
// orig: _gPawnGM, _gPawnInitInv (townpawn.c), _gDojoGM, _gDojoInitInv (towndojo.c)
// orig: _gGuildItemData
// orig: SetPAWNButtons_, SetPAWNBUYSELLButtons_, SetPAWNGUILDButtons_ (townpawn.c)
// orig: SetGUILDBUYSELLButtons_ (townsmit.c)
// orig: SetDOJOButtons_, SetDOJOBUYSELLButtons_, SetDOJOGUILDButtons_ (towndojo.c)
// orig: SetPAWNGUILDRoleButtons_, SetPAWNGUILDTrainButtons_ (townpawn.c), SetDOJOGUILDRoleButtons_
// orig: SetDOJOGUILDTrainButtons_ (towndojo.c)
public sealed record BuildingContent(IReadOnlyList<DialogueScript> Scripts, IReadOnlyList<string> Names, IReadOnlyList<int> TavernGuildmasters, IReadOnlyList<string> TavernBalls)
{
    private const uint BodyPartShares = 0x5D5040, PawnGuildmaster = 0x5EE9F8, PawnFirstStock = 0x5EEA04, DojoGuildmaster = 0x5EE1EC, DojoFirstStock = 0x5EE1F8, GuildItems = 0x5D9FEC;
    private const int MostGuildItems = 256, GuildItemBytes = 20;
    private const uint GuildmasterNames = 0x5ED43C, TavernGuildmaster = 0x5EE1E0, YardGuildmaster = 0x5EFDCC, YardFirstStock = 0x5EFDD8, HallGuildmaster = 0x5D93C0;
    private const int NameBytes = 26, Towns = 3, BallStrings = 8000, FirstTavernBall = 163, TavernBallCount = 5, StockEntryBytes = 8;

    // the balls' bopstr numbers: the yard's six and its buy screen's four; the hall's six, the bank's five, the deposit's and the withdrawal's four
    private static readonly IReadOnlyList<int> YardBallTexts = [168, 169, 170, 171, 172, 173, 185, 186, 187, 188];
    private static readonly IReadOnlyList<int> HallBallTexts = [43, 44, 45, 46, 47, 48, 39, 40, 41, 42, 47, 35, 37, 38, 47, 36, 37, 38, 47];

    // the pawn shop's and the dojo's: the shop's five, its guild ball's three labels (entered, may join, closed), the trade screen's five
    private static readonly IReadOnlyList<int> PawnBallTexts = [102, 103, 104, 106, 107, 181, 105, 182, 97, 98, 99, 100, 101];
    private static readonly IReadOnlyList<int> DojoBallTexts = [29, 30, 31, 33, 34, 183, 32, 184, 24, 25, 26, 27, 28];

    // each guild's (by its number: the Warriors', the Wizards', the Priests', the Thieves', the Bushi): the menu's seven, the specials' four (one
    // shared function), the role screen's four, the training screen's four
    private static readonly IReadOnlyList<IReadOnlyList<int>> GuildBallTexts =
    [
        [114, 115, 116, 117, 118, 119, 120, 189, 190, 191, 192, 111, 112, 119, 113, 108, 109, 119, 110],
        [59, 60, 61, 62, 63, 64, 65, 189, 190, 191, 192, 56, 57, 119, 58, 53, 54, 119, 55],
        [142, 143, 144, 145, 146, 147, 148, 189, 190, 191, 192, 139, 140, 119, 141, 136, 137, 119, 138],
        [90, 91, 92, 93, 94, 95, 96, 189, 190, 191, 192, 87, 88, 119, 89, 84, 85, 119, 86],
        [17, 18, 19, 20, 21, 22, 23, 189, 190, 191, 192, 14, 15, 119, 16, 11, 12, 119, 13],
    ];

    // the magic shop's, the armory's and the temple's eight balls (ball 5 the guild's label when entered), then the guild's labels when it may
    // join and when closed; their list screens' four mode balls (-1 none), review, pool and DONE; the enchantment screens' four; the rites' four
    private static readonly IReadOnlyList<int> MageBallTexts = [76, 77, 78, 79, 80, 175, 82, 83, 81, 176];
    private static readonly IReadOnlyList<int> MageListTexts = [69, 70, 71, 72, 73, 74, 75];
    private static readonly IReadOnlyList<int> MageEnchantTexts = [66, 67, 74, 68];
    private static readonly IReadOnlyList<int> SmitBallTexts = [128, 129, 130, 131, 132, 177, 134, 135, 133, 178];
    private static readonly IReadOnlyList<int> SmitListTexts = [121, 122, 123, 124, 125, 126, 127];
    private static readonly IReadOnlyList<int> TempleBallTexts = [156, 157, 158, 217, 159, 179, 161, 162, 160, 180];
    private static readonly IReadOnlyList<int> TempleListTexts = [-1, 152, -1, 217, 153, 154, 155];
    private static readonly IReadOnlyList<int> TempleBlessTexts = [149, 150, 154, 151];
    private static readonly IReadOnlyList<int> RitesTexts = [204, 205, 206, 207];
    // tshopstr (8500 + n): the naming's titles (the magic shop's 24, the temple's 88) and the rites' lines 171 to 176; abilstr (1100 + n)
    private const int ShopStrings = 8500, MageNameTitle = 24, TempleNameTitle = 88, FirstRiteLine = 171, RiteLines = 6, AbilityStrings = 1100, AbilityCount = 8;
    private const uint MageGuildmaster = 0x5ED9C4, MageFirstStock = 0x5ED9D8, SmitGuildmaster = 0x5D97E0, SmitFirstStock = 0x5D97EC, TempleGuildmaster = 0x5ED00C;

    /// <summary>Each guild's balls' texts by its number (<see cref="Core.Screens.GuildKind.Texts"/>).</summary>
    public IReadOnlyList<IReadOnlyList<string>> GuildBalls { get; init; } = [];

    /// <summary>The magic shop's guildmaster of each town (<c>gMageGM</c>).</summary>
    public IReadOnlyList<int> MageGuildmasters { get; init; } = [];

    /// <summary>The armory's guildmaster of each town (<c>gSmitGM</c>).</summary>
    public IReadOnlyList<int> SmitGuildmasters { get; init; } = [];

    /// <summary>The temple's guildmaster of each town (<c>gTempleGM</c>).</summary>
    public IReadOnlyList<int> TempleGuildmasters { get; init; } = [];

    /// <summary>The magic shop's first stock (<c>gMageInitInv</c>).</summary>
    public IReadOnlyList<(short Kind, int Count)> MageStock { get; init; } = [];

    /// <summary>The armory's first stock (<c>gSmitInitInv</c>).</summary>
    public IReadOnlyList<(short Kind, int Count)> SmitStock { get; init; } = [];

    /// <summary>The magic shop's balls' texts: its main screen's ten, its list screen's seven, its enchantment screen's four.</summary>
    public (IReadOnlyList<string> Main, IReadOnlyList<string> List, IReadOnlyList<string> Enchant) MageBalls { get; init; }

    /// <summary>The armory's balls' texts: its main screen's ten, its list screen's seven.</summary>
    public (IReadOnlyList<string> Main, IReadOnlyList<string> List) SmitBalls { get; init; }

    /// <summary>The temple's balls' texts: its main screen's ten, its list screen's seven, its blessing screen's four, its rites' four.</summary>
    public (IReadOnlyList<string> Main, IReadOnlyList<string> List, IReadOnlyList<string> Bless, IReadOnlyList<string> Rites) TempleBalls { get; init; }

    /// <summary>The naming's titles (the magic shop's, the temple's), the rites' six lines, the eight abilities' names.</summary>
    public (string MageTitle, string TempleTitle, IReadOnlyList<string> RiteLines, IReadOnlyList<string> Abilities) ShopLines { get; init; }

    /// <summary>The pawn shop's guildmaster of each town (<c>gPawnGM</c>).</summary>
    public IReadOnlyList<int> PawnGuildmasters { get; init; } = [];

    /// <summary>The dojo's guildmaster of each town (<c>gDojoGM</c>).</summary>
    public IReadOnlyList<int> DojoGuildmasters { get; init; } = [];

    /// <summary>The pawn shop's balls' texts (<see cref="Core.Screens.GuildShopKind.Texts"/>).</summary>
    public IReadOnlyList<string> PawnBalls { get; init; } = [];

    /// <summary>The dojo's balls' texts.</summary>
    public IReadOnlyList<string> DojoBalls { get; init; } = [];

    /// <summary>The pawn shop's first stock.</summary>
    public IReadOnlyList<(short Kind, int Count)> PawnStock { get; init; } = [];

    /// <summary>The dojo's first stock.</summary>
    public IReadOnlyList<(short Kind, int Count)> DojoStock { get; init; } = [];

    /// <summary>The guilds' special items (<c>_gGuildItemData</c>), up to the first without a kind.</summary>
    public IReadOnlyList<Core.Screens.GuildSpecial> GuildSpecials { get; init; } = [];

    /// <summary>An armour's share by body part (<c>_ACBodyPart</c>, words), for the worth of its resistances.</summary>
    public IReadOnlyList<short> ArmourShares { get; init; } = [];

    /// <summary>The shipyard's guildmaster of each town (<c>gYardGM</c>).</summary>
    public IReadOnlyList<int> YardGuildmasters { get; init; } = [];

    /// <summary>The town hall's guildmaster of each town (<c>gHallGM</c>).</summary>
    public IReadOnlyList<int> HallGuildmasters { get; init; } = [];

    /// <summary>The shipyard's balls' texts: its six, then its buy screen's four.</summary>
    public IReadOnlyList<string> YardBalls { get; init; } = [];

    /// <summary>The town hall's balls' texts: its six, the bank's five, the deposit's four, the withdrawal's four.</summary>
    public IReadOnlyList<string> HallBalls { get; init; } = [];

    /// <summary>The shipyard's first stock (<c>gYardInitInv</c>): kinds and counts, up to the first entry without a kind.</summary>
    public IReadOnlyList<(short Kind, int Count)> YardStock { get; init; } = [];

    /// <summary>The guildmaster keyword table.</summary>
    public Lexicon Keywords { get; init; } = Lexicon.Empty;

    /// <summary>Reads the buildings' content.</summary>
    public static BuildingContent Load(IGameFiles files, ExeImage exe, StringTable strings)
    {
        IReadOnlyList<DialogueScript> scripts = [];
        var keywords = Lexicon.Empty;
        if (files.Exists(DialoguePak.GuildFile))
        {
            var slots = DialoguePak.Slots(files.Read(DialoguePak.GuildFile), DialoguePak.GuildSlots, DialoguePak.GuildFile);
            keywords = LexiconReader.Read(slots[0], DialoguePak.GuildFile);
            scripts = [.. Enumerable.Range(0, DialoguePak.Guildmasters).Select(n => DialoguePak.Guildmaster(slots, n))];
        }
        var names = exe.ReaderAt(GuildmasterNames, NameBytes * DialoguePak.Guildmasters);
        var nameList = Enumerable.Range(0, DialoguePak.Guildmasters).Select(_ => System.Text.Encoding.Latin1.GetString(names.ReadBytes(NameBytes)).Split('\0')[0]).ToList();
        IReadOnlyList<int> PerTown(uint at)
        {
            var reader = exe.ReaderAt(at, sizeof(int) * Towns);
            return [.. Enumerable.Range(0, Towns).Select(_ => reader.ReadInt32())];
        }
        string Ball(int n) => n < 0 ? "" : strings.Text(BallStrings + n);
        IReadOnlyList<string> Balls(IReadOnlyList<int> numbers) => [.. numbers.Select(Ball)];
        string Shop(int n) => strings.Text(ShopStrings + n);
        return new BuildingContent(scripts, nameList, PerTown(TavernGuildmaster), [.. Enumerable.Range(FirstTavernBall, TavernBallCount).Select(Ball)])
        {
            Keywords = keywords,
            YardGuildmasters = PerTown(YardGuildmaster),
            HallGuildmasters = PerTown(HallGuildmaster),
            YardBalls = [.. YardBallTexts.Select(Ball)],
            HallBalls = [.. HallBallTexts.Select(Ball)],
            YardStock = FirstStock(exe, YardFirstStock),
            PawnGuildmasters = PerTown(PawnGuildmaster),
            DojoGuildmasters = PerTown(DojoGuildmaster),
            PawnBalls = [.. PawnBallTexts.Select(Ball)],
            DojoBalls = [.. DojoBallTexts.Select(Ball)],
            PawnStock = FirstStock(exe, PawnFirstStock),
            DojoStock = FirstStock(exe, DojoFirstStock),
            GuildSpecials = Specials(exe),
            ArmourShares = Words(exe, BodyPartShares, Core.Items.ItemEnchants.BodyParts),
            GuildBalls = [.. GuildBallTexts.Select(Balls)],
            MageGuildmasters = PerTown(MageGuildmaster),
            SmitGuildmasters = PerTown(SmitGuildmaster),
            TempleGuildmasters = PerTown(TempleGuildmaster),
            MageStock = FirstStock(exe, MageFirstStock),
            SmitStock = FirstStock(exe, SmitFirstStock),
            MageBalls = (Balls(MageBallTexts), Balls(MageListTexts), Balls(MageEnchantTexts)),
            SmitBalls = (Balls(SmitBallTexts), Balls(SmitListTexts)),
            TempleBalls = (Balls(TempleBallTexts), Balls(TempleListTexts), Balls(TempleBlessTexts), Balls(RitesTexts)),
            ShopLines = (Shop(MageNameTitle), Shop(TempleNameTitle), [.. Enumerable.Range(FirstRiteLine, RiteLines).Select(Shop)],
                [.. Enumerable.Range(AbilityStrings, AbilityCount).Select(strings.Text)]),
        };
    }

    // words of the EXE's data
    private static List<short> Words(ExeImage exe, uint at, int count)
    {
        var reader = exe.ReaderAt(at, sizeof(short) * count);
        return [.. Enumerable.Range(0, count).Select(_ => reader.ReadInt16())];
    }

    // the guilds' specials: 5 dwords each {item, guild, town, rank (never read), bit}, ended by item 0
    private static List<Core.Screens.GuildSpecial> Specials(ExeImage exe)
    {
        var reader = exe.ReaderAt(GuildItems, GuildItemBytes * MostGuildItems);
        var list = new List<Core.Screens.GuildSpecial>();
        for (var e = 0; e < MostGuildItems; e++)
        {
            var (item, guild, town, _, bit) = (reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32());
            if (item == 0)
            {
                break;
            }
            list.Add(new((short)item, guild, town, bit));
        }
        return list;
    }

    // a first stock (gYardInitInv, gPawnInitInv, gDojoInitInv): entries {i16 kind, i16 pad, i32 count} up to the first without a kind (the Create functions
    // stop there)
    private static List<(short Kind, int Count)> FirstStock(ExeImage exe, uint at)
    {
        var reader = exe.ReaderAt(at, StockEntryBytes * Core.Items.ShopList.Entries);
        var stock = new List<(short, int)>();
        for (var e = 0; e < Core.Items.ShopList.Entries; e++)
        {
            var kind = reader.ReadInt16();
            reader.ReadInt16();
            var count = reader.ReadInt32();
            if (kind <= 0)
            {
                break;
            }
            stock.Add((kind, count));
        }
        return stock;
    }
}
