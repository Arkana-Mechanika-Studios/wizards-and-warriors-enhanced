using System.Globalization;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Screens;
using WW.Runner.Screens;

namespace WW.Runner.Replay;

/// <summary>How a screen family of a recording held: its turns, each compared part's equal turns and first difference.</summary>
/// <param name="Screen">The family: the inn, creation, a request.</param>
/// <param name="Turns">The recorded turns played.</param>
/// <param name="Parts">The compared parts.</param>
// new: a replay's result, no original counterpart
public sealed record InnReplayPart(string Screen, int Turns, IReadOnlyList<ScreenPartResult> Parts)
{
    /// <summary>Every part equal on every turn, but the seed (a recorded seam: <see cref="InnReplayResult.Reseeded"/>).</summary>
    public bool AllHeld => Parts.Where(p => p.Part != "seed").All(p => p.Equal == Turns);
}

/// <summary>What a replay of the inn did: the families' comparisons, the creations made, the turns reseeded, and the roster at the end.</summary>
// new: a replay's result, no original counterpart
public sealed record InnReplayResult(IReadOnlyList<InnReplayPart> Screens, int Creations, int Created, int Reseeded, RosterFile Roster, TownParty Party, bool Left);

/// <summary>
/// The inn played over the original's screen trace, from its first line: each inn line (hook 20) is a turn of the product's inn; its create ball
/// opens a product creation played over the creation lines after it (hooks 16 to 19, the name's text request 12 with the keys of hook 14, the blank name's
/// question 9); its warnings and questions (hooks 10 and 9) are the product's requests. Where a product screen reads its input, its field table and state are
/// compared with the line's: the inn's party, roster header and statuses, steered member and pending ball, and each party record's whole-record hash; a
/// creation's member (choices, abilities, points, rolls, likeness, hit points, skills, spells, most mana, name and the whole record's hash); the seed.
/// A recorded seam: the creation's 3D model draws from the game's generator in the original (its animation is the host's drawing here): where a line's seed
/// differs, the product's generator is set to it, and counted.
/// </summary>
// new: the replay of the project's design notes over the inn and party creation; no original counterpart
public sealed class InnReplay : IInnSeams
{
    private const int InnHook = 20, PictureHook = 16, AbilityHook = 17, SkillHook = 18, SpellHook = 19, Question = 9, Warning = 10, TextHook = 12, KeyHook = 14;
    private const int LocalPlayer = 1, MostListed = 15;
    private readonly IReadOnlyList<RecordedScreenTurn> _turns;
    private readonly CreationContent _content;
    private readonly GameRandom _random = new(0);
    private readonly RosterFile _roster;
    private readonly Inn _inn;
    private readonly Dictionary<string, Comparison> _screens = [];
    private PartyCreation? _creation;
    private Action? _created;
    private ButtonRequest? _request;
    private Action<int>? _answered;
    private RecordedScreenTurn? _line;
    private int _points, _creations, _made, _reseeded;

    private InnReplay(IReadOnlyList<RecordedScreenTurn> turns, CreationContent content, bool revertOffered)
    {
        _turns = turns;
        _content = content;
        _roster = new RosterFile(null);
        _inn = new Inn(_roster, new TownParty(), new ClassicInnLayout(), this, content.InnTexts, content.Inventory(_random), 0, LocalPlayer, revertOffered)
        {
            InputRead = () => Compare("inn", InnState(_inn!, _roster), InnState(_line!)),
        };
    }

    /// <summary>The inn's recorded visit from its first line (the roster as the original's run found it: empty, a new game), played to the trace's end.</summary>
    public static InnReplayResult Run(IReadOnlyList<RecordedScreenTurn> turns, CreationContent content)
    {
        var first = turns.ToList().FindIndex(t => t.Hook == InnHook);
        var replay = new InnReplay(turns, content, turns[first].Request("recall") == "1");
        replay._random.Reseed(Seed(turns[first]));
        replay.Play(first);
        return new InnReplayResult([.. replay._screens.Select(s => s.Value.Result(s.Key))], replay._creations, replay._made, replay._reseeded, replay._roster,
            replay._inn.Party, replay._inn.Left);
    }

