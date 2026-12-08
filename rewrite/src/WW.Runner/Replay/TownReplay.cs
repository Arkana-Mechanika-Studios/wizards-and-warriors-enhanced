using System.Globalization;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Replay;

/// <summary>The town tour's replay: each screen's turns held and compared, by part; the seams counted; the roster at the end.</summary>
/// <param name="Screens">Each screen family's parts.</param>
/// <param name="Reseeded">Turns whose generator was set to the line's seed (the seam).</param>
/// <param name="HubSkipped">Hub turns between the screens, not played (the hub's replay holds them).</param>
/// <param name="Roster">The product's roster at the end.</param>
/// <param name="Asked">What the town asked for that is not ported.</param>
// new: the replay's result, no original counterpart
public sealed record TownReplayResult(IReadOnlyList<InnReplayPart> Screens, int Reseeded, int HubSkipped, RosterFile Roster, IReadOnlyList<string> Asked);

/// <summary>
/// A town visit played over the original's screen trace through the product's town (<see cref="TownGame"/>): from the inn's first line, each line
/// of the inn (hook 20), the member's sheet (hooks 3 to 7), the requests (9, 10, 12 with the keys of 14) and the tavern (21) is a turn of the screen the
/// product has open, fed the cursor and buttons the original's turn read; where the product's screen reads its input, its field table and state are compared
/// with the line's. The hub's turns between (hook 2) are not played: the hub's click on the tavern is the seam that opens it.
/// </summary>
// new: the town's replay, after InnReplay
public sealed class TownReplay
{
    private const int InnHook = 20, TavernHook = 21, YardHook = 22, YardBuyHook = 23, HallHook = 24, BankHook = 25, BankWorkHook = 26, HubHook = 2, KeyHook = 14, FirstBookHook = 3, LastBookHook = 7, Question = 9, Warning = 10, TextHook = 12;
    // the armory's loops (27 to 31), the magic shop's (32 to 37), the temple's (38 to 44), the guilds' specials (45)
    private const int ArmoryHook = 27, LastArmoryHook = 31, MageHook = 32, LastMageHook = 37, TempleHook = 38, LastTempleHook = 44, SpecialsHook = 45;
    // the pawn shop's loops (46 to 50) and the dojo's (51 to 55)
    private const int PawnHook = 46, LastPawnHook = 50, DojoHook = 51, LastDojoHook = 55;
    // the journal book's loop (56) and the map book's (57), the sheet's books as 3 to 7
    private const int JournalHook = 56, MapHook = 57;
    private string _family = "";
    private readonly IReadOnlyList<RecordedScreenTurn> _turns;
    private readonly TownGame _town;
    private readonly Dictionary<string, InnReplay.Comparison> _screens = [];
    private RecordedScreenTurn? _line;
    private int _reseeded, _hubSkipped;
    private const int GuideTurnsAtMost = 20_000;
    private const uint GuideTurnMs = 45;
    private object? _hooked;

    private Action<RecordedScreenTurn>? _played;

    private TownReplay(IReadOnlyList<RecordedScreenTurn> turns, TownGame town)
    {
        _turns = turns;
        _town = town;
    }

    /// <summary>
    /// The tour from its first inn line over a town whose roster is the run's at the start (the new game's: every member at the inn); <paramref name="played"/> is
    /// told each turn the product played, after it (the sound comparison takes the town's cues there).
    /// </summary>
    public static TownReplayResult Run(IReadOnlyList<RecordedScreenTurn> turns, TownGame town, Action<RecordedScreenTurn>? played = null)
    {
        var first = turns.ToList().FindIndex(t => t.Hook == InnHook);
        town.SpeechOff = town.OriginalLimits = true;
        RosterRules.ResetToInn(town.Roster);
        town.AdventureArchived = turns[first].Request("recall") == "1";
        town.OpenHub(0);
        town.OpenInn();
        var replay = new TownReplay(turns, town) { _played = played };
        town.Random.Reseed(Seed(turns[first]));
        replay.Play(first);
        return new TownReplayResult([.. replay._screens.Select(s => s.Value.Result(s.Key))], replay._reseeded, replay._hubSkipped, town.Roster, town.Asked);
    }

