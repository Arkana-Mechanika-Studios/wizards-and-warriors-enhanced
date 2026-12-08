namespace WW.Content.ExeTables;

/// <summary>The magic school whose points pay for a spell and whose spellbook page lists it.</summary>
// orig: gSpellData (spells.c); the school field, names follow the spellbook pages (SDK effects.md section 1)
public enum SpellSchool : sbyte
{
    /// <summary>Not in any school (ids 1 and 101 in the shipped table): no mana pool, no spellbook page.</summary>
    None = -1,

    /// <summary>Spirit magic.</summary>
    Spirit = 0,

    /// <summary>Sun magic.</summary>
    Sun = 1,

    /// <summary>Moon magic.</summary>
    Moon = 2,

    /// <summary>Vine magic.</summary>
    Vine = 3,

    /// <summary>Stone magic.</summary>
    Stone = 4,

    /// <summary>Fiend magic.</summary>
    Fiend = 5,
}

/// <summary>What an ally's or monster's AI uses a spell for (decides its target); the player's spellbook does not care.</summary>
// orig: gSpellData (spells.c), AllySpellAIFindTarget_ (monster.c); the byte at +0x2C, names from the SDK table, 6 of them UNCERTAIN
public enum SpellTargeting : byte
{
    /// <summary>Hurts a foe (0 and 1 both).</summary>
    HostileA = 0,

    /// <summary>Hurts a foe (second code, same use as <see cref="HostileA"/>).</summary>
    HostileB = 1,

    /// <summary>Heals a friend.</summary>
    Heal = 2,

    /// <summary>Cures an affliction of a friend.</summary>
    Cure = 3,

    /// <summary>Buffs a friend.</summary>
    Buff = 4,

    /// <summary>Resurrects a friend; the only kind that may target the dead.</summary>
    Resurrect = 5,

    /// <summary>Works on any living creature (mind spells).</summary>
    Mind = 6,

    /// <summary>Utility: self or area.</summary>
    Utility = 7,

    /// <summary>Artifact spell: self or area.</summary>
    Artifact = 8,

    /// <summary>Trap or lock spell: self or area.</summary>
    TrapOrLock = 9,
}

/// <summary>One row of the compiled spell table.</summary>
/// <param name="InitialName">The name in the EXE; the game overwrites it at start with string 9000 + id - 1 of D6STRING.DAT.</param>
/// <param name="Id">The external spell id (1..105) that items, monsters, tomes and scripts use; the table is not in id order.</param>
/// <param name="School">Which school pays for it.</param>
/// <param name="Level">Spell level 1..7 (also the index into the known-spell bits).</param>
/// <param name="Slot">Position within the level's spellbook page, 1-based.</param>
/// <param name="CastTimeMs">Recovery time in milliseconds after casting (1000 * level; summons 4000 and 7000).</param>
/// <param name="ManaCost">Points taken from the school's pool (10/20/30/40/50/75/100 by level; level 1 also 40).</param>
/// <param name="NeedsTarget">0 = self or party, 1 = needs a target, 2 = only Spirit Eye (meaning unknown, UNCERTAIN).</param>
/// <param name="Flags">Bit 0 = needs a clear line to the target; when confused underwater: bit 1 = fizzles, bit 2 = hits the caster.</param>
/// <param name="Targeting">How an AI picks the spell's target.</param>
/// <param name="CastAnimation">The caster's animation sequence: 100, 102 or 103.</param>
// orig: gSpellData (spells.c); layout in the SDK (effects.md section 1) and SPELLDATA
public sealed record SpellRecord(
    string InitialName,
    short Id,
    SpellSchool School,
    byte Level,
    byte Slot,
    short CastTimeMs,
    short ManaCost,
    byte NeedsTarget,
    byte Flags,
    SpellTargeting Targeting,
    byte CastAnimation)
{
    /// <summary>Bit of <see cref="Flags"/>: a bolt that needs a clear line to its target.</summary>
    public const byte NeedsLineOfSight = 1;

    /// <summary>True when the spell needs a clear line of sight.</summary>
    public bool RequiresLineOfSight => (Flags & NeedsLineOfSight) != 0;
}

/// <summary>Reader of the compiled spell table.</summary>
// orig: ItemSpell_ (combat.c), InitSpells_ (spells.c); ItemSpell_ maps an external id to the row, InitSpells_ builds gSpellIndex from the rows
public static class SpellTableReader
{
    /// <summary>Number of rows in the shipped table.</summary>
    public const int SpellCount = 105;

    private const uint TableAddress = 0x5D7D80;
    private const int RecordSize = 0x30;
    private const int NameSize = 32;

    /// <summary>
    /// Reads all rows. Checks what the game relies on: ids are a permutation of 1..105, and the two unused bytes of each row
    /// (+0x25 and +0x2E..0x2F) are zero, so no stored byte is left undecoded.
    /// </summary>
    public static IReadOnlyList<SpellRecord> Read(ExeImage exe)
    {
        var r = exe.ReaderAt(TableAddress, SpellCount * RecordSize);
        var rows = new SpellRecord[SpellCount];
        for (var i = 0; i < SpellCount; i++)
        {
            var name = r.ReadFixedString(NameSize);
            var id = r.ReadInt16();
            var school = (SpellSchool)r.ReadSByte();
            var level = r.ReadByte();
            var slot = r.ReadByte();
            RequireZero(r, r.ReadByte(), i, "byte +0x25");
            var castTime = r.ReadInt16();
            var mana = r.ReadInt16();
            var needsTarget = r.ReadByte();
            var flags = r.ReadByte();
            var targeting = (SpellTargeting)r.ReadByte();
            var animation = r.ReadByte();
            RequireZero(r, r.ReadInt16(), i, "padding word +0x2E");
            rows[i] = new SpellRecord(name, id, school, level, slot, castTime, mana, needsTarget, flags, targeting, animation);
        }
        if (!rows.Select(s => (int)s.Id).Order().SequenceEqual(Enumerable.Range(1, SpellCount)))
        {
            throw r.Fail("spell ids are not a permutation of 1..105");
        }
        return rows;
    }

    private static void RequireZero(ByteReader r, int value, int row, string what)
    {
        if (value != 0)
        {
            throw r.Fail($"spell row {row}: {what} is {value}, expected 0");
        }
    }
}
