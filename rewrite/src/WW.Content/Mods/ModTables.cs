namespace WW.Content.Mods;

/// <summary>
/// The tables a mod changes by record and field, with their fields as the readers decode them (<see cref="Records.ItemDatabase"/>,
/// <see cref="Records.MonsterDatabase"/>, <see cref="Records.TreasureListDatabase"/>, <see cref="ExeTables.SpellTableReader"/>,
/// <see cref="ExeTables.CharacterExeTables"/>, <see cref="ExeTables.CreationExeTables"/>). Every byte of a data file's record belongs to a field: the bytes no
/// reader decodes are raw fields named by their offset (<c>raw.0x38</c>), so any change of a record can be written as fields.
/// </summary>
// orig: LoadItems_ (deep6.c), MonRec_Load_ (monster.c), LoadTreasureLists_ (treasure.c); gSpellData (spells.c), _expBase, _skilltable
// (pccreate.c): the layouts the readers decode
public static class ModTables
{
    private const string Exe = "deep6.exe";
    private const int Classes = ExeTables.CharacterExeTables.Classes;

    /// <summary>D6ITEM.DAT's items, numbered from 1 (284 bytes each).</summary>
    public static ModTable Items { get; } = Data("items", "D6ITEM.DAT", 857, 0x11C, new Layout()
        .Text("name", 0x00, 22).Text("unidentifiedName", 0x16, 22)
        .I16("type", 0x2C).I16("subtype", 0x2E).I16("icon", 0x30).I16("weight", 0x32)
        .U8("invokeKind", 0x34).U8("invokeParameter", 0x35).I16("invokeConsumes", 0x36).U8("useMode", 0x3C)
        .Dice("durability", 0x4C).I32("price", 0x58).I16("spell", 0x5C).Dice("charges", 0x60).I32("readTextId", 0x6C).U32("restrictions", 0x70)
        .U8("cursed", 0x74).U8("curseEffect", 0x75).I16("curseTicks", 0x76).U16("reserved96", 0x96).U16("flags", 0x98)
        .I32("range", 0x9C).I32("minimumRange", 0xA0).I32("reservedA4", 0xA4).I16("minimumStrength", 0xA8).I16("ammoType", 0xAA)
        .U8("attackFlags", 0xAC).U8("attackFlags2", 0xAD).Dice("damage", 0xB0).Many("damageExtra", 0xBC, 2, 2, (l, n, at) => l.I16(n, at))
        .Many("specialAttacks", 0xC0, 4, 8, (l, n, at) => l.U8(n + ".type", at).U8(n + ".chance", at + 1).I16(n + ".durationRandom", at + 2).I32(n + ".durationBase", at + 4))
        .Many("resistances", 0xF0, 16, 1, (l, n, at) => l.U8(n, at))
        .I16("enchantment", 0x104).I16("hitBonus", 0x106).I16("penalty", 0x108).I16("armorClass", 0x10A).I16("regeneration", 0x10C).I16("reserved10E", 0x10E)
        .I16("toughness", 0x110).I16("costume", 0x112).I16("model", 0x114).I16("skill", 0x118).U16("allowedEnchantments", 0x11A));

