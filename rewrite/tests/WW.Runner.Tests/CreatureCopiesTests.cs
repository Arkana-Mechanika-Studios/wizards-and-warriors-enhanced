using WW.Runner.Assets;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>A member's creature takes what the sheet changes: a drained ability (any of the eight scores at +0x1CC) and the armour class and shield rating of a worn change.</summary>
public sealed class CreatureCopiesTests
{
    [Fact]
    public void AMembersCreatureTakesADrainedAbilityAndTheArmour()
    {
        if (WalkGameTests.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } path)
        {
            TestSettings.NotRun("NOT RUN: the walk needs WW_GAME_DIR and the fixture save");
            return;
        }
        var world = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), new FolderGameFiles(game))).World;
        var creature = world.Creatures[0];
        world.ItemUseLines.CopyAbilityToCreature(0, 0, 41);
        world.ItemUseLines.CopyAbilityToCreature(0, 3, 42);
        world.ItemUseLines.CopyAbilityToCreature(0, 6, 43);
        Assert.Equal((41, 42, 43, 42, 43), (creature.Strength, creature.Sleight, creature.Composure, creature.OtherAbilities[1], creature.OtherAbilities[3]));
        world.Inventory.CopyArmorToCreature(0, 17, 5);
        Assert.Equal((17, 5), (creature.ArmorClass, creature.ShieldValue));
    }
}
