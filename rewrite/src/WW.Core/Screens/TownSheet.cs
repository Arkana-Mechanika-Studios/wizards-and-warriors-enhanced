using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Sound;
using WW.Core.Text;
using WW.Core.Physics;

namespace WW.Core.Screens;

/// <summary>What the town's sheet hands to its owner's screens: the requests of the rename and the delete.</summary>
// new: the seams of the town's sheet, by the original callee each stands for
public interface ITownSheetSeams
{
    /// <summary>A text request over a member's name (the name edited in the record; not empty when it closes); <paramref name="done"/> when it closes.</summary>
    // orig: GetPCName_ (pccreate.c); MsgReqInputStrVerify_ until the name is not empty, then UpperCaseName_
    void EditName(PartyMember member, string title, Action done);

    /// <summary>A warning (one button) or a yes/no question; <paramref name="answered"/> with 1 yes (or the warning's button), 0 no.</summary>
    // orig: D6Warn_, YNReq_ (msgreq.c): C# (ButtonRequest)
    void Ask(string text, bool question, Action<int> answered);

    /// <summary>An item a member dropped from the sheet in the town: the town's armory takes it (<see cref="TownStockFile.Dropped"/>).</summary>
    // orig: PCItemBox_ (pcinvent.c); its drop when gPCStatusFlag != 1 calls PutItemInSmitInventory_ (townsmit.c)
    void Dropped(InventoryItem item);
}

/// <summary>The texts of the town's sheet: the rename's title, and the delete's warning, question and gold line (each a format with the member's name).</summary>
/// <param name="RenameTitle"><c>spokestr[66]</c>.</param>
/// <param name="Bound"><c>pccrstr[85]</c>: the member carries an item it cannot leave with.</param>
/// <param name="Question"><c>pccrstr[14]</c>: delete the member?</param>
/// <param name="GoldHandedOn"><c>pccrstr[86]</c>: the member now steered receives the gold.</param>
// new: the texts the town's sheet reads, gathered
public sealed record TownSheetTexts(string RenameTitle, string Bound, string Question, string GoldHandedOn)
{
    /// <summary>The warning when a split stack has no room in the pack.</summary>
    public string FullPack { get; init; } = "No room in the pack.";
}

/// <summary>
/// The member's sheet in a town: the books over the town's party (<c>_lpc</c>), as the inn's review and the hub's portrait open it. In the
/// town the pool ball acts at once; from the inn's review the rename and delete balls are offered, and a member deleted is struck off the roster, its gold
/// handed to the member steered. The members are not in a world: they have no creatures in play, and a book's item use is a labelled stand-in.
/// </summary>
// orig: InnPCReview_, DeletePC_, CheckDelPCInventory_, DeletePCFromRoster_ (pccreate.c)
// orig: PCStatusSwitchBox_
// (pcstatus.c) with gPCStatusFlag 0; from the original
// tests: TownSheetTests
public sealed class TownSheet : ISheetParty, ISheetSeams, IItemBoxSeams
{
    private readonly TownParty _party;
    private readonly IRoster _roster;
    private readonly Inventory _inventory;
    private readonly ITownSheetSeams _seams;
    private readonly TownSheetTexts _texts;
    private readonly Creature[] _creatures = [.. Enumerable.Range(0, TownParty.Size).Select(_ => new Creature())];
    private readonly SheetPanel _panel;
    private readonly ISheetLayout _layout;
    private int _keptSchool = -1;

