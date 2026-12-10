using System.Text;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Screens;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>The parchment's name of the weapon in hand: ItemName_'s, so a found item not yet identified shows its kind's unknown name, as the fight lines do.</summary>
// orig: DrawReadyData_ (d6spoke.c), ItemName_ (combat.c); as the original behaves: ItemName_ with the member in the fight and use modes
public sealed class ReadyItemNameTests
{
    private const int WeaponHand = 0, Slot = 10;

    [Fact]
    public void AFoundSwordShowsItsUnknownNameUntilIdentified()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var game = new WalkGame(start);
        var member = game.World.Steered;
        var pc = game.World.Inventory.Members[member]!;
        var kinds = start.Game.ItemKinds;
        var sword = Enumerable.Range(1, kinds.Count - 1).First(k => Name(kinds[k].Name) == "Rusted Small Sword");
        // orig: ProcMsgGIVEITEMTOPC_ (network.c): monster treasure has no instance, so it is picked up as found (mode 0), not identified
        new ItemMaker(kinds, _ => 1).Make(pc.Items[Slot], sword, MakeMode.Found);
        pc.Ready[WeaponHand] = Slot;
        game.World.Controls.Modes[member] = ModeBalls.FightMode;
        var values = new WorldValues(game.World, start.Game, _ => 0);

        Assert.Equal("?Sword?", values.Parchment(member).Texts["ready.name"]);

        pc.Items[Slot].Flags |= InventoryItem.Identified;
        Assert.Equal("Rusted Small Sword", values.Parchment(member).Texts["ready.name"]);
    }

    [Fact]
    public void AStolenSwordShowsItsUnknownNameUntilIdentified()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
            return;
        var game = new WalkGame(start);
        var member = game.World.Steered;
        var pc = game.World.Inventory.Members[member]!;
        var kinds = start.Game.ItemKinds;
        var sword = Enumerable.Range(1, kinds.Count - 1).First(k => Name(kinds[k].Name) == "Rusted Small Sword");
        new ItemMaker(kinds, _ => 1).Make(pc.Items[Slot], sword, MakeMode.Found);
        // orig: DrawReadyData_'s steal mode: ItemName_(member, kind, slot) on the slot the theft filled
        game.World.Controls.Modes[member] = ModeBalls.StealMode;
        game.World.Controls.StealSlot[member] = Slot;
        game.World.Controls.StealData[member] = sword;
        game.World.Controls.StealTime[member] = 1000;
        var values = new WorldValues(game.World, start.Game, _ => 0);

        Assert.Equal("?Sword?", values.Parchment(member).Texts["ready.name"]);

        pc.Items[Slot].Flags |= InventoryItem.Identified;
        Assert.Equal("Rusted Small Sword", values.Parchment(member).Texts["ready.name"]);
    }

    // P-steal: the stolen sword has left its slot and an identified sword sits there; Classic names it by that entry (the original's), Fixed by the
    // stolen kind's unknown name
    [Theory]
    [InlineData(false, "Rusted Long Sword")]
    [InlineData(true, "?Sword?")]
    public void AStolenItemThatLeftItsSlotIsNamedByItsOwnKindInFixed(bool fixedRules, string shown)
    {
        var folder = WalkGameTests.GameFolder();
        var save = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", "save100-game00.sav"));
        if (save is null || !File.Exists(save))
        {
            WW.TestSupport.TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture save100-game00");
            return;
        }
        var rules = fixedRules ? WW.Core.RuleSets.GameRules.Fixed : WW.Core.RuleSets.GameRules.Classic;
        var start = LevelLoader.Load(WW.Content.Saves.SaveGameReader.Parse(File.ReadAllBytes(save)) with { GameRules = rules },
            new WW.TestSupport.FolderGameFiles(folder!));
        var game = new WalkGame(start);
        var member = game.World.Steered;
        var pc = game.World.Inventory.Members[member]!;
        var kinds = start.Game.ItemKinds;
        var small = Enumerable.Range(1, kinds.Count - 1).First(k => Name(kinds[k].Name) == "Rusted Small Sword");
        var other = Enumerable.Range(1, kinds.Count - 1).First(k => Name(kinds[k].Name) == "Rusted Long Sword");
        new ItemMaker(kinds, _ => 1).Make(pc.Items[Slot], other, MakeMode.Found);
        pc.Items[Slot].Flags |= InventoryItem.Identified;
        game.World.Controls.Modes[member] = ModeBalls.StealMode;
        game.World.Controls.StealSlot[member] = Slot;
        game.World.Controls.StealData[member] = small;
        game.World.Controls.StealTime[member] = 1000;
        var values = new WorldValues(game.World, start.Game, _ => 0);

        Assert.Equal(shown, values.Parchment(member).Texts["ready.name"]);
    }

    private static string Name(byte[] bytes) => Encoding.Latin1.GetString(bytes).Split('\0')[0];
}
