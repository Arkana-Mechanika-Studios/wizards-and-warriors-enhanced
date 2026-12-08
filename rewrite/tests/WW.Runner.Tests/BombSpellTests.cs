using WW.Core.Creatures;
using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>A bomb's spell lands at the bomb's place: the area spell of a fire bomb hurts the creatures round the point it is given, with no creature standing there.</summary>
public sealed class BombSpellTests
{
    private const int FireBombEffect = 31;       // SpellEffect.FireBomb: the spell table's id

    [Fact]
    public void ABombsAreaSpellHurtsTheCreaturesRoundItsPlace()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var start = LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game));
        var fireBomb = start.Game.Spells.ToList().FindIndex(s => s.Id == FireBombEffect);
        Assert.True(fireBomb >= 0, "the spell table has no fire bomb");
        var world = new WalkGame(start).World;
        var table = world.Creatures;
        var victim = Enumerable.Range(6, table.Count - 6).Where(s => table[s].InUse != 0 && table[s].MaxHitPoints > 0 && table[s].DeathState == 0).Select(s => (int?)s).FirstOrDefault();
        Assert.NotNull(victim);
        var slot = victim.Value;
        var place = world.World.CreatureObjects[slot].CollisionBase;
        var before = table[slot].HitPoints;
        // the bomb's place is the creature's own, so the creature is in the radius; no creature stands at the place's number
        world.Deeds.SpellHitsAt(fireBomb, -1, slot, place);
        Assert.True(table[slot].HitPoints < before || table[slot].DeathState != 0, "the fire bomb's area spell did not reach the creature");
    }
}
