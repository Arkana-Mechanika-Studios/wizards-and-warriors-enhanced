using WW.Content.Bsp;
using WW.Core;
using WW.Core.Collision;
using WW.Core.Events;

namespace WW.Content.Tests.Bsp;

/// <summary>The entity table SetRuntimeEntities_ leaves, from the real BSP files: its keys, its lookup, the turning models' grown boxes.</summary>
public sealed class BspEntityKeysTests
{
    /// <summary>Every BSP of the game: one entry per block with a model and the closing one; every door the text names is in the lookup under its id, with its keys.</summary>
    [Fact]
    public void EveryDoorIsInTheTableUnderItsId()
    {
        var files = GameFiles.Find("*.bsp", recursive: true);
        if (files.Count == 0)
        {
            return;
        }
        var doors = 0;
        foreach (var file in files)
        {
            var level = BspLevel.Parse(File.ReadAllBytes(file));
            var keys = BspEntityKeysReader.Read(level);
            var table = BspEntitySetup.Build(keys, level.ToPlacedModels(), default);
            Assert.Equal(keys.Count(k => k.Model is not null) + 1, table.Entities.Length);
            foreach (var d in level.Doors)
            {
                var e = table.Entities[table.Lookup[d.EntityId]];
                Assert.Equal(d.ModelIndex, e.Model);
                Assert.Equal((int)d.Kind, e.Type);
                Assert.Equal(d.Axis, e.Axis);
                Assert.Equal(d.MaxMove, e.MaxMove);
                Assert.True(table.Models[d.ModelIndex].Moves);
                Assert.Equal(d.Kind == BspDoorKind.Rotate, table.Models[d.ModelIndex].Turns);
                doors++;
            }
        }
        Assert.True(doors > 0, "no door in any BSP");
    }

    /// <summary>A turning model's box is square about its pivot on the two axes it turns across: floor(reach * 1.4142135624 + 1) either side; its own axis keeps its extent.</summary>
    [Fact]
    public void ATurningModelGrowsToItsSweep()
    {
        PlacedModel[] models = [new(default, default, default, false, default, default, false), new(new Vec3(-10f, 0f, -3f), new Vec3(30f, 64f, 3f), default, false, default, default, false)];
        var t = BspEntitySetup.Build([new BspEntityKeys(1, 2, 1, 256f, 7, 0, 0f, 0f, 0f)], models, default);
        var m = t.Models[1];
        // the farthest corner on x and z is 30 from the pivot: floor(30 * 1.4142135624 + 1) = 43
        Assert.Equal(new Vec3(-43f, 0f, -43f), m.Mins);
        Assert.Equal(new Vec3(43f, 64f, 43f), m.Maxs);
        Assert.True(m.Turns);
        Assert.Equal(0, t.Lookup[7]);
    }

    /// <summary>A block without a model fills the loader's slot but does not move it on: the next block keeps the keys it does not set itself.</summary>
    [Fact]
    public void ABlockWithoutAModelLeavesItsKeysToTheNext()
    {
        PlacedModel[] models = [new(default, default, default, false, default, default, false), new(default, default, default, false, default, default, false)];
        var t = BspEntitySetup.Build([new BspEntityKeys(null, 3, 2, null, 5, 9, null, null, null), new BspEntityKeys(1, null, null, 32f, 6, null, null, null, null)], models, default);
        Assert.Equal(2, t.Entities.Length);
        Assert.Equal(3, t.Entities[0].Type);
        Assert.Equal(2, t.Entities[0].Axis);
        Assert.Equal(9, t.Entities[0].Flags);
        Assert.Equal(6, t.Entities[0].EntityId);
        Assert.Equal(-1, t.Lookup[5]);
        Assert.Equal(0, t.Lookup[6]);
    }
}