    /// <summary>
    /// A tour of a town the party entered from the world (the town already open at its hub, its party come back through the gate), or of a new party's
    /// town after the inn (the guide's scene open over the hub: played to its end first): from the first hub line, as <see cref="Run"/> from the inn's; the
    /// generator set to that line's seed.
    /// </summary>
    public static TownReplayResult RunFromHub(IReadOnlyList<RecordedScreenTurn> turns, TownGame town)
    {
        var first = turns.ToList().FindIndex(t => t.Hook == HubHook);
        town.SpeechOff = town.OriginalLimits = true;
        var replay = new TownReplay(turns, town);
        town.Random.Reseed(Seed(turns[first]));
        // RECORDED SEAM "the guide's scene": a new party's first exit from the inn shows the guide over the hub (Deep6GarethTown_'s loop, which has no
        // line in the screen trace): its turns are played to its end, without input, as the original's run left it to its end, before the hub's lines
        for (var n = 0; town.Guide is not null && n < GuideTurnsAtMost; n++)
        {
            town.Turn(0, 0, PointerButtons.None, GuideTurnMs, []);
        }
        replay.Play(first);
        return new TownReplayResult([.. replay._screens.Select(s => s.Value.Result(s.Key))], replay._reseeded, replay._hubSkipped, town.Roster, town.Asked);
    }

    /// <summary>The seed of a tour's first hub line (the world's generator as the party came through the gate).</summary>
    public static uint FirstHubSeed(IReadOnlyList<RecordedScreenTurn> turns) => Seed(turns.First(t => t.Hook == HubHook));

    private void Play(int first)
    {
        var keys = new List<byte>();
        for (var i = first; i < _turns.Count; i++)
        {
            var t = _turns[i];
            if (t.Hook == KeyHook)
            {
                keys.Add((byte)t.Number("mouse"));
                continue;
            }
            if (t.Hook == HubHook || t.Hook is not (InnHook or Question or Warning or TextHook) && !IsBook(t.Hook) && !IsBuilding(t.Hook))
            {
                _hubSkipped += t.Hook == HubHook ? 1 : 0;
                continue;
            }
            if (t.Hook is TavernHook or YardHook or HallHook or ArmoryHook or MageHook or TempleHook or PawnHook or DojoHook && _town.Building is null && _town.Hub is not null)
            {
                // the seam: the hub's click on the building
                _town.OpenBuilding(t.Hook switch
                {
                    TavernHook => GameStage.Tavern,
                    YardHook => GameStage.Shipyard,
                    ArmoryHook => GameStage.Armory,
                    MageHook => GameStage.MagicShop,
                    TempleHook => GameStage.Temple,
                    PawnHook => GameStage.PawnShop,
                    DojoHook => GameStage.Dojo,
                    _ => GameStage.TownHall,
                });
            }
            _line = t;
            var book = _town.Sheet?.Sheet.Current;
            Hook();
            _town.Turn((short)t.Pointer.X, (short)t.Pointer.Y, (PointerButtons)(byte)t.Pointer.Buttons, (uint)t.Number("ms"), keys);
            keys.Clear();
            _played?.Invoke(t);
            if (_line is not null && book is not null && IsBook(t.Hook))
            {
                Compare("sheet", InnReplay.Fields(book.Layout), t.Values["fields"]);
            }
            if (_line is not null)
            {
                Of(Family(t.Hook)).Missed($"turn {t.Turn}: hook {t.Hook} read by no screen of the product ({Open()})");
                _line = null;
            }
        }
    }

    // the product's screen open now reports its input read
    private void Hook()
    {
        object? open = _town.Request ?? (object?)_town.Building ?? _town.Inn;
        if (ReferenceEquals(open, _hooked))
        {
            return;
        }
        _hooked = open;
        switch (open)
        {
            case ButtonRequest r:
                r.InputRead = () => Compare("request", InnReplay.Places(r.Layout), InnReplay.Places(_line!.Values["fields"]));
                break;
            case TextRequest r:
                r.InputRead = () => Compare("request", InnReplay.Places(r.Layout), InnReplay.Places(_line!.Values["fields"]));
                break;
            case TownBuilding b:
                b.InputRead = () => Compare(Family(_line!.Hook), InnReplay.Fields(b.Layout), BuildingState(b), Talk(b), _line!.Values["fields"], BuildingState(_line!),
                    Talk(_line!));
                break;
            case Inn inn:
                inn.InputRead = () => Compare("inn", InnReplay.InnState(inn, _town.Roster), InnReplay.InnState(_line!));
                break;
        }
    }

    private string Open() => $"request {_town.Request?.GetType().Name}, sheet {_town.Sheet is not null}, building {_town.Building is not null}, hub {_town.Hub is not null}, inn {_town.Inn is not null}";

