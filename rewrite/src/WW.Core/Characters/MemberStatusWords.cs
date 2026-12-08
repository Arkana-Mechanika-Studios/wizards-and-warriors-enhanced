using WW.Core.Creatures;

namespace WW.Core.Characters;

/// <summary>
/// The member record's words from pc +0x1A0 to +0x1E3, kept once, as the original's memory has them: sixteen affliction words
/// (pc +0x1A0, four bytes each) and six mana words (pc +0x1D8, two bytes each). The two overlap: affliction 14 is mana 0 (low half)
/// and mana 1 (high half), affliction 15 is mana 2 and mana 3; mana 4 and 5 lie past the afflictions.
/// The fight's afflictions on a member and its spell casting's mana are therefore one state, read and written through
/// <see cref="Afflictions"/> and <see cref="Mana"/> (the recording, frame 284, shows them kept apart).
/// </summary>
// orig: _pc (d6glob.c); the record's words at +0x1A0 and +0x1D8; tests: CreatureFieldAliasTests, the fight's function tests, WorldMoveOracleTests
// orig: MonsterAffli_ (combat.c), OpSpell_ (combat.c)
// the first writes a member's afflictions with the table's, the second spends its mana
public sealed class MemberStatusWords
{
    /// <summary>How many affliction words the record keeps.</summary>
    public const int AfflictionCount = 16;
    /// <summary>How many mana words (one per school) the record keeps.</summary>
    public const int ManaCount = 6;
    /// <summary>The affliction word mana 0 begins in: (0x1D8 - 0x1A0) / 4.</summary>
    public const int FirstManaWord = 14;

    // the 68 bytes as 17 dwords: 0..15 the afflictions, 14..16 the mana words two by two
    private readonly int[] _words = new int[FirstManaWord + ManaCount / 2];

    /// <summary>Makes the record's words, all 0, with their two views.</summary>
    public MemberStatusWords()
    {
        Afflictions = new AfflictionWords(_words);
        Mana = new ManaWords(_words);
    }

    /// <summary>The sixteen affliction words (pc +0x1A0).</summary>
    public AfflictionWords Afflictions { get; }

    /// <summary>The six mana words (pc +0x1D8).</summary>
    public ManaWords Mana { get; }
}

/// <summary>
/// Sixteen affliction words, one per <see cref="Affliction"/>: a member's are a view of <see cref="MemberStatusWords"/> (words 14 and 15 are its mana
/// words); a creature's are its own (+0x214).
/// </summary>
// orig: _pc (d6glob.c); the record's words at +0x1A0; _gMonster (d6glob.c); the creature's words at +0x214; tests: CreatureFieldAliasTests
public sealed class AfflictionWords
{
    private readonly int[] _words;

    internal AfflictionWords(int[] words) => _words = words;

    /// <summary>Makes sixteen words of its own, all 0 (a creature's).</summary>
    public AfflictionWords() : this(new int[MemberStatusWords.AfflictionCount])
    {
    }

    /// <summary>How many affliction words there are.</summary>
    public int Length => MemberStatusWords.AfflictionCount;

    /// <summary>The word of an affliction.</summary>
    public ref int this[Affliction kind] => ref this[(int)kind];

    /// <summary>The word of an affliction by its number, 0 to 15 (a loop's index, the original's slot argument).</summary>
    public ref int this[int kind] => ref _words[Checked(kind)];

    /// <summary>The same, for a <see langword="uint"/> index (the function tests' loops count from 0u).</summary>
    public ref int this[uint kind] => ref this[kind <= int.MaxValue ? (int)kind : -1];

    /// <summary>Sets the first <paramref name="count"/> words to 0 (all sixteen by default).</summary>
    public void Clear(int count = MemberStatusWords.AfflictionCount) => Array.Clear(_words, 0, Checked(count - 1) + 1);

    /// <summary>The sixteen words, read only.</summary>
    public ReadOnlySpan<int> AsSpan() => _words.AsSpan(0, MemberStatusWords.AfflictionCount);

    private static int Checked(int kind) =>
        (uint)kind < MemberStatusWords.AfflictionCount ? kind : throw new IndexOutOfRangeException($"affliction {kind}");
}

/// <summary>A member's six mana words, one per school, a view of <see cref="MemberStatusWords"/>: schools 0 to 3 are its affliction words 14 and 15.</summary>
// orig: _pc (d6glob.c); the record's words at +0x1D8; tests: CreatureFieldAliasTests
public sealed class ManaWords
{
    private readonly int[] _words;

    internal ManaWords(int[] words) => _words = words;

    /// <summary>How many schools there are.</summary>
    public int Length => MemberStatusWords.ManaCount;

    /// <summary>The mana of a school, 0 to 5: the low half of its dword for an even school, the high half for an odd one (little-endian).</summary>
    public short this[int school]
    {
        get => (short)(_words[Word(school)] >> Shift(school));
        set
        {
            var word = Word(school);
            var shift = Shift(school);
            _words[word] = (int)(((uint)_words[word] & ~(0xFFFFu << shift)) | ((uint)(ushort)value << shift));
        }
    }

    /// <summary>The same, for a <see langword="uint"/> index (the function tests' loops count from 0u).</summary>
    public short this[uint school]
    {
        get => this[school <= int.MaxValue ? (int)school : -1];
        set => this[school <= int.MaxValue ? (int)school : -1] = value;
    }

    private static int Word(int school) =>
        (uint)school < MemberStatusWords.ManaCount ? MemberStatusWords.FirstManaWord + school / 2 : throw new IndexOutOfRangeException($"school {school}");

    private static int Shift(int school) => 16 * (school & 1);
}
