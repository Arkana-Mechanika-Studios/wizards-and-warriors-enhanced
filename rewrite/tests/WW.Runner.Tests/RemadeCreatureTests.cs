using WW.Core;
using WW.Core.World;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// A creature slot the walk loaded (a save's encounter, summons or fauna creature) and that is made again in play by a creature of another kind is drawn once,
/// with the new kind's model. 1.1.2 drew the load's model too, on the same body (issue #4: skeletons on worgurs, a bird on a butterfly, a skeleton inside a
/// thief): one creature seen as two, which "died together" and "attacked as a pair".
/// </summary>
// orig: RECreateMonsterObject_ (scenload.c), MonsterEntry_, LoadMonsterGFX_ (monster.c): the slot's object takes the new kind's model
public sealed class RemadeCreatureTests
{
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, BowRange = 3000f;
    private const int OtherKind = 74, EncounterFlags = 0x10;

    [Fact]
    public void ALoadedCreaturesSlotMadeAgainIsDrawnOnceWithItsNewModel()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + BowRange, TowardsTheSpider]));
        var world = game.World;
        uint n = 0;
        WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        // the loaded creature nearest the party (the spider the other walk tests shoot), drawn with its load's model
        var slot = start.CreatureModels.Keys.Where(s => s >= 6 && world.Creatures[s].InUse != 0)
            .MinBy(s => Math.Abs(world.Creatures[s].Position.X - SpiderX) + Math.Abs(world.Creatures[s].Position.Z - SpiderZ));
        var loaded = start.CreatureModels[slot].ModelName;
        var remade = start.CreatureModelOf(OtherKind);
        Assert.NotEqual(loaded, remade);
        Assert.Equal([loaded], Drawn(game, slot));
        // it leaves play (a purge) and an encounter takes its slot again with a creature of another kind (RecreateCreature), where it stood
        var c = world.Creatures[slot];
        var at = c.Position;
        c.InUse = 0;
        Assert.Equal(slot, world.MakeCreature(slot, OtherKind, at, default, -1, EncounterFlags));
        WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        Assert.Equal(OtherKind, world.Creatures[slot].Kind);
        Assert.Equal([remade], Drawn(game, slot));
        // the walk's own check (every replay and scripted run can ask it) finds nothing wrong in the whole scene
        Assert.Empty(game.Scene.CreatureProblems(game.Scene.Build(0)));
    }

    // the models the scene draws for a creature slot (what picks it)
    private static List<string> Drawn(WalkGame game, int slot) =>
        [.. game.Scene.Build(0).ObjectSpan.ToArray().Where(o => o.Kind == SceneObjectKind.Creature && game.Scene.TagOf(o.Id.Value) == ObjectRef.Creature(slot).Value)
            .Select(o => game.ModelNames[o.ModelId])];
}
