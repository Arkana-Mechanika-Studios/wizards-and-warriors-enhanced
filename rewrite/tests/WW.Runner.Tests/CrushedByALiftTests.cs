using WW.Core.Creatures;
using WW.HostApi;
using WW.Runner.Tests.SaveMaking;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// G20: the original stopped with a fatal error (D6Err_) when a creature was crushed by a lift. The world test: level 2's
/// lift BSP 2 entity 17 (trigger 72, MOVEENTITY up 64) carries a creature put on it; a creature caught by a moving entity (MoveEntity_ marks it crushed,
/// 0x20) takes the crush damage at the half-second tick and, untargetable, dies of it; the world plays on.
/// </summary>
public sealed class CrushedByALiftTests
{
    private const int LiftBsp = 2, Lift = 17, State87 = 87, Read = 2;

    [Trait("Speed", "Slow")]
    [Fact]
    public void ACreatureOnALiftIsCarriedAndACrushedOneDiesWithoutAnError()
    {
        var game = WalkGameTests.GameFolder();
        if (game is null || TestSettings.SaveFile(game) is not { } fixture)
        {
            TestSettings.NotRun("NOT RUN: needs WW_GAME_DIR and the fixture save");
            return;
        }
        var made = SaveMaker.Make(SaveRecipe.Parse("save l2\nfrom save100-game00\nsegment 2,-1,-1,0,0\nframes 2\n")[0], Path.GetDirectoryName(fixture)!, game);
        var walk = new WalkGame(LevelLoader.LoadSave(made.Save, new FolderGameFiles(game)));
        var w = walk.World;
        var bsp = w.Events!.Doors[LiftBsp];
        var model = bsp.Models[bsp.Entities[bsp.Lookup[Lift]].Model];
        // a creature put where the lift going up meets it (the model's box in BSP units, 16 world units each; the lift moves 57.6 of them)
        var at = new Core.Vec3(bsp.Origin.X + (model.Mins.X + model.Maxs.X) * 8, bsp.Origin.Y + (model.Mins.Y + model.Maxs.Y) * 8 - 2300, bsp.Origin.Z + (model.Mins.Z + model.Maxs.Z) * 8);
        // a creature that takes its turns (a held one waits for its script; a special kind takes no timed damage)
        var c = Enumerable.Range(CreatureTable.PartySlots, CreatureTable.Slots - CreatureTable.PartySlots)
            .First(c => w.Creatures[c].InUse != 0 && w.Creatures[c].DeathState == 0 && w.World.CreatureObjects.ContainsKey(c)
                && (short)w.Creatures[c].Action != CreatureAction.Held && (w.Creatures[c].AiFlags & CreatureFlags.SpecialKind) == 0);
        var body = w.World.CreatureObjects[c];
        w.World.Grid.Remove(body, body.Position);
        (body.Position, w.Creatures[c].Position) = (at, at);
        body.SetCollisionBase(at);
        w.World.Grid.Add(body, at);
        var lift = w.Events.MoveEntity(LiftBsp, Lift, 0f, 1, Read).Position;
        w.Events.World.States[State87] ^= 1;
        uint f = 1;
        for (; f <= 40; f++)
        {
            walk.Frame(new FrameInput(f, 45, 0, 320, 200, 0));
        }
        // the lift went up its 57.6 and carried the creature with it
        var moved = w.Events.MoveEntity(LiftBsp, Lift, 0f, 1, Read).Position - lift;
        Assert.Equal(57.6f, moved, 0.01f);
        Assert.True(body.Position.Y > at.Y + 500, $"the creature was not carried: {body.Position.Y} from {at.Y}");
        // caught: crushed and untargetable, the half-second tick kills it
        w.Creatures[c].AiFlags |= CreatureFlags.Crushed | CreatureFlags.Untargetable;
        for (; f <= 80 && w.Creatures[c].DeathState == 0; f++)
        {
            walk.Frame(new FrameInput(f, 45, 0, 320, 200, 0));
        }
        Assert.NotEqual(0, w.Creatures[c].DeathState);
        for (var end = f + 100; f < end; f++)
        {
            walk.Frame(new FrameInput(f, 45, 0, 320, 200, 0));
        }
    }
}