    private string Family(int hook) => _family = hook switch
    {
        InnHook => "inn",
        TavernHook => "tavern",
        YardHook or YardBuyHook => "shipyard",
        HallHook or BankHook or BankWorkHook => "town hall",
        >= ArmoryHook and <= LastArmoryHook => "armory",
        >= MageHook and <= LastMageHook => "magic shop",
        >= TempleHook and <= LastTempleHook => "temple",
        >= PawnHook and <= LastPawnHook => "pawn shop",
        >= DojoHook and <= LastDojoHook => "dojo",
        SpecialsHook => _family,
        _ when IsBook(hook) => "sheet",
        _ => "request",
    };

    private InnReplay.Comparison Of(string family)
    {
        if (!_screens.TryGetValue(family, out var c))
        {
            _screens[family] = c = new InnReplay.Comparison(family switch
            {
                "tavern" or "shipyard" or "town hall" or "armory" or "magic shop" or "temple" or "pawn shop" or "dojo" => ["layout", "state", "talk"],
                "inn" => ["state"],
                _ => ["layout"],
            });
        }
        return c;
    }

    // one comparison where a product screen read its input; then the seam: the generator set to the line's seed
    private void Compare(string family, params string[] productAndOriginal)
    {
        var line = _line!;
        _line = null;
        var n = productAndOriginal.Length / 2;
        var product = productAndOriginal[..n].Append(_town.Random.Seed.ToString("x8", CultureInfo.InvariantCulture)).ToArray();
        var original = productAndOriginal[n..].Append(line.Values["seed"]).ToArray();
        Of(family).Add(line.Turn, product, original);
        if (_town.Random.Seed != Seed(line))
        {
            _reseeded++;
            _town.Random.Reseed(Seed(line));
        }
    }