    private void Play(int first)
    {
        var keys = new List<byte>();
        for (var i = first; i < _turns.Count && !_inn.Left; i++)
        {
            var t = _turns[i];
            if (t.Hook == KeyHook)
            {
                keys.Add((byte)t.Number("mouse"));
                continue;
            }
            var ms = t.Number("ms");
            while (_creation is { Waiting: true })
            {
                _creation.Turn(default, ms, []);
            }
            _line = t;
            if (_request is { } request)
            {
                request.Turn(t.Pointer, ms);
                if (request.Closed)
                {
                    _request = null;
                    _answered!(request.Answer);
                }
            }
            else if (_creation is { } creation)
            {
                creation.Turn(t.Pointer, ms, keys);
                if (creation.Stage == CreationStage.Over)
                {
                    EndCreation(creation);
                }
            }
            else
            {
                _inn.Turn(t.Pointer, ms);
            }
            keys.Clear();
            if (_line is not null)
            {
                Missed(t);
            }
        }
    }

    // a line no product screen read
    private void Missed(RecordedScreenTurn t)
    {
        var c = Of(Family(t.Hook));
        c.Missed($"turn {t.Turn}: hook {t.Hook} read by no screen of the product (inn busy {_inn.Busy}, creation {_creation?.Stage}, request {_request is not null})");
        _line = null;
    }

    private static string Family(int hook) => hook switch
    {
        InnHook => "inn",
        PictureHook or AbilityHook or SkillHook or SpellHook => "creation",
        _ => "request",
    };

    private Comparison Of(string family)
    {
        if (!_screens.TryGetValue(family, out var c))
        {
            _screens[family] = c = new Comparison(family switch { "creation" => ["request", "layout", "record"], "inn" => ["state"], _ => ["layout"] });
        }
        return c;
    }

    // one comparison where a product screen read its input; then the seam: the generator set to the line's seed
    private void Compare(string family, params string[] productAndOriginal)
    {
        var line = _line!;
        _line = null;
        var n = productAndOriginal.Length / 2;
        var product = productAndOriginal[..n].Append(_random.Seed.ToString("x8", CultureInfo.InvariantCulture)).ToArray();
        var original = productAndOriginal[n..].Append(line.Values["seed"]).ToArray();
        Of(family).Add(line.Turn, product, original);
        if (_random.Seed != Seed(line))
        {
            _reseeded++;
            _random.Reseed(Seed(line));
        }
    }