    /// <summary>A member's sheet in the town at a book.</summary>
    /// <param name="party">The town's party.</param>
    /// <param name="roster">The roster (a member deleted is struck off it).</param>
    /// <param name="items">The item rules of members outside the world.</param>
    /// <param name="layout">Where the sheet's elements are.</param>
    /// <param name="spells">The spell table's rows, their places and names.</param>
    /// <param name="texts">The rename's and the delete's texts.</param>
    /// <param name="seams">The requests.</param>
    /// <param name="fromInn">Opened from the inn's review (<c>pcDeleteFlag</c>): the rename and the delete are offered.</param>
    /// <param name="member">The member (its slot of the town's party).</param>
    /// <param name="book">The book.</param>
    /// <param name="sounds">Where the interface sounds go; none for a sheet without sound.</param>
    /// <param name="journal">The journal book's set-up; none: the journal shows the panel only.</param>
    public TownSheet(TownParty party, IRoster roster, SheetItems items, ISheetLayout layout, (SpellIndex Index, IReadOnlyList<SpellFacts> Rows, Func<int, string> Name) spells,
        TownSheetTexts texts, ITownSheetSeams seams, bool fromInn, int member, SheetBook book, SoundCues? sounds = null, JournalSetup? journal = null)
    {
        _party = party;
        _roster = roster;
        _inventory = items.Inventory;
        _seams = seams;
        _texts = texts;
        _layout = layout;
        DeleteOffered = fromInn;
        _panel = new SheetPanel(this, this, sounds);
        Sheet = new MemberSheet(member, book, (b, m) => b switch
        {
            SheetBook.Inventory => new InventoryBook(m, this, _panel, layout, items, this, this),
            SheetBook.Spells => new SpellBook(m, TakeKeptSchool(), this, _panel, layout, spells.Index, spells.Rows, spells.Name, school => _keptSchool = school),
            SheetBook.Skills => new SkillBook(m, this, _panel, layout, OriginalLimits),
            // in a town no level's map is loaded: the map's page shows its buttons over an empty window (jhpMap_InitDedrickSupport_'s empty record)
            SheetBook.Map => new MapBook(m, this, _panel, layout, null, null, sounds),
            SheetBook.Journal when journal is not null => new JournalBook(m, this, _panel, layout, journal.Source(m), journal.Fonts, sounds)
            {
                TopNames = journal.TopNames, ExperiencePages = () => journal.ExperiencePages(m), Words = journal.Words,
            },
            // the statistics page has no fields of its own
            _ => new PanelBook(b, m, this, _panel, layout),
        }, sounds) { Left = RecordLeft };
    }

    // the member a book left, written to its roster slot with its value kept (gLocalS: a member of the town's party)
    // orig: PCStatusSwitchBox_ (pcstatus.c);: RecordPC_(&lpc[member], -1) when gLocalS[member] is set
    private void RecordLeft(int member)
    {
        if (_party.Records[member] is { } record)
        {
            TownReturn.Record(_roster, record, TownReturn.KeepValue);
        }
    }

    /// <summary>The sheet's switch box.</summary>
    public MemberSheet Sheet { get; }

    /// <summary>What the sheet asked of rules and screens not ported, by name.</summary>
    public List<string> Asked { get; } = [];

    private int TakeKeptSchool()
    {
        var school = _keptSchool;
        _keptSchool = -1;
        return school;
    }

    // ---- ISheetParty: the town's party ----

    /// <inheritdoc/>
    public int Count => _party.Count;

    /// <inheritdoc/>
    public int Member(int place) => _party.Member(place);

    /// <inheritdoc/>
    /// <remarks>A slot of the town's party in use (<c>gLocalS</c>).</remarks>
    public bool InPlay(int member) => _party.Records[member] is not null;

    /// <inheritdoc/>
    /// <remarks>UNCERTAIN: PCOKToSelect_ reads the creature's charm and confusion of the slot (gMonster), which no town member has in play: every member is shown.</remarks>
    public bool CanShow(int member) => InPlay(member);

    /// <inheritdoc/>
    public PartyMember Record(int member) => _party.Records[member] ?? throw new InvalidOperationException($"slot {member} of the town's party is empty");

    /// <inheritdoc/>
    /// <remarks>No creature in play: an unused one per slot (the spell book's ready spell is written to it and read by nothing).</remarks>
    public Creature Creature(int member) => _creatures[member];

    /// <inheritdoc/>
    public bool InTown => true;

    /// <inheritdoc/>
    public bool DeleteOffered { get; }

    // ---- ISheetSeams ----

    /// <summary>Starts the level-up of a member over its own creature (the town's composition makes it), null when it cannot run.</summary>
    public Func<int, Creature, LevelUpScreen?>? Rise { get; init; }

    /// <summary>The level-up running over the sheet, null none.</summary>
    public LevelUpScreen? Rising { get; set; }

    /// <summary>The skill page shows the original's limits instead of its scroll: a replay's alone (<see cref="ScrolledList.OriginalLimits"/>).</summary>
    public bool OriginalLimits { get; init; }

    /// <summary>The sheet's panel around a page: what the level-up's screens draw around theirs (<see cref="ISheetLayout.RisingPanel"/>).</summary>
    public IReadOnlyList<ScreenElement> Panel(int member, SheetBook page) => _layout.RisingPanel(this, member, _panel, page);