    private static uint Seed(RecordedScreenTurn line) => uint.Parse(line.Values["seed"], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // the building's state as hook 21 writes it: the party, the pending ball, the block, the rounds, the steered member's gold and fatigue, every record's hash
    private string BuildingState(TownBuilding b)
    {
        var party = b.Party;
        var steered = party.Records[party.Steered]!;
        var records = string.Join(" ", Enumerable.Range(0, TownParty.Size).Where(s => party.Records[s] is not null)
            .Select(s => $"h{s}={InnReplay.Fnv(_town.Roster.RecordOf(party.Records[s]!))}"));
        var drinks = _town.Tavern?.DrinksServed ?? 0;
        return $"con={party.Steered} localn={party.Count} locali={string.Join(",", party.Order)} jump={b.Pending} jt={b.PendingLeft} block={b.Talk.Blocked} " +
            $"drinks={drinks} gold={steered.Gold} fat={steered.FatigueLimit},{steered.Fatigue} {records}" + Shop(b);
    }

    private static bool IsBuilding(int hook) => hook is >= TavernHook and <= LastDojoHook;

    private static bool IsBook(int hook) => hook is >= FirstBookHook and <= LastBookHook or JournalHook or MapHook;

    // the shops' part: the warship, the steered member's account, the list shown (the yard's stock or the bank's scratch list, eight rows)
    private string Shop(TownBuilding b) => b.Rules.Screen is BuildingScreen.Tavern ? "" :
        $" ship={(b.Party.HasWarship ? 1 : 0)} bank={b.Steered.HallGold}" + (b.Rules.Screen switch
        {
            BuildingScreen.Shipyard or BuildingScreen.YardBuy => " stock=" + Rows(_town.Stock.List[_town.Town]),
            BuildingScreen.Deposit or BuildingScreen.Withdraw => " stock=" + Rows(_town.Stock.List[ShopStock.Scratch]),
            _ => "",
        }) + ShopSeven(b);

    // the armory's and the magic shop's stock or their list, the enchantment's item and offers, the training's count, the roles' states, the
    // rites' list; for every guild-screen loop the steered member's trainings' word and its first four guild ranks (the original's hooks 27 to 55)
    private string ShopSeven(TownBuilding b)
    {
        var rules = b.Rules;
        var text = rules switch
        {
            ModeShop or GuildShop => " stock=" + Rows(_town.Stock.List[_town.Town]),
            ShopTradeScreen trade => " stock=" + Rows(trade.Items),
            ShopListScreen { Screen: not BuildingScreen.TempleList } l => " stock=" + Rows(l.Mode == ShopMode.Buy ? _town.Stock.List[_town.Town] : _town.Stock.List[ShopStock.Scratch]),
            ShopListScreen => " stock=" + Rows(_town.Stock.List[ShopStock.Scratch]),
            EnchantScreen e => $" eitem={b.Steered.Items[e.Slot].Id} eslot={e.Slot} en={e.Offers.Count} etype={string.Join(",", e.Offers)}",
            GuildTrainingScreen t => $" trainn={t.Training.Offers.Count}",
            GuildRolesScreen r => $" roleok={string.Join(",", r.Training.Roles)}",
            RitesScreen r => $" rites={string.Join(",", r.Listed)} price={string.Join(",", r.Prices)}",
            _ => "",
        };
        if (!IsSeven(rules.Screen))
        {
            return text;
        }
        var ranks = b.Steered.GuildRanks;
        return text + $" taken={(int)b.Steered.TrainingsTaken} ranks={ranks[0] | (ranks[1] << 8) | (ranks[2] << 16) | (ranks[3] << 24)}";
    }

    // the screens of the guilds, the magic shop, the temple, the armory, the pawn shop and the dojo (their loops are hooks 27 to 55)
    private static bool IsSeven(BuildingScreen screen) => screen is BuildingScreen.Armory or BuildingScreen.MagicShop or BuildingScreen.Temple
        or >= BuildingScreen.ArmoryList and <= BuildingScreen.TempleTraining or BuildingScreen.PawnShop or BuildingScreen.Dojo
        or >= BuildingScreen.PawnTrade and <= BuildingScreen.DojoTraining;

    private static string Rows(ShopList list) => string.Join(",", Enumerable.Range(0, 8).Select(r => $"{list.Ids[r]}:{list.Counts[r]}"));

    private static string Shop(RecordedScreenTurn line) => line.Hook == TavernHook ? "" :
        $" ship={line.Request("ship")} bank={line.Request("bank")}" + (line.Request("stock") is { } stock ? " stock=" + stock : "") + ShopSeven(line);

    // the same parts from the line (the enchantment's offers to their count: the array's later words are stale)
    private static string ShopSeven(RecordedScreenTurn line)
    {
        var text = "";
        if (line.Request("eitem") is { } item)
        {
            var n = int.Parse(line.Request("en")!, CultureInfo.InvariantCulture);
            text += $" eitem={item} eslot={line.Request("eslot")} en={n} etype={string.Join(",", line.Request("etype")!.Split(',').Take(n))}";
        }
        if (line.Request("trainn") is { } train)
        {
            text += $" trainn={train}";
        }
        if (line.Request("roleok") is { } roles)
        {
            text += $" roleok={roles}";
        }
        if (line.Request("rites") is { } rites)
        {
            text += $" rites={rites} price={line.Request("price")}";
        }
        return line.Hook >= ArmoryHook ? text + $" taken={line.Request("taken")} ranks={line.Request("ranks")}" : text;
    }

    private static string BuildingState(RecordedScreenTurn line)
    {
        var localn = int.Parse(line.Request("localn")!, CultureInfo.InvariantCulture);
        var hashes = string.Join(" ", Enumerable.Range(0, TownParty.Size).Where(s => line.Request($"h{s}") is not null).Select(s => $"h{s}={line.Request($"h{s}")}"));
        return $"con={line.Request("con")} localn={localn} locali={string.Join(",", line.Request("locali")!.Split(',').Take(localn))} jump={line.Request("jump")} " +
            $"jt={line.Request("jt")} block={line.Request("block")} drinks={line.Request("drinks")} gold={line.Request("gold")} fat={line.Request("fat")} {hashes}" +
            Shop(line);
    }

    // the guildmaster's talk: the steered member's reply lock (lock, count, resume, first answer) and the waiting runs
    private static string Talk(TownBuilding b)
    {
        var r = b.Talk.Replies[b.Party.Steered];
        return r is null ? $"reply=0,0,0,0 gmwait={b.Talk.Waiting.Count}" : $"reply=1,{r.Count},{r.Resume},{r.First} gmwait={b.Talk.Waiting.Count}";
    }

    private static string Talk(RecordedScreenTurn line)
    {
        var w = line.Request("reply")!.Split(',');
        return $"reply={(w[0] == "0" ? "0,0,0,0" : $"1,{w[2]},{w[3]},{w[4]}")} gmwait={line.Request("gmwait")}";
    }
}
