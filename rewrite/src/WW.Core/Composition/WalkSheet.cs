using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Creatures;
using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.Core.Text;

namespace WW.Core.Composition;

/// <summary>
/// The member's sheet in the walk: the books over the walk's party and item rules. The inventory is the original's; a book not ported yet shows
/// the panel only (<see cref="PanelBook"/>, labelled stand-in). The level-up is a labelled stand-in; the sheet's sounds play through the world's cues.
/// </summary>
// new: the composition of PCStatusSwitchBox_ (pcstatus.c) and its books over the walk
public sealed class WalkSheet : ISheetParty, ISheetSeams, IItemBoxSeams
{
    private readonly WalkWorld _world;
    private readonly StartingGame _start;
    private readonly ISheetLayout _layout;
    private readonly SheetPanel _panel;
    private readonly SheetItems _items;
    private readonly SpellIndex _spellIndex;
    private int _keptSchool = -1;
    private readonly Func<LevelUpRules?>? _levelUp;
    private const int FullMapWarning = 7613;           // journalstr[13] (D6STRING: journalstr is string 7600 + n)
    private const int SpellNames = 9000;                // LoadStrings_: string 9000 + id - 1 names a spell

    /// <summary>Opens a member's sheet at a book.</summary>
    public WalkSheet(WalkWorld world, StartingGame start, ISheetLayout layout, int member, SheetBook book, JournalSetup? journal = null,
        Func<LevelUpRules?>? levelUp = null)
    {
        Journal = journal;
        _levelUp = levelUp;
        _world = world;
        _start = start;
        _layout = layout;
        _panel = new SheetPanel(this, this, world.SoundCues);
        var inventory = world.Inventory;
        _items = new SheetItems(inventory.Kinds, start.ItemIcons, inventory.Inventory, inventory.Equipment, Name, world.ItemUse, new Items.ItemSkills(inventory.Kinds, world.ItemUseLines));
        world.OpenStatusView(member);
        // gSpellIndex: each row of the spell table at its school, level and slot (InitSpells_, not ported: built from the rows)
        _spellIndex = SpellIndex.Of(start.SpellPlaces);
        Sheet = new MemberSheet(member, book, Open, world.SoundCues);
    }

    /// <summary>The sheet's switch box.</summary>
    public MemberSheet Sheet { get; }

    /// <summary>A member's journal (its file and strings), null where none; the runner gives it.</summary>
    public JournalSetup? Journal { get; }

    /// <summary>What the sheet asked of rules and screens not ported, by name.</summary>
    public List<string> Asked { get; } = [];

    // the switch box opens a book for a member; each entry of its loop tells the member's review (the world's sheet), at which the arrows stuck in it fall
    // orig: PCStatusSwitchBox_ (pcstatus.c); its jump table, and its NetMsg_REVIEW_ with 1 before it
    // orig: ProcMsgREVIEW_ (network.c); as the original behaves: DropArrowAttachments_ of the member: C# (WorldItems.DropArrows)
    private ISheetBook Open(SheetBook book, int member)
    {
        _world.Items.World.DropArrows(member);
        return book switch
        {
            SheetBook.Inventory => new InventoryBook(member, this, _panel, _layout, _items, this, this),
            SheetBook.Spells => new SpellBook(member, TakeKeptSchool(), this, _panel, _layout, _spellIndex, _start.Spells, SpellName, school => _keptSchool = school)
            {
                SelectOnFirstClick = _world.InSession,
            },
            SheetBook.Skills => new SkillBook(member, this, _panel, _layout),
            // the map: the level's map, the member's place on the ground (D6_AdjustBase_)
            SheetBook.Map => new MapBook(member, this, _panel, _layout, _world.Automap, Ground(member), _world.SoundCues, FullPartWarning),
            // the journal over the member's journal file, broken in fonts 8 and 10, its index's top names (D6STRING 7500 to 7503)
            SheetBook.Journal => new JournalBook(member, this, _panel, _layout, Journal?.Source(member), Journal?.Fonts, _world.SoundCues)
            {
                TopNames = Journal?.TopNames ?? [],
                ExperiencePages = () => Journal?.ExperiencePages(member) ?? 1,
                Words = Journal?.Words,
            },
            // the statistics page has no fields of its own
            _ => new PanelBook(book, member, this, _panel, _layout),
        };
    }

    private Vec3 Ground(int member) => _world.Clicks?.Ground.AdjustBase(_world.Creatures[member].Position, 0f) ?? _world.Creatures[member].Position;

    // the school the spell book keeps across a jump to another member (gJumpPCSelectDef), read once
    private int TakeKeptSchool()
    {
        var school = _keptSchool;
        _keptSchool = -1;
        return school;
    }

    // a spell's name by its row: string 9000 + id - 1 (gSpellData's names, LoadStrings_)
    private string SpellName(int row) => row >= 0 && row < _start.Spells.Count && _start.Texts is { } texts ? texts.Strings.Text(SpellNames + _start.Spells[row].Id - 1) : "";

    /// <inheritdoc/>
    // orig: GiveTheItem_ (pcinvent.c): the item's name by InvName_ (its own once identified)
    public void Gave(GiveResult result, int receiver, InventoryItem held)
    {
        if (_world.Messages is { } messages && _start.ItemKinds is { } kinds && held.Id > 0 && held.Id < kinds.Count)
        {
            var name = System.Text.Encoding.Latin1.GetString(ItemNames.Text(ItemNames.OfInstance(held), kinds[held.Id], held));
            messages.Send([messages.Say.Hand(result, receiver, name)]);
        }
    }

