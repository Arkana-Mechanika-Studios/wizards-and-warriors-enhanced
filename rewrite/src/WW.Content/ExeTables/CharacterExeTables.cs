using WW.Core.Characters;

namespace WW.Content.ExeTables;

/// <summary>The advancement rules' tables inside deep6.exe: experience per level, hit dice, race resistances, role minimums, school abilities, trait prices.</summary>
// orig: _expBase, _roleMinAbil, _CharHD, _ClanResist (pccreate.c), _epowerPrice (towntmpl.c)
// the original reads them as memory
// orig: SpellLevelGain_ (pccreate.c); the schools' abilities
public static class CharacterExeTables
{
    /// <summary>The races, roles, schools and priced traits the tables hold.</summary>
    public const int Races = 10, Classes = 15, Roles = 15, Schools = 6, Traits = 66;

    private const uint ExpBase = 0x5D4858, RoleMinAbil = 0x5D4B40, CharHd = 0x5D4C58, ClanResist = 0x5D4EC0, SchoolAbility = 0x5D50A0, EpowerPrice = 0x5ED018;
    private const int Abilities = 8, Resistances = 16;

    /// <summary>All of them.</summary>
    public static CharacterTables Read(ExeImage exe)
    {
        var exp = Ints(exe, ExpBase, 3 * Classes);
        var hd = Ints(exe, CharHd, 2 * Classes);
        var resist = exe.ReaderAt(ClanResist, Races * Resistances * 2);
        var clan = Enumerable.Range(0, Races).Select(_ => Enumerable.Range(0, Resistances).Select(_ => resist.ReadInt16()).ToArray()).ToArray();
        var mins = exe.Bytes(RoleMinAbil, Roles * Abilities).ToArray();
        var roles = Enumerable.Range(0, Roles).Select(r => mins.AsSpan(r * Abilities, Abilities).ToArray()).ToArray();
        var schools = exe.ReaderAt(SchoolAbility, Schools * 2);
        var schoolAbility = Enumerable.Range(0, Schools).Select(_ => schools.ReadInt16()).ToArray();
        return new CharacterTables(
            Every(exp, 3, 0), Every(exp, 3, 1), Every(exp, 3, 2), Every(hd, 2, 0), Every(hd, 2, 1), clan, roles, schoolAbility, Ints(exe, EpowerPrice, Traits));
    }

    private static int[] Ints(ExeImage exe, uint at, int count)
    {
        var r = exe.ReaderAt(at, count * 4);
        return Enumerable.Range(0, count).Select(_ => r.ReadInt32()).ToArray();
    }

    private static int[] Every(int[] values, int stride, int first) => Enumerable.Range(0, values.Length / stride).Select(i => values[i * stride + first]).ToArray();
}
