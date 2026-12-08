using WW.Core.Characters;

namespace WW.Content.ExeTables;

/// <summary>Party creation's tables inside deep6.exe: heights and weights, the abilities' ranks by role, the race's and sex's bonuses, the likenesses, the role's skills.</summary>
// orig: _CharHtWt, _RoleAbilRank, _ClanAbil, _GendAbil, _picPort
// orig: _skilltable (pccreate.c)
// orig: CreateChar_ (pccreate.c); its double; the original reads them as memory
public static class CreationExeTables
{
    private const uint CharHtWt = 0x5D4BB8, RoleAbilRank = 0x5D494C, ClanAbil = 0x5D49C4, GendAbil = 0x5D490C, PicPort = 0x5D5110, SkillTable = 0x5D4CD0, ScaleFactor = 0x5C41BF;
    private const int Sexes = 2, Abilities = 8, HeightWeightBytes = 8, BonusBytes = 4;

    /// <summary>All of them.</summary>
    public static CreationTables Read(ExeImage exe)
    {
        var races = CharacterExeTables.Races;
        var bodies = exe.ReaderAt(CharHtWt, races * Sexes * HeightWeightBytes);
        var heights = new short[races * Sexes];
        var weights = new short[races * Sexes];
        for (var i = 0; i < heights.Length; i++)
        {
            heights[i] = (short)bodies.ReadInt32();
            weights[i] = bodies.ReadInt16();
            bodies.Skip(2);
        }
        var ranks = exe.Bytes(RoleAbilRank, CharacterExeTables.Roles * Abilities).ToArray();
        var likeness = exe.ReaderAt(PicPort, races * Sexes * 4);
        var firsts = new short[races * Sexes];
        var counts = new short[races * Sexes];
        for (var i = 0; i < firsts.Length; i++)
        {
            firsts[i] = likeness.ReadInt16();
            counts[i] = likeness.ReadInt16();
        }
        var skills = exe.Bytes(SkillTable, (PartyMember.SkillCount) * CharacterExeTables.Roles).ToArray();
        return new CreationTables(heights, weights, ranks, Bonuses(exe, ClanAbil, races), Bonuses(exe, GendAbil, Sexes), firsts, counts, skills,
            BitConverter.ToDouble(exe.Bytes(ScaleFactor, sizeof(double))));
    }

    // a table of [n][8] bonuses, each the first word of a 4-byte pair
    private static short[] Bonuses(ExeImage exe, uint at, int rows)
    {
        var r = exe.ReaderAt(at, rows * Abilities * BonusBytes);
        var bonus = new short[rows * Abilities];
        for (var i = 0; i < bonus.Length; i++)
        {
            bonus[i] = r.ReadInt16();
            r.Skip(2);
        }
        return bonus;
    }
}
