using WW.Core.Collision;

namespace WW.Core.Events;

/// <summary>The d6 keys of one entity block of a BSP's entity text, as the loader converts them; a key the block does not have is null.</summary>
/// <param name="Model">"model", the n of "*n".</param>
/// <param name="Type">"d6type".</param>
/// <param name="Axis">"d6axis".</param>
/// <param name="MaxMove">"d6maxmove".</param>
/// <param name="EntityId">"d6entid".</param>
/// <param name="Flags">"d6flags".</param>
/// <param name="RotX">"d6rotx".</param>
/// <param name="RotY">"d6roty".</param>
/// <param name="RotZ">"d6rotz".</param>
// orig: SetRuntimeEntities_ (bspfile.c): the keys it reads with atoi_ and strtod_; d6string is the sound's name, not read by the rules
public sealed record BspEntityKeys(int? Model, int? Type, int? Axis, float? MaxMove, int? EntityId, int? Flags, float? RotX, float? RotY, float? RotZ);

/// <summary>Builds a BSP's entity table from its entity text's blocks, as the loader leaves it.</summary>
// orig: SetRuntimeEntities_ (bspfile.c); as the original behaves; tests: BspEntitySetupTests
public static class BspEntitySetup
{
    /// <summary>Entity ids the lookup holds.</summary>
    public const int Ids = 4096;

    private const int Turns = 2;
    private const double TurnReach = 1.4142135624;

    /// <summary>
    /// The table: each block with a model fills the next entry (a block without one leaves its keys in the entry for the next block, as the loader's slot is
    /// only moved on by a model); an entry closes the table for model 0; a turning entry's model grows to the box its turn sweeps.
    /// </summary>
    public static BspEntities Build(IEnumerable<BspEntityKeys> blocks, PlacedModel[] models, Vec3 origin)
    {
        var entries = new List<BspEntity>();
        var lookup = new short[Ids];
        Array.Fill(lookup, (short)-1);
        if (models.Length == 0)
        {
            return new BspEntities([], lookup, models, origin);       // a dungeon's placeholder entry (Terrain_BSPNull_): no BSP, no entities
        }
        var entityOfModel = new int[models.Length];
        var e = new BspEntity();
        foreach (var k in blocks)
        {
            e.EntityId = 0;
            e.Model = k.Model ?? e.Model;
            e.Type = k.Type ?? e.Type;
            e.Axis = k.Axis ?? e.Axis;
            e.MaxMove = k.MaxMove ?? e.MaxMove;
            e.EntityId = k.EntityId ?? e.EntityId;
            e.Flags = k.Flags ?? e.Flags;
            e.Pivot = new Vec3(k.RotX ?? e.Pivot.X, k.RotY ?? e.Pivot.Y, k.RotZ ?? e.Pivot.Z);
            if (k.RotZ is not null)
            {
                e.Angle = 0f;
                e.Matrix = Mat3.Identity;
            }
            if (k.Model is null)
            {
                continue;
            }
            entityOfModel[e.Model] = entries.Count;
            if (unchecked((short)e.EntityId) >= 0)
            {
                lookup[unchecked((short)e.EntityId)] = (short)entries.Count;
            }
            entries.Add(e);
            e = new BspEntity();
        }
        entityOfModel[0] = entries.Count;
        entries.Add(new BspEntity { Model = 0, Type = 0, Flags = 0, MaxMove = 0f });

        foreach (var t in entries.Where(t => t.Type == Turns))
        {
            Grow(ref models[t.Model], t);
        }
        for (var m = 0; m < models.Length; m++)
        {
            var t = entries[entityOfModel[m]];
            models[m] = models[m] with { Turns = t.Type == Turns, Pivot = t.Pivot, Turn = t.Matrix, Moves = t.Type > 0 };
        }
        return new BspEntities([.. entries], lookup, models, origin);
    }

    // the box of a turning model: square about the pivot, wide enough for its farthest corner on the two axes it turns across
    // C: each |corner - pivot| is compared unstored (fst keeps a float copy for the store); r * 1.4142135624 + 1 in the 53-bit word, floor_, stored as a float
    private static void Grow(ref PlacedModel m, BspEntity t)
    {
        var reach = 0f;
        for (var j = 0; j < 3; j++)
        {
            if (j == t.Axis)
            {
                continue;
            }
            var low = X87.Abs((double)Get(m.Mins, j) - Get(t.Pivot, j));
            if (low > reach)
            {
                reach = (float)low;
            }
            var high = X87.Abs((double)Get(m.Maxs, j) - Get(t.Pivot, j));
            if (high > reach)
            {
                reach = (float)high;
            }
        }
        var r = (float)X87.Floor(reach * TurnReach + 1.0);
        var mins = m.Mins;
        var maxs = m.Maxs;
        for (var k = 0; k < 3; k++)
        {
            if (k == t.Axis)
            {
                continue;
            }
            mins = With(mins, k, (float)((double)Get(t.Pivot, k) - r));
            maxs = With(maxs, k, (float)((double)r + Get(t.Pivot, k)));
        }
        m = m with { Mins = mins, Maxs = maxs };
    }

    private static float Get(Vec3 v, int axis) => axis switch { 0 => v.X, 1 => v.Y, _ => v.Z };

    private static Vec3 With(Vec3 v, int axis, float value) => axis switch { 0 => v with { X = value }, 1 => v with { Y = value }, _ => v with { Z = value } };
}
