using WW.Core.Creatures;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>The dressing's look over the walk's bodies: the eye and hair groups by <see cref="MonsterAppearance"/>, the helmet's hair from D6HELM.DAT.</summary>
// new: the composition of IBodyLookSeams over the walk's world
public sealed class WalkBodyLookSeams(ObjectWorld world, MonsterAppearance appearance, Func<int, int, short?> helmHair) : IBodyLookSeams
{
    /// <inheritdoc/>
    // orig: TwiddleEyes_ (monster.c); C# (MonsterAppearance.Eyes)
    public void Eyes(int mon, int frame)
    {
        if (world.CreatureObjects.TryGetValue(mon, out var body))
        {
            appearance.Eyes(body, frame);
        }
    }

    /// <inheritdoc/>
    // orig: TwiddleHair_ (monster.c); C# (MonsterAppearance.Hair)
    public void Hair(int mon, int style)
    {
        if (world.CreatureObjects.TryGetValue(mon, out var body))
        {
            appearance.Hair(body, style);
        }
    }

    /// <inheritdoc/>
    // orig: GraphObj_HidePolys_ (graphobj.c); C# (WorldObject.SetPolygonGroup)
    public void ShowGroup(int mon, int group) => world.CreatureObjects.GetValueOrDefault(mon)?.SetPolygonGroup(group, 1);

    /// <inheritdoc/>
    /// <remarks>The body keeps which record it found (none: null), as the original keeps the record's copy at the object's +0x94 for the drawing.</remarks>
    // orig: GetHelmData_ (scenload.c); the record's hair word, read from the file each time (the original's copy is the object's own)
    // orig: SetMonEquipment_ (monster.c), SegRead_SetMonAttachments_ (segwrite.c); the store of its answer at +0x94
    public short? HelmHair(int mon, int model, int helm)
    {
        var hair = helmHair(model, helm);
        if (world.CreatureObjects.TryGetValue(mon, out var body))
        {
            body.HelmData = hair is null ? null : (model, helm);
        }
        return hair;
    }
}
