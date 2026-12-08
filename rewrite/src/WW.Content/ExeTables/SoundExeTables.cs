using WW.Core.Fight;

namespace WW.Content.ExeTables;

/// <summary>The sound tables of the fight, from the EXE's data: the hits' sounds by what is hit, the blows on armour, the spells' hits (sound list numbers).</summary>
// orig: _hitASfx, _hitGSfx, _hitSSfx, _hitMSfx, _hitPSfx, _armorSfx (combat.c)
public static class SoundExeTables
{
    private const uint Hit = 0x5D92AC, HitGhost = 0x5D92D4, HitStone = 0x5D92E0, MagicHit = 0x5D92EC, HitPunch = 0x5D9300, Armor = 0x5D930C;

    /// <summary>The fight's sound tables.</summary>
    public static FightSounds Fight(ExeImage exe) =>
        new(Ints(exe, Hit, 10), Ints(exe, HitStone, 3), Ints(exe, HitGhost, 3), Ints(exe, HitPunch, 3), Ints(exe, Armor, 9)) { MagicHit = Ints(exe, MagicHit, 5) };

    private static int[] Ints(ExeImage exe, uint at, int count)
    {
        var r = exe.ReaderAt(at, 4 * count);
        return [.. Enumerable.Range(0, count).Select(_ => r.ReadInt32())];
    }
}
