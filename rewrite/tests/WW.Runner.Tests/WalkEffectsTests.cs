using WW.Core;
using WW.Core.SpellAnimation;
using WW.Core.Composition;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>
/// The walk on the user's save: the spells' effects in the walk. Chain lightning starts its bolt through
/// <c>init_chain_lightning_</c>'s C#; a bubble set made over a water tile gets live bubbles whose lives are the water's depth (<c>Terrain_IsWaterTile_</c>'s C#), and
/// ends when they have risen; a plasma bitmap's time runs out and ends its effect. Every check reads the C# state.
/// </summary>
// new: replaces nothing in the original; the walk's check of the script effects
public sealed class WalkEffectsTests
{
    private const int NearestCreature = 17, ChainLightning = 46, Bubbles = 43, Plasma = 47, LightningKind = 2, ChainSpell = 1013;
    private const float SpiderX = 91970f, SpiderZ = 35391f, TowardsTheSpider = 512f, Near = 3000f, UnderTheSurface = 300f;

    private static WalkGame ByTheSpider(WalkStart start) => new(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]));

    /// <summary>
    /// The effect key starts chain lightning at the nearest creature (slot 17 from this place): the bolt is a lightning effect (kind 2) from the steered member to it,
    /// with the spell; then a fork leaps from it to every other creature in play near the bolt's end, the party members too (only the caster and the victim are left
    /// out, as <c>init_chain_lightning_</c> tests them).
    /// </summary>
    [Fact]
    public void ChainLightningForksFromItsVictim()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        game.World.StartEffectAtNearest(ChainLightning, ChainSpell);
        var bolts = Enumerable.Range(0, EffectTable.Slots).Select(s => game.World.Effects.Table[s]).OfType<Effect>().Where(e => e.Kind == LightningKind).ToArray();
        var report = string.Join(";", bolts.Select(e => $"{e.Owner}->{e.Target} {e.Spell}"));
        Assert.Equal(1, game.World.Effects.Seams.ChainsStarted);
        var bolt = bolts[0];
        Assert.True(bolt.Owner == start.Game.Steered && bolt.Target == NearestCreature && bolt.Spell == ChainSpell, report);
        var forks = bolts.Skip(1).ToArray();
        Assert.NotEmpty(forks);
        Assert.All(forks, f => Assert.True(f.Owner == NearestCreature && f.Target != start.Game.Steered && f.Spell == ChainSpell, report));
    }

    /// <summary>
    /// Bubbles 300 units under a water tile's surface: the set's bubbles live as long as the water above them is deep (none above the surface), the scene shows them
    /// as water bubble sprites (no marker), and the set is freed and the effect ended once they have all risen.
    /// </summary>
    [Fact]
    public void BubblesUnderAWaterTileRiseAndEnd()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var water = start.Level.Water;
        var tile = Enumerable.Range(0, water.Width * water.Height).First(t => water.Water[t] != 0);
        var at = new Vec3(((tile % water.Width) << 10) + 512f, 0f, ((tile / water.Width) << 10) + 512f);
        Assert.True(TerrainWaterTile.Test(water, at, out var surface));
        at = at with { Y = surface - UnderTheSurface };
        var game = ByTheSpider(start);
        var slot = game.World.Effects.Making.Make(Bubbles, at, at, start.Game.Steered, -1, -1, 0);
        Assert.True(slot >= 0);
        var effect = game.World.Effects.Table[slot]!;
        var set = game.World.Effects.Table.Bubbles[effect.Extra];
        Assert.Equal(1, set.InUse);
        var alive = Enumerable.Range(0, BubbleSet.Bubbles).Where(b => set.Alive[b] != 0).ToArray();
        Assert.NotEmpty(alive);
        Assert.All(alive, b => Assert.Equal(X87.Chop((double)surface - set.Places[b].Y), set.Life[b]));
        Assert.Equal(alive.Length, EffectSprites.Of(game.World.Effects, game.World.Camera).Count(sprite => sprite.Item == SceneSprite.WaterBubble));
        Assert.DoesNotContain(Walk.EffectPieces.Pieces(game.World.Effects), p => p.Slot == slot);
        uint n = 0;
        for (var i = 0; i < 3000 && game.World.Effects.Table[slot] is not null; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
        Assert.Null(game.World.Effects.Table[slot]);
        Assert.Equal(0, set.InUse);
    }

    /// <summary>A smoke plasma (kind 47) takes a bitmap for 4 seconds; when its time runs out the bitmap is freed and the effect ends.</summary>
    [Fact]
    public void APlasmaRunsOutAndEnds()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        var game = ByTheSpider(start);
        game.World.StartEffectAtNearest(Plasma, -1);
        var slot = Enumerable.Range(0, EffectTable.Slots).Single(s => game.World.Effects.Table[s] is { Kind: Plasma });
        var bitmap = game.World.Effects.Table.Plasmas[game.World.Effects.Table[slot]!.Extra];
        Assert.True(bitmap.InUse);
        uint n = 0;
        for (var i = 0; i < 400 && game.World.Effects.Table[slot] is not null; i++)
        {
            WalkAttachmentsAndEffectsTests.Frame(game, ref n);
        }
        Assert.Null(game.World.Effects.Table[slot]);
        Assert.False(bitmap.InUse);
    }

    /// <summary>The same effects started at the same frames give the same frames' hashes: the CRT generator and the effects are deterministic in the walk.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheEffectsAreDeterministic()
    {
        if (WalkAttachmentsAndEffectsTests.Load() is not { } start)
        {
            return;
        }
        ulong Run()
        {
            var game = new WalkGame(LevelLoader.Placed(start, [SpiderX, 2200f, SpiderZ + Near, TowardsTheSpider]))
            {
                EffectsAt = [(5u, ChainLightning, ChainSpell), (10u, Bubbles, -1), (15u, Plasma, -1)],
            };
            ulong last = 0;
            for (uint n = 0; n < 300;)
            {
                last ^= game.Frame(new HostApi.FrameInput(n, 33, 0, 0, 0, -1)).StateHash;
                n++;
            }
            return last;
        }
        Assert.Equal(Run(), Run());
    }
}