    // an item's name as the member sees it: its own once identified, else the kind's unknown name
    // orig: InvName_ (pccreate.c); C# (ItemNames.OfInstance)
    private string Name(PartyMember member, int slot)
    {
        var item = member.Items[slot];
        if (_start.ItemKinds is not { } kinds || item.Id >= kinds.Count)
        {
            return $"item {item.Id}";
        }
        var bytes = ItemNames.Text(ItemNames.OfInstance(item), kinds[item.Id], item);
        return System.Text.Encoding.Latin1.GetString(bytes);
    }

    // ---- ISheetParty ----

    /// <inheritdoc/>
    public int Count => _world.World.Party.Count;

    /// <inheritdoc/>
    public int Member(int place) => _world.World.Party[place];

    /// <inheritdoc/>
    public bool InPlay(int member) => _world.Creatures[member].InUse != 0;

    /// <inheritdoc/>
    /// <remarks>Other players' portraits remain available for gifts, but only the owner can open their books.</remarks>
    public bool CanShow(int member)
    {
        var c = _world.Creatures[member];
        if (_world.InSession && c.Player != _world.LocalPlayerInPlace)
        {
            return false;
        }
        return c.InUse != 0 && c.Afflictions[Affliction.Charmed] == 0 && c.Afflictions[Affliction.Insane] == 0;
    }

    /// <inheritdoc/>
    public PartyMember Record(int member) => _world.Inventory.Members[member] ?? throw new InvalidOperationException($"member {member} has no record");

    /// <inheritdoc/>
    public Creature Creature(int member) => _world.Creatures[member];

    // ---- ISheetSeams ----

    /// <summary>The sheet's panel around a page (the party's portraits, the tabs, the balls, the step buttons): what the level-up's screens draw around theirs.</summary>
    public IReadOnlyList<ScreenElement> Panel(int member, SheetBook page) => _layout.RisingPanel(this, member, _panel, page);

    /// <summary>The level-up running over the sheet, null none.</summary>
    public LevelUpScreen? Rising { get; set; }

    /// <inheritdoc/>
    // orig: PCLevelUp_ (pccreate.c); the level rules over the walk's member, creature, generator and equipment, its screen over the sheet
    public void LevelUp(int member)
    {
        if (_levelUp?.Invoke() is not { } rules || (rules.Record?.Invoke(member) ?? _world.Inventory.Members[member]) is not { } record)
        {
            Asked.Add($"level up {member}");
            return;
        }
        var extras = rules.Extras?.Invoke();
        var screen = new LevelUpScreen(member, record, _world.Creatures[member], rules.Setup)
        {
            Extras = extras, WithBack = _world.GameRules.IsOn(RuleSets.RuleSwitches.LevelUpBack),
        };
        var levels = new Levels(rules.Tables, _start.SpellPlaces, _spellIndex, _world.Creatures, _world.Random, screen) { GameRules = _world.GameRules };
        var rounds = extras is not null && _world.GameRules.IsOn(RuleSets.RuleSwitches.UntrainedLevelsCounted) ? new TrainingRounds(extras) : null;
        screen.Start(new LevelUp(levels, _world.Inventory.Equipment, _world.Random, screen, screen, _world.SoundCues) { Rounds = rounds, GameRules = _world.GameRules });
        Rising = screen.Done ? null : screen;
    }

    /// <inheritdoc/>
    // orig: Audio__WavePlay_ (audioc.c); sfxHandle[22]
    public void Refuse() => _world.SoundCues.Play(InterfaceSounds.Refuse);

    /// <inheritdoc/>
    // orig: PCMInit_, PCMLoadModel_ (pcmodel.c); C# (MemberModelAnimation) over the member's model's sets and the game's generator
    public MemberModelAnimation? LoadModel(int member) =>
        _start.Members.FirstOrDefault(m => m.Slot == member)?.ModelSets is { Count: > 0 } sets ? new MemberModelAnimation(sets, _world.Random) : null;

    /// <inheritdoc/>
    // orig: PCMChangeModel_ (pcmodel.c); C# (WalkPolymorphSeams.ChangeModel): the member's body in the walk
    public void ChangeModel(int member) => _world.Forms.ChangeModel(member);

    // ---- IItemBoxSeams ----

    /// <inheritdoc/>
    // orig: NetMsg_DROPITEM_ (network.c); the walk's drop (WalkInventory.DropInWorld), at the model's height
    public void Drop(int member, Fight.InventoryItem item) => _world.Inventory.DropInWorld(item.Id, member, lifted: true, item);

    /// <inheritdoc/>
    // orig: GetTextMsg_ (textmsg.c)
    public string? Message(int text) => _start.Texts?.Messages.Message(text);

    /// <inheritdoc/>
    public FontMetrics? PageFont => _start.Texts?.PanelFont;

    /// <inheritdoc/>
    public void PackFull() => Warning?.Invoke(_start.Texts?.Strings.Text(5062) ?? "No room in the pack.");

    // a full part of the map: the warning journalstr[13] above the sheet; none where the walk has no texts (the refusal sound then)
    private Action? FullPartWarning => _start.Texts is { } texts ? () => Warning?.Invoke(texts.Strings.Text(FullMapWarning)) : null;

    /// <summary>Shows a warning above the sheet.</summary>
    public Action<string>? Warning { get; init; }
}
