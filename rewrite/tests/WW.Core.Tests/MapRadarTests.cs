using WW.Core.Automap;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Tests;

/// <summary>
/// The wizard eye's radar: on while a member of the steered member's marching row has a spirit eye; the objects it shows around the viewer (a creature not of
/// the party, alive and not hidden, red; an item, white; a prop a member can work, white) at their pixels of the map's window, and none where the party has
/// not seen; the map book's dots over the whole level.
/// </summary>
// new: unit tests for MapRadar (orig: SpiritEyeStatus_, jhpMap_ObjectFilter_, jhpMap_ShowWizObjects_, jhpMap_RecordObjects_)
public sealed class MapRadarTests
{
    private const int Width = 74, Height = 66;

    [Fact]
    public void ARowsSpiritEyeTurnsTheRadarOn()
    {
        int[] party = [0, 1, 2];
        int Row(int m) => m == 2 ? 1 : 0;
        Assert.False(MapRadar.On(0, party, Row, [0, 0, 500]));
        Assert.True(MapRadar.On(0, party, Row, [0, 500, 0]));
        Assert.True(MapRadar.On(2, party, Row, [0, 0, 1]));
    }

    [Fact]
    public void TheRadarShowsTheLivingCreaturesTheItemsAndTheWorkableProps()
    {
        var (map, grid, creatures) = World();
        Creature(creatures, grid, map, 7, 200, 180);
        Creature(creatures, grid, map, 8, 210, 170);
        creatures[8].DeathState = 3;
        Creature(creatures, grid, map, 9, 190, 200);
        creatures[9].AiFlags = 0x200000;
        Creature(creatures, grid, map, 2, 185, 185);
        Thing(grid, map, ObjectRef.Item(4), 180, 190);
        Thing(grid, map, ObjectRef.Prop(5), 205, 195);
        Thing(grid, map, ObjectRef.Prop(6), 206, 196);
        var props = new Dictionary<int, StartingProp> { [5] = new(1, "chest", 0x10, 0, 0, 0), [6] = new(2, "rock", 0, 0, 0, 0) };
        var dots = MapRadar.Around(map, map.Viewer, Width, Height, grid, creatures, props);
        // the window's left top is the viewer's pixel (192, 192) less half the window
        var (left, top) = (192 - Width / 2, 192 - Height / 2);
        Assert.Equal([new RadarDot(205 - left, 195 - top, false), new RadarDot(180 - left, 190 - top, false), new RadarDot(200 - left, 180 - top, true)],
            dots.OrderBy(d => d.Creature).ThenByDescending(d => d.X));
        // unseen ground hides a dot
        Array.Clear(map.Parts[0].Explored[4]);
        Assert.Empty(MapRadar.Around(map, map.Viewer, Width, Height, grid, creatures, props));
    }

    [Fact]
    public void TheMapBookRecordsTheLevelsObjects()
    {
        var (map, grid, creatures) = World();
        var world = new ObjectWorld();
        world.TerrainObjects[3] = Thing(grid, map, ObjectRef.Item(3), 20, 30);
        world.TerrainObjects[1] = Thing(grid, map, ObjectRef.Item(1), 40, 50);
        world.CreatureObjects[7] = Creature(creatures, grid, map, 7, 300, 310);
        creatures.Count = 8;
        // the slots below the level's first terrain slot (the foliage's) are not looked at
        Assert.Equal([new RadarDot(20, 30, false), new RadarDot(300, 310, true)], MapRadar.Level(map.Parts[0], world, 2, creatures, new Dictionary<int, StartingProp>()));
    }

    // a level map of 3 x 3 blocks over the world box (0..98304), all ground seen, the viewer at pixel (192, 192)
    private static (LevelAutomap Map, ObjectGrid Grid, CreatureTable Creatures) World()
    {
        var part = new AutomapPart(new Vec3(0, -1000, 0), new Vec3(98304, 1000, 98304), -1, 3, 3,
            [.. Enumerable.Range(0, 9).Select(_ => Enumerable.Repeat((byte)0xFF, AutomapPart.MaskBytes).ToArray())]);
        var map = new LevelAutomap(5, [part], FogRays.Game);
        map.Update(128, At(192, 192));
        foreach (var e in part.Explored)
        {
            Array.Fill(e, (byte)0xFF);
        }
        return (map, new ObjectGrid(), new CreatureTable());
    }

    // the world place of a pixel's centre: 256 units a pixel, the rows from the north (high z) side
    private static Vec3 At(int x, int y) => new(x * 256f + 10, 0, 98304 - y * 256f - 10);

    // a creature in use at a pixel's place, and its object in the grid
    private static WorldObject Creature(CreatureTable creatures, ObjectGrid grid, LevelAutomap map, int slot, int x, int y)
    {
        creatures[slot].InUse = 1;
        creatures[slot].Position = At(x, y);
        return Thing(grid, map, ObjectRef.Creature(slot), x, y);
    }

    private static WorldObject Thing(ObjectGrid grid, LevelAutomap map, ObjectRef tag, int x, int y)
    {
        var o = new WorldObject { ObjectTag = tag.Value, Position = At(x, y) };
        grid.Add(o, o.Position);
        return o;
    }
}