    /// <summary>D6MONS.DAT's monsters, numbered from 1 (340 bytes each).</summary>
    public static ModTable Monsters { get; } = Data("monsters", "D6MONS.DAT", 372, 0x154, new Layout()
        .Text("name", 0x00, 22)
        .I16("creatureClass", 0x16).I16("npcId", 0x18).I16("gender", 0x1A).I16("clan", 0x1C).I16("role", 0x1E).I16("alignment", 0x20).I16("reserved22", 0x22)
        .I16("weight", 0x24).I16("reserved26", 0x26).I32("speed", 0x28).Many("abilities", 0x2C, 8, 2, (l, n, at) => l.I16(n, at))
        .Many("resistances", 0x4C, 16, 2, (l, n, at) => l.I16(n, at)).Dice("hitPoints", 0x6C)
        .I16("reserved78", 0x78).I16("hit", 0x7A).I16("parry", 0x7C).I16("armor", 0x7E).I16("kungFu", 0x80).I16("bloodType", 0x82).I16("npcAnimationA", 0x84)
        .I16("npcAnimationB", 0x86).I16("shadow", 0x88).I16("reach", 0x8A).I16("reserved8C", 0x8C).I16("hitSoundVariant", 0x8E).I16("specialPowerA", 0x90)
        .I16("specialPowerB", 0x92).I32("specialRange", 0x94).I32("modelHeight", 0x98).I32("experience", 0x9C).I16("dropTreasure", 0xA2).I16("carriedTreasure", 0xA4)
        .I16("model", 0xB0).Many("overlays", 0xB2, 5, 2, (l, n, at) => l.I16(n, at))
        .Many("equipment", 0xBC, 16, 4, (l, n, at) => l.U8(n + ".kind", at).U8(n + ".chance", at + 1).I16(n + ".item", at + 2))
        .Many("mana", 0xFC, 6, 2, (l, n, at) => l.I16(n, at)).Many("spells", 0x108, 16, 1, (l, n, at) => l.U8(n, at))
        .U8("meleePercent", 0x118).U8("spellPercent", 0x119).U8("reserved11A", 0x11A).U8("specialAPercent", 0x11B).U8("specialBPercent", 0x11C)
        .U8("stealPercent", 0x11D).U8("reserved120", 0x120).U8("flyPercent", 0x121).I32("attackDelay", 0x128).I32("reserved12C", 0x12C)
        .U8("bodyFlags", 0x130).U8("movementFlags", 0x131).U8("specialFlags", 0x132).Dice("groupSize", 0x13C)
        .I16("companionPercent", 0x148).I16("companionA", 0x14A).I16("companionB", 0x14C).I16("soundRecord", 0x14E));

    /// <summary>D6TRLIST.DAT's treasure lists, numbered from 1 (60 bytes each): a name and ten item ranges.</summary>
    public static ModTable TreasureLists { get; } = Data("treasureLists", "D6TRLIST.DAT", 62, 0x3C, new Layout()
        .Text("name", 0x00, 20).Many("ranges", 0x14, 10, 4, (l, n, at) => l.I16(n + ".first", at).I16(n + ".last", at + 2)));

    /// <summary>The program's spell table (gSpellData), its rows numbered from 1 (48 bytes each).</summary>
    public static ModTable Spells { get; } = new("spells", false, Exe, TablePlace.Program, 0x5D7D80, 1, ExeTables.SpellTableReader.SpellCount, 0x30, new Layout()
        .Text("name", 0x00, 32).I16("id", 0x20).I8("school", 0x22).U8("level", 0x23).U8("slot", 0x24).I16("castTimeMs", 0x26).I16("manaCost", 0x28)
        .U8("needsTarget", 0x2A).U8("flags", 0x2B).U8("targeting", 0x2C).U8("castAnimation", 0x2D).Done(0x30));

    /// <summary>The program's experience table (_expBase), by class 0 to 14 (three words each: the first level's, the growth and its divisor).</summary>
    public static ModTable Experience { get; } = new("experience", true, Exe, TablePlace.Program, 0x5D4858, 0, Classes, 12, new Layout()
        .I32("firstLevel", 0).I32("growth", 4).I32("growthDivisor", 8).Done(12));

    /// <summary>
    /// The program's class skill table (_skilltable), by class 0 to 14: whether the class trains each skill (1) or not (0), by the skill's name. The table is
    /// skill-major (skill * 15 + class), so a class's fields are 15 bytes apart.
    /// </summary>
    public static ModTable ClassSkills { get; } = new("classSkills", true, Exe, TablePlace.Program, 0x5D4CD0, 0, Classes, 1,
        [.. Enum.GetValues<Core.Characters.Skill>().Where(s => s != Core.Characters.Skill.None && (int)s < Core.Characters.PartyMember.SkillCount)
            .Select(s => new ModField(char.ToLowerInvariant(s.ToString()[0]) + s.ToString()[1..], (int)s * Classes, FieldKind.UInt8, 1))]);

    /// <summary>
    /// The shops' first stocks, numbered 1 to 5: the pawn shop's, the dojo's, the magic shop's, the armory's and the shipyard's (each town's shop of a kind
    /// starts from the same list). 256 entries each of an item kind, a pad word and a count; a list ends at its first entry without an item. A shop's stock
    /// is made from it where the game has no stock file of the shop yet (a new game's, or one a mod's first load restocks).
    /// </summary>
    // orig: _gPawnInitInv (townpawn.c), _gDojoInitInv (towndojo.c), _gMageInitInv (townmage.c)
    // orig: _gSmitInitInv (townsmit.c), _gYardInitInv (townyard.c); CreateYardInventory_ stops at a kind of 0
    public static ModTable Shops { get; } = new("shops", false, Exe, TablePlace.Program, 0x5EEA04, 1, 5, 0x800, new Layout()
        .Many("stock", 0, 256, 8, (l, n, at) => l.I16(n + ".item", at).I16(n + ".pad", at + 2).I32(n + ".count", at + 4)).Done(0x800))
    {
        RecordAddresses = [0x5EEA04, 0x5EE1F8, 0x5ED9D8, 0x5D97EC, 0x5EFDD8],
    };

