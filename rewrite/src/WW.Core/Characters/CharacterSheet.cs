using WW.Core.Creatures;

namespace WW.Core.Characters;

/// <summary>
/// The character sheet's derived values that the fight asks: whether a member has a trait (and may use it now), the highest level in a kind of role, how the load weighs.
/// </summary>
// orig: HasTrait_ (pcskill.c), OKHasTrait_ (pcskill.c), ClassExpLevel_ (pccreate.c), EncumberClass_ (pcinvent.c);
// as the original behaves; tests: WW.FunctionTests SheetAdapters
public sealed class CharacterSheet(CreatureTable table, Party party) : ITraitQueries
{
    /// <summary>The kinds of role <see cref="ClassLevel"/> asks about: the mage line, the fighters and the rest; any other kind means every role.</summary>
    public const int MageRoles = 8, FighterRoles = 3, OtherRoles = 1;

    /// <summary>The highest slot the trait tests accept: the six members and slot 6, whose "record" is the bytes after the party's.</summary>
    private const int LastTraitSlot = 6;
    private const double LoadScale = 1.33;

    /// <summary>Whether the creature in a slot is a member in play with the trait, whatever its state.</summary>
    // orig: HasTrait_ (pcskill.c); as the original behaves
    // C: the slot test is 0 <= mon <= 6, so slot 6 (a creature) reads the trait words past the six records (Party.WordsPastRecords)
    public bool HasTrait(int mon, int trait) => mon is >= 0 and <= LastTraitSlot && table[mon].InUse != 0 && TraitBit(mon, trait);

    /// <summary>Whether the creature in a slot is a member in play, not dying or dead, with the trait.</summary>
    // orig: OKHasTrait_ (pcskill.c); as the original behaves
    public bool TraitUsable(int mon, int trait) => mon is >= 0 and <= LastTraitSlot && table[mon].InUse != 0 && table[mon].DeathState == 0 && TraitBit(mon, trait);

    // orig: HasTrait_ (pcskill.c); the word pc[mon] +0x190 + (trait >> 5) * 4, its bit trait & 31; the trait is unsigned (shr)
    private bool TraitBit(int mon, int trait)
    {
        var word = (uint)trait >> 5;
        var words = mon < Party.Size ? party[mon]!.TraitWords : party.WordsPastRecords;
        return (words[word] & (1u << (trait & 31))) != 0;
    }

    /// <summary>
    /// The highest level among the roles of a kind: the mage line (the member's own level counts whole for class 8, half otherwise; the other roles
    /// of the line count half), the fighters (classes 3, 5, 8, 10, 12 count their own level), the rest (every class but 0, 3 and 8 counts its own level), or any role.
    /// </summary>
    // orig: ClassExpLevel_ (pccreate.c); checked against the original
    // C: the own level is a signed word halved toward zero; the role levels are unsigned bytes, halved
    public static int ClassLevel(PartyMember member, int kind)
    {
        switch (kind)
        {
            case MageRoles:
            {
                var level = member.ClassCode == 8 ? member.Level : member.Level / 2;
                level = Higher(level, member.RoleLevels[8]);
                foreach (var r in MageHalfRoles)
                {
                    level = Higher(level, member.RoleLevels[r] / 2);
                }
                return level;
            }
            case FighterRoles:
                return Highest(member, FighterClasses.Contains(member.ClassCode) ? member.Level : 0, FighterClasses);
            case OtherRoles:
                return Highest(member, OtherClasses.Contains(member.ClassCode) ? member.Level : 0, OtherClasses);
            default:
                return Highest(member, member.Level, AllRoles);
        }
    }

    /// <summary>The burden of the load, a penalty the fight subtracts: 0 while the load is within the capacity, 1 up to 1.33 times it, 2 above. (Items part 2: the names were swapped and this line said the reverse; the offsets, and so the numbers, were right.)</summary>
    // orig: EncumberClass_ (pcinvent.c); as the original behaves
    // C: fild capacity (+0xFA); fmul qword 1.33; fild carried (+0xFC); fcompp: the product stays in the register, a double at the game's 53 bits
    public static int Encumbrance(PartyMember member)
    {
        if (member.Capacity >= member.Carried)
        {
            return 0;
        }
        return member.Carried < member.Capacity * LoadScale ? 1 : 2;
    }

    // orig: ClassExpLevel_ (pccreate.c); each "if (RL(i) > level) level = RL(i)" in its order
    private static int Highest(PartyMember member, int level, ReadOnlySpan<short> roles)
    {
        foreach (var r in roles)
        {
            level = Higher(level, member.RoleLevels[r]);
        }
        return level;
    }

    // one "if (RL(i) > level) level = RL(i)"
    private static int Higher(int level, int role) => role > level ? role : level;

    private static ReadOnlySpan<int> MageHalfRoles => [0, 4, 6, 7, 10, 9, 12, 13, 14];
    private static ReadOnlySpan<short> FighterClasses => [3, 5, 8, 10, 12];
    private static ReadOnlySpan<short> OtherClasses => [1, 2, 4, 5, 6, 7, 9, 10, 11, 12, 13, 14];
    private static ReadOnlySpan<short> AllRoles => [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14];
}