    private static uint Seed(RecordedScreenTurn line) => uint.Parse(line.Values["seed"], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    // ---- the inn's seams ----

    /// <inheritdoc/>
    public void Create(int slot, Action done)
    {
        _creations++;
        _created = done;
        _creation = _content.Begin(_random, new ClassicRequestLayout(), slot, 0);
        _creation.RequestMade = Observe;
        Observe(_creation.Request);
    }

    // orig: CreateChar_ (pccreate.c); its end: SavePC_(slot, tempPC, 0) and LoadRoster_ when the member was named
    private void EndCreation(PartyCreation creation)
    {
        if (creation.Created)
        {
            _made++;
            _roster.Write(creation.Slot, creation.Member, Inn.AtTheInn);
        }
        _creation = null;
        _created!();
    }

    /// <inheritdoc/>
    /// <remarks>A recorded seam of this replay: the member's sheet from the inn (InnPCReview_, which the product plays: <c>Inn</c>) is not played here; the
    /// tour does not open it.</remarks>
    public void Review(int slot, Action done) => done();

    /// <inheritdoc/>
    public void Ask(string text, bool question, Action<int> answered)
    {
        _request = new ButtonRequest(text, new ClassicRequestLayout());
        _answered = answered;
        Observe(_request);
    }

    /// <inheritdoc/>
    /// <remarks>A recorded seam of this replay: the archive is not restored here (RestoreArchive_, which the product runs: <c>GameArchive</c>); the tour
    /// answers no.</remarks>
    public void Revert()
    {
    }

    // a request of creation or of the inn reports its input read
    private void Observe(object? request)
    {
        Action read = () => ReadCreation(request!);
        switch (request)
        {
            case PictureChoice r:
                r.InputRead = read;
                break;
            case AbilityPoints r:
                r.InputRead = read;
                break;
            case SkillChoice r:
                r.InputRead = read;
                break;
            case SpellChoice r:
                r.InputRead = read;
                break;
            case TextRequest r:
                r.InputRead = read;
                break;
            case ButtonRequest r:
                r.InputRead = read;
                break;
        }
    }

    private void ReadCreation(object request)
    {
        var line = _line!;
        switch (request)
        {
            case TextRequest r:
                Compare("request", Places(r.Layout), Places(line.Values["fields"]));
                return;
            case ButtonRequest r:
                Compare("request", Places(r.Layout), Places(line.Values["fields"]));
                return;
            case AbilityPoints a:
                _points = a.Points;
                break;
        }
        var layout = request switch
        {
            PictureChoice r => r.Layout,
            AbilityPoints r => r.Layout,
            SkillChoice r => r.Layout,
            SpellChoice r => r.Layout,
            _ => ScreenLayout.Empty,
        };
        var hook = request switch { PictureChoice => PictureHook, AbilityPoints => AbilityHook, SkillChoice => SkillHook, _ => SpellHook };
        var fields = hook == PictureHook ? Places(layout) : Fields(layout);
        var original = hook == PictureHook ? Places(line.Values["fields"]) : line.Values["fields"];
        Compare("creation", hook.ToString(CultureInfo.InvariantCulture), fields, Record(_creation!, _points),
            line.Hook.ToString(CultureInfo.InvariantCulture), original, Record(line));
    }

    // ---- the parts ----

    internal static string Fields(ScreenLayout layout) => string.Join(";", layout.Fields.Select(f => $"{f.Area.Left},{f.Area.Top},{f.Area.Right},{f.Area.Bottom},{f.Argument}"));

    // the field table by place only: the choices' and the requests' values are stale in the original (SetMField_ alone)
    internal static string Places(ScreenLayout layout) => string.Join(";", layout.Fields.Select(f => $"{f.Area.Left},{f.Area.Top},{f.Area.Right},{f.Area.Bottom}"));

    internal static string Places(string table) => string.Join(";", table.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(f => string.Join(",", f.Split(',').Take(4))));

    internal static string InnState(Inn inn, RosterFile roster)
    {
        var party = inn.Party;
        var listed = RosterRules.Listed(roster);
        var status = inn.Status;
        var records = string.Join(" ", Enumerable.Range(0, TownParty.Size).Where(s => party.Records[s] is not null)
            .Select(s => $"m{s}={party.Records[s]!.NameText} h{s}={Fnv(roster.RecordOf(party.Records[s]!))}"));
        return string.Join(" ", new[]
        {
            $"n={listed.Count}", $"head={string.Join(",", roster.Places)}", $"val={string.Join(",", roster.Values)}",
            $"sel={string.Join(",", status.Selectable.Select(b => b ? 1 : 0))}", $"st={string.Join(",", status.Statuses)}",
            $"list={string.Join(",", listed.Concat(Enumerable.Repeat(-1, MostListed - listed.Count)))}",
            $"localn={party.Count}", $"locali={string.Join(",", party.Order)}", $"locals={string.Join(",", party.Records.Select(r => r is null ? 0 : 1))}",
            $"con={(party.Count > 0 ? party.Steered : 0)}", $"jump={inn.Pending}", $"jt={inn.PendingLeft}", $"create={(inn.CreateOffered ? 1 : 0)}",
            $"out={(status.PartyOut ? 1 : 0)}", $"recall={(inn.RevertOffered ? 1 : 0)}", records, $"fields={Fields(inn.Layout)}",
        });
    }

    internal static string InnState(RecordedScreenTurn line)
    {
        var localn = int.Parse(line.Request("localn")!, CultureInfo.InvariantCulture);
        var locals = line.Request("locals")!;
        var flags = line.Request("flags")!.Split(',');
        var records = string.Join(" ", Enumerable.Range(0, TownParty.Size).Where(s => locals.Split(',')[s] != "0")
            .Select(s => $"m{s}={line.Request($"m{s}")} h{s}={line.Request($"h{s}")}"));
        return string.Join(" ", new[]
        {
            $"n={line.Request("n")}", $"head={line.Request("head")}", $"val={line.Request("val")}", $"sel={line.Request("sel")}", $"st={line.Request("st")}",
            $"list={line.Request("list")}", $"localn={localn}", $"locali={string.Join(",", line.Request("locali")!.Split(',').Take(localn))}", $"locals={locals}",
            $"con={line.Values["con"]}", $"jump={line.Request("jump")}", $"jt={line.Request("jt")}", $"create={flags[2]}", $"out={flags[0]}",
            $"recall={line.Request("recall")}", records, $"fields={line.Values["fields"]}",
        });
    }

    private static IReadOnlyList<string> RecordColumns { get; } = ["ge", "cl", "ro", "ab", "pts", "roll", "bonus", "pic", "face", "face2", "hp", "sk", "sp", "mana", "name", "h"];

    private static string Record(RecordedScreenTurn line) => string.Join(" ", RecordColumns.Select(c => $"{c}={line.Request(c)}"));

    private static string Record(PartyCreation creation, int points)
    {
        var m = creation.Member;
        var skills = string.Concat(Enumerable.Range(0, PartyMember.SkillCount).Where(i => m.SkillPoints[i] != 0).Select(i => $"{i}:{m.SkillPoints[i]},"));
        var spells = string.Concat(Enumerable.Range(0, 42).Where(i => m.SpellsKnown[i + 1] != 0).Select(i => $"{i}:{m.SpellsKnown[i + 1]:x},"));
        string[] values =
        [
            m.Sex.ToString(CultureInfo.InvariantCulture), m.Race.ToString(CultureInfo.InvariantCulture), m.ClassCode.ToString(CultureInfo.InvariantCulture),
            string.Join(",", m.Abilities), points.ToString(CultureInfo.InvariantCulture), string.Join(",", creation.Rolls.Rolls),
            creation.Rolls.Bonus.ToString(CultureInfo.InvariantCulture), m.ModelPicture.ToString(CultureInfo.InvariantCulture),
            m.Likeness.ToString(CultureInfo.InvariantCulture), m.LikenessMark.ToString(CultureInfo.InvariantCulture), $"{m.HitPoints},{m.MaxHitPoints}", skills, spells,
            string.Join(",", m.MaxMana), m.NameText.Replace(' ', '_'), Fnv(MemberRecordBytes.Of(m)),
        ];
        return string.Join(" ", RecordColumns.Select((c, i) => $"{c}={values[i]}"));
    }

    /// <summary>FNV-1a 64 of a record, as screentrace.c's req_hash writes it.</summary>
    public static string Fnv(byte[] bytes)
    {
        var h = 14695981039346656037UL;
        foreach (var b in bytes)
        {
            h = (h ^ b) * 1099511628211UL;
        }
        return h.ToString("x16", CultureInfo.InvariantCulture);
    }

    // one family's counts
    // new: the comparison's counts, no original counterpart
    internal sealed class Comparison(string[] parts)
    {
        private readonly int[] _held = new int[parts.Length + 1], _equal = new int[parts.Length + 1];
        private readonly string?[] _first = new string?[parts.Length + 1];
        private int _turns;

        public void Add(int turn, string[] product, string[] original)
        {
            for (var p = 0; p < product.Length; p++)
            {
                if (product[p] == original[p])
                {
                    _equal[p]++;
                    if (_held[p] == _turns)
                    {
                        _held[p]++;
                    }
                }
                else
                {
                    _first[p] ??= $"turn {turn}: {Cut(product[p])} / {Cut(original[p])}";
                }
            }
            _turns++;
        }

        public void Missed(string why)
        {
            for (var p = 0; p < _first.Length; p++)
            {
                _first[p] ??= why;
            }
            _turns++;
        }

        public InnReplayPart Result(string screen) => new(screen, _turns, [.. parts.Append("seed").Select((p, i) => new ScreenPartResult(p, _held[i], _equal[i], _first[i] ?? ""))]);

        private static string Cut(string s) => s.Length > 4000 ? s[..4000] + "..." : s;
    }
}