    /// <summary>The stock files' prefix of each shop of <see cref="Shops"/>, by its number less 1 (the file is the prefix and the town's number, D6SMIT01.DAT).</summary>
    public static IReadOnlyList<string> ShopFilePrefixes { get; } = ["D6PAWN", "D6DOJO", "D6MAGE", "D6SMIT", "D6YARD"];

    /// <summary>The stock files of the shops a mod's changes give new first stocks, in every town (D6SMIT00.DAT to D6SMIT02.DAT).</summary>
    public static IReadOnlyList<string> StockFilesOf(IEnumerable<FieldChange> changes) =>
        [.. changes.Where(c => ReferenceEquals(c.Table, Shops)).Select(c => ShopFilePrefixes[c.Record - 1]).Distinct()
            .SelectMany(prefix => Enumerable.Range(0, Towns).Select(town => $"{prefix}{town:00}.DAT"))];

    private const int Towns = 3;

    /// <summary>Every table, in the order the docs list them.</summary>
    public static IReadOnlyList<ModTable> All { get; } = [Items, Monsters, TreasureLists, Spells, Shops, Experience, ClassSkills];

    /// <summary>The table of a name, or null.</summary>
    public static ModTable? Find(string name) => All.FirstOrDefault(t => t.Name == name);

    // a data file's table: its records after the header record, every byte a field
    private static ModTable Data(string name, string file, int count, int size, Layout layout) =>
        new(name, false, file, TablePlace.DataFile, 0, 1, count, size, layout.Done(size));

    // the fields of a record as they are added, in order of offset; Done fills each gap with a raw field
    // new: not in the original; the readers' layouts written once as fields
    private sealed class Layout
    {
        private readonly List<ModField> _fields = [];

        public Layout I8(string name, int at) => Add(name, at, FieldKind.Int8, 1);

        public Layout U8(string name, int at) => Add(name, at, FieldKind.UInt8, 1);

        public Layout I16(string name, int at) => Add(name, at, FieldKind.Int16, 2);

        public Layout U16(string name, int at) => Add(name, at, FieldKind.UInt16, 2);

        public Layout I32(string name, int at) => Add(name, at, FieldKind.Int32, 4);

        public Layout U32(string name, int at) => Add(name, at, FieldKind.UInt32, 4);

        public Layout Text(string name, int at, int size) => Add(name, at, FieldKind.Text, size);

        // a dice triple: count, sides, bonus (FixedRecordFile.ReadDice)
        public Layout Dice(string name, int at) => I32(name + ".count", at).I32(name + ".sides", at + 4).I32(name + ".bonus", at + 8);

        // count elements of size bytes, each named "name.i" and laid out by element
        public Layout Many(string name, int at, int count, int size, Func<Layout, string, int, Layout> element)
        {
            for (var i = 0; i < count; i++)
            {
                element(this, $"{name}.{i}", at + i * size);
            }
            return this;
        }

        private Layout Add(string name, int at, FieldKind kind, int size)
        {
            _fields.Add(new ModField(name, at, kind, size));
            return this;
        }

        // the fields with every byte of a record of size bytes no field covers in a raw field of its own ("raw.0x38")
        public IReadOnlyList<ModField> Done(int size)
        {
            var fields = new List<ModField>();
            var at = 0;
            foreach (var field in _fields.OrderBy(f => f.Offset).Append(new ModField("", size, FieldKind.Raw, 0)))
            {
                if (field.Offset < at)
                {
                    throw new InvalidOperationException($"field {field.Name} overlaps the one before it");
                }
                if (field.Offset > at)
                {
                    fields.Add(new ModField($"raw.0x{at:x2}", at, FieldKind.Raw, field.Offset - at));
                }
                if (field.Size > 0)
                {
                    fields.Add(field);
                }
                at = field.Offset + field.Size;
            }
            return fields;
        }
    }
}
