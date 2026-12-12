using WW.Content.ExeTables;
using WW.Content.Records;
using WW.Content.Screens;
using WW.Content.Text;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.Core.Text;
using WW.Runner.Assets;

namespace WW.Runner.Screens;

/// <summary>
/// What party creation needs of the player's files, read once: the advancement and creation tables of the EXE, the item kinds and their icons, the
/// spell table with its names, the texts, the spell mask and the panel's font. It makes a creation's rules over a generator.
/// </summary>
/// <param name="Characters">The advancement tables.</param>
/// <param name="Creation">The creation tables.</param>
/// <param name="ItemKinds">The item kinds.</param>
/// <param name="Icons">The items' icon sizes (a new item's place in the pack).</param>
/// <param name="Spells">The spell table's rows.</param>
/// <param name="SpellName">A row's name.</param>
/// <param name="Texts">The requests' texts.</param>
/// <param name="Layout">The classic layout.</param>
/// <param name="InnTexts">The inn's warnings.</param>
// orig: InitStuff_ (deep6.c), LoadItems_ (deep6.c), LoadStrings_ (d6string.c)
// orig: LoadSpellPage_ (pcstatus.c): the files
// creation reads; new: one composition of the rules (the walk's WalkInventory and Levels are built over a world)
public sealed record CreationContent(CharacterTables Characters, CreationTables Creation, IReadOnlyList<ItemKind> ItemKinds, IReadOnlyList<IconSize> Icons,
    IReadOnlyList<SpellPlace> Spells, Func<int, string> SpellName, CreationTexts Texts, ICreationLayout Layout, InnTexts InnTexts)
{
    private const string ExeName = "deep6.exe", ItemFile = "D6ITEM.DAT";
    private const int SpellNames = 9000;                // LoadStrings_: string 9000 + id - 1 names a spell
    private const int SpokeStrings = 5000;              // spokestr[n] is string 5000 + n (SaveLoadScreen)

    /// <summary>The spells by school, level and slot.</summary>
    public SpellIndex Index { get; } = SpellIndex.Of(Spells);

    /// <summary>The spell table's rows as the spell book reads them (the town's sheet).</summary>
    public IReadOnlyList<SpellFacts> SpellRows { get; init; } = [];

    /// <summary>The panel's small font (a building's answer lines).</summary>
    public FontMetrics? PanelFont { get; init; }

    /// <summary>The numbered messages (TEXTPAK.000): an item's text page reads them.</summary>
    public TextPak? Messages { get; init; }

    /// <summary>The dialog window's font (font 12): the building's lines are broken by its widths.</summary>
    public FontMetrics? DialogFont { get; init; }

    /// <summary>The member sheet's classic layout (the town's sheet).</summary>
    public ISheetLayout? SheetLayout { get; init; }

    /// <summary>The game's strings (the town's screens' values).</summary>
    public StringTable Strings { get; init; } = new([], []);

    /// <summary>The rename's title (<c>spokestr[66]</c>).</summary>
    public string RenameTitle { get; init; } = "";

    /// <summary>The delete's texts (<c>pccrstr</c> 85, 14, 86): an item bound to the member, the question, the gold handed on.</summary>
    public (string Bound, string Question, string GoldHandedOn) DeleteTexts { get; init; } = ("", "", "");

    /// <summary>Reads creation's content from the game's files.</summary>
    public static CreationContent Load(IGameFiles files)
    {
        var exe = files.Read(ExeName);
        var image = ExeImage.Open(exe);
        var tables = GameExeTables.Read(exe);
        var strings = TextReaders.ReadStrings(files.Read(TextReaders.StringFile));
        var spells = ItemExeTables.SpellPlaces(tables.Spells);
        var mask = IndexedPictureReader.Read(files.Read(IndexedPictureReader.SpellMaskFile), IndexedPictureReader.SpellMaskFile);
        var font = TextReaders.ReadFont(files.Read(TextReaders.PanelFontFile), TextReaders.PanelFontFile);
        return new CreationContent(CharacterExeTables.Read(image), CreationExeTables.Read(image), ItemRulesReader.Read(files.Read(ItemFile)), ItemExeTables.IconSizes(image),
            spells, row => strings.Text(SpellNames + spells[row].Id - 1), CreationTexts.From(strings.Text),
            new ClassicCreationLayout(new ClassicSheetLayout(mask, font), font.StrWidth), InnTexts.From(strings.Text))
        {
            SpellRows = [.. tables.Spells.Select(s => new SpellFacts(s.Id, s.Level, s.Flags) { School = (sbyte)s.School, ManaCost = s.ManaCost, Targeting = (byte)s.Targeting, NeedsTarget = s.NeedsTarget })],
            SheetLayout = new ClassicSheetLayout(mask, font),
            PanelFont = font,
            Messages = TextReaders.ReadMessages(files.Read(TextReaders.MessageFile)),
            DialogFont = TextReaders.ReadFont(files.Read(TextReaders.DialogFontFile), TextReaders.DialogFontFile),
            Strings = strings,
            RenameTitle = strings.Text(SpokeStrings + 66),
            DeleteTexts = (strings.Text(CreationTexts.First + 85), strings.Text(CreationTexts.First + 14), strings.Text(CreationTexts.First + 86)),
        };
    }

    /// <summary>Creation's rules over a generator: the level rules, the item maker, the equipment and the pack's rules of a member outside the world.</summary>
    public NewMember Rules(GameRandom random)
    {
        var (equipment, inventory) = Items(random);
        var levels = Levels(random);
        return new NewMember(Characters, Creation, levels, equipment, inventory, random);
    }

    /// <summary>The level, spell and trait rules of members outside the world (a building's guildmaster).</summary>
    public Levels Levels(GameRandom random) => new(Characters, Spells, Index, new CreatureTable(), random, new OutsideTheWorld());

    /// <summary>The pack's rules of members outside the world (the inn's gold pooled).</summary>
    public Inventory Inventory(GameRandom random) => Items(random).Inventory;

    /// <summary>The item maker's equipment and pack rules of members outside the world (the town's sheet).</summary>
    public (Equipment Equipment, Inventory Inventory) Items(GameRandom random)
    {
        var maker = Maker(random);
        // a town's use rules know the spells (a guild's wand of a spell: ItemIsRestricted_ asks ItemSpell_ and SpellLevelTest_)
        var spells = new TownSpells(SpellRows, Levels(random));
        var equipment = new Equipment(maker, Icons, Spells, spells, spells);
        return (equipment, new Inventory(maker, equipment, Icons, [], null, random, new OutsideTheWorld()));
    }

    /// <summary>The item maker of members outside the world, its dice drawn from <paramref name="random"/>.</summary>
    public ItemMaker Maker(GameRandom random) => new(ItemKinds, dice => dice.Roll(random));

    // the spells' two rules the town's use rules need: an item's spell row (no error line in a town) and the level the member can learn in a school
    // new: the town's spell seams, over the shared rules
    private sealed class TownSpells(IReadOnlyList<Core.Fight.SpellFacts> rows, Levels levels) : IItemSpellIndex, IItemSpellSeams
    {
        // orig: ItemSpell_ (combat.c); C#: SpellRules.ItemSpellRow
        public int ItemSpell(int id) => Core.Fight.SpellRules.ItemSpellRow(rows, id);

        // orig: SpellLevelTest_ (pccreate.c); C#: Levels.SpellLevel (a school is always given here)
        public int HighestSpellLevel(PartyMember member) => 0;

        // orig: SpellLevelTest_ (pccreate.c); C#: Levels.SpellLevel
        public int HighestSpellLevel(PartyMember member, int school) => levels.SpellLevel(member, school);
    }

    /// <summary>
    /// A creation for roster slot <paramref name="slot"/> in town <paramref name="town"/>, its rolls drawn from <paramref name="random"/>, for a game of
    /// <paramref name="gameRules"/> (none: Classic).
    /// </summary>
    public PartyCreation Begin(GameRandom random, IRequestLayout requests, int slot, int town, SoundCues? sounds = null, Core.RuleSets.GameRules? gameRules = null) =>
        new(Rules(random), Layout, requests, Texts, Index, Spells, SpellName, slot, town, sounds) { GameRules = gameRules ?? Core.RuleSets.GameRules.Classic };

    // the seams of rules a member outside the world never reaches: a member's number is none, nothing is in a world
    // new: the rules' seams outside the world, no original counterpart
    private sealed class OutsideTheWorld : ILevelSeams, IInventorySeams
    {
        private static InvalidOperationException Never() => new("party creation reached a rule of the world");

        // gPCStatusFlag: 0 in the town, where creation runs
        public int StatusFlag => 0;

        public void SendHitPoints(int member, int gain) => throw Never();

        public void HitPointsLine(int gain) => throw Never();

        // orig: NetMsg_PCITEM_ (network.c): the other players told; single play, and the town's sheet reaches it (an item given): nothing
        public void TellItem(int member, int slot)
        {
        }

        public void DropInWorld(int kind, int member, bool lifted, InventoryItem item) => throw Never();

        public bool LocalPlayerInWorld() => throw Never();

        public bool KeepsSheet(int member) => throw Never();

        public void CopyArmorToCreature(int member, short armorClass, short shieldRating) => throw Never();

        public void ResetWeaponObject(int member, int kind) => throw Never();

        public void DetachItemObject(int member, int place) => throw Never();

        public void Redress(int member) => throw Never();
    }
}
