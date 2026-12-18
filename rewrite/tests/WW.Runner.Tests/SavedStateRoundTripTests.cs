using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Walk;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// What the walk changes in play and the original's save keeps (audit item 9c): the NPCs' status (<c>gNpcStatus</c>, an NPC's death), the members'
/// remembered spells and special operations, the spells' lights and spirit eyes, the fight targets, dragged bodies and inspected traps. Each, changed in a
/// walk, is in the save the walk writes (the state block and, for the status, the archive's world data) and back in the world loaded from it; the long
/// play's save (an original's) loads its own. The spell ball's choice, which no save holds, goes on across a segment change.
/// </summary>
public sealed class SavedStateRoundTripTests
{
    private const string LongPlay = "lastparty-game00.sav";

    [Fact]
    public void WhatTheWalkChangedIsSavedAndLoadedBack()
    {
        var folder = WalkGameTests.GameFolder();
        var path = folder is null ? null : Path.GetFullPath(Path.Combine(folder, "..", "..", "fixtures", LongPlay));
        if (folder is null || path is null || !File.Exists(path))
        {
            TestSettings.NotRun($"NOT RUN: SavedStateRoundTripTests needs the game folder and fixtures/{LongPlay}");
            return;
        }
        var files = new FolderGameFiles(folder);
        var walk = new WalkGame(LevelLoader.LoadSave(File.ReadAllBytes(path), files));
        var world = walk.World;
        // the original's save loads its own: NPC 3 dead (death state 3), member 2's five remembered spells
        Assert.Equal(3, world.Fight.Book.NpcStatus[3]);
        Assert.Equal([11, 93, 53, 59, 5], world.Controls.SpellMemory[2]);

        // the walk changes them as its rules do: an NPC's death (Damage), a spell cast (AddSpellMemory_), the special ball, the light spell, the spirit eye
        world.Fight.Book.NpcStatus[40] = 3;
        int[] remembered = [7, 8, -1, -1, -1];
        remembered.CopyTo(world.Controls.SpellMemory[1], 0);
        world.Controls.SpecialOperations[1] = 4;
        (world.Motion.SpellLight[1], world.Motion.SpellBrite[1], world.Motion.SpiritEye[2]) = (6, 9, 120_000);
        // a fight target (a creature in play), a body dragged, a trap inspected (gPCCombatID, gPCLatchProp, gPCInspectBits, gPCInspectTrap)
        var foe = Enumerable.Range(Core.Characters.Party.Size, world.Creatures.Count - Core.Characters.Party.Size)
            .First(s => world.Creatures[s].InUse != 0 && world.World.CreatureObjects.ContainsKey(s));
        var tag = (int)Core.World.ObjectRef.Creature(foe).Value;
        (world.Motion.CombatId[1], world.Motion.LatchedProp[2]) = (tag, tag);
        (world.Controls.InspectLevel[3], world.Controls.InspectTrap[3]) = (4, 2);
        // The level records must carry learned spells and the trap's current state.
        // Word zero of the spell table shares storage with maximum mana.
        var member = world.Inventory.Members[1]!;
        var maxMana = member.MaxMana.ToArray();
        member.SpellsKnown[0] = uint.MaxValue;
        member.SpellsKnown[1] ^= 1;
        member.SpellsKnown[^1] ^= 2;
        var trap = world.Items.Traps[0];
        trap.State = Core.Items.Trap.Open;
        trap.Inspected = 3;
        trap.SetOffs = 2;
        trap.Ratings[0] = 67;
        var bytes = walk.SaveFileNow("round trip", "");
        Assert.Equal(3, WorldData.NpcStatus(GameArchive.OfSave(bytes).File(GameArchive.WorldFile)!)[40]);

        var loaded = new WalkGame(LevelLoader.LoadSave(bytes, files)).World;
        Assert.Equal((3, 3), (loaded.Fight.Book.NpcStatus[40], loaded.Fight.Book.NpcStatus[3]));
        var restored = loaded.Inventory.Members[1]!;
        Assert.Equal(member.SpellsKnown[1..], restored.SpellsKnown[1..]);
        Assert.Equal(maxMana, restored.MaxMana);
        var savedTrap = loaded.Items.Traps[0];
        Assert.Equal(Core.Items.Trap.Open, savedTrap.State);
        Assert.Equal(3, savedTrap.Inspected);
        Assert.Equal(2, savedTrap.SetOffs);
        Assert.Equal(67, savedTrap.Ratings[0]);
        Assert.Equal(remembered, loaded.Controls.SpellMemory[1]);
        Assert.Equal([11, 93, 53, 59, 5], loaded.Controls.SpellMemory[2]);
        Assert.Equal(4, loaded.Controls.SpecialOperations[1]);
        Assert.Equal((6, 9, 120_000), (loaded.Motion.SpellLight[1], loaded.Motion.SpellBrite[1], loaded.Motion.SpiritEye[2]));
        Assert.Equal((tag, tag), (loaded.Motion.CombatId[1], loaded.Motion.LatchedProp[2]));
        Assert.Equal((4, 2), (loaded.Controls.InspectLevel[3], loaded.Controls.InspectTrap[3]));

        // the spell ball's choice (gPCKeepSpell): no save holds it, a segment change keeps it
        Assert.Equal(-1, loaded.Controls.KeptSpell[1]);
        world.Controls.KeptSpell[1] = 12;
        loaded.KeepAcrossTheSegment(world);
        Assert.Equal(12, loaded.Controls.KeptSpell[1]);

        // the level left for the town or another segment writes the status to the working files' world data (SaveWorldGameData_), which the next level reads
        walk.Folder.WriteWorld(world);
        Assert.Equal(3, walk.Folder.NpcStatus[40]);
    }
}