    /// <inheritdoc/>
    // orig: PCLevelUp_ (pccreate.c); from the sheet's level ball, the same as the walk's sheet (C# WalkSheet.LevelUp)
    public void LevelUp(int member)
    {
        var screen = Rise?.Invoke(member, _creatures[member]);
        if (screen is null)
        {
            Asked.Add($"level up {member}");
        }
        Rising = screen is { Done: false } ? screen : null;
    }

    /// <inheritdoc/>
    // orig: PCInventory_ (pcinvent.c); sfxHandle[22] for a refusal of the sheet (a member that cannot be shown, an item that cannot go there)
    public void Refuse() => _panel.Sounds?.Play(InterfaceSounds.Refuse);

    /// <inheritdoc/>
    public void Rename(int member) => _seams.EditName(Record(member), _texts.RenameTitle, () => { });

    /// <inheritdoc/>
    // orig: PoolPCGold_ (townsmit.c) with -1; C#: Inventory.PoolGold
    public void PoolGold(int member) => _inventory.PoolGold(Record(member), Inventory.None, _party.Members);

    /// <inheritdoc/>
    // orig: DeletePC_ (pccreate.c); from the original: a bound item refuses (pccrstr[85]); the question (pccrstr[14]); the gold counted, the snapshot
    // and journal files erased (presentation and the journal: not ported), DeletePCFromRoster_, the slot out of the party, the steered member the first if it
    // was the deleted one; the gold to the steered member with pccrstr[86]
    public void Delete(int member)
    {
        var record = Record(member);
        var name = record.NameText;
        if (_inventory.MayLeave(record) != 0)
        {
            _seams.Ask(Format(_texts.Bound, name), false, _ => { });
            return;
        }
        _seams.Ask(Format(_texts.Question, name), true, yes =>
        {
            if (yes != 1)
            {
                return;
            }
            var gold = Inventory.GoldIn(record);
            foreach (var pouch in record.Items)
            {
                _inventory.Empty(pouch);                            // new: what its pouches hold leaves with it (switch 2.2.4)
            }
            StrikeOff(_roster, record.RosterSlot);
            var steered = _party.Steered;
            _party.Remove(member);
            if (member != steered)
            {
                _party.Steered = steered;
            }
            // DeletePC_ answered 1: the book's loop ends (ret 1, done 1)
            Sheet.Close();
            if (_party.Count > 0)
            {
                var to = Record(_party.Steered);
                _inventory.GiveGold(to, Inventory.None, gold);
                _seams.Ask(Format(_texts.GoldHandedOn, to.NameText, gold), false, _ => { });
            }
        });
    }

    /// <summary>A slot struck off the roster: its place and value 0, the header written.</summary>
    // orig: DeletePCFromRoster_ (pccreate.c); from the original
    public static void StrikeOff(IRoster roster, int slot)
    {
        roster.Places[slot] = 0;
        roster.Values[slot] = 0;
        roster.WriteHeader();
    }

    // the string table's formats: %s the name, %d (or %ld) the gold
    private static string Format(string format, string name, int gold = 0)
    {
        var at = format.IndexOf("%s", StringComparison.Ordinal);
        var text = at < 0 ? format : format[..at] + name + format[(at + 2)..];
        foreach (var d in new[] { "%ld", "%d" })
        {
            var g = text.IndexOf(d, StringComparison.Ordinal);
            if (g >= 0)
            {
                return text[..g] + gold + text[(g + d.Length)..];
            }
        }
        return text;
    }

    // ---- IItemBoxSeams ----

    /// <inheritdoc/>
    // orig: PCItemBox_ (pcinvent.c); in the town its drop gives the item to the armory (PutItemInSmitInventory_, townsmit.c)
    // new: with switch 2.2.4 on (Fixed) what a pouch holds goes with it, into the armory's list as the pouch does (the list keeps kinds only)
    public void Drop(int member, InventoryItem item)
    {
        foreach (var held in _inventory.Empty(item))
        {
            _seams.Dropped(held.Item);
        }
        _seams.Dropped(item);
    }

    /// <summary>The numbered messages (TEXTPAK.000) and font 8's widths, which an item's text page reads; null where not read.</summary>
    public TextPak? Messages { get; init; }

    /// <summary>Font 8's widths (D6FNT47.FNT).</summary>
    public FontMetrics? PanelFont { get; init; }

    /// <inheritdoc/>
    // orig: GetTextMsg_ (textmsg.c)
    public string? Message(int text) => Messages?.Message(text);

    /// <inheritdoc/>
    public FontMetrics? PageFont => PanelFont;

    /// <inheritdoc/>
    public void PackFull() => _seams.Ask(_texts.FullPack, false, _ => { });
}
