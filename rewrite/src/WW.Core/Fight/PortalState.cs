namespace WW.Core.Fight;

/// <summary>The portals the spells set and the calls home they allow, as the world data keeps them across levels and saves.</summary>
/// <param name="Flag">Whether each level's portal is set (<c>gPortalFlag</c>, 16 ints).</param>
/// <param name="Base">Where each level's portal stands (<c>gPortalBase</c>, 16 places).</param>
/// <param name="HomeReturn">Whether each member may return to where it was called home from (<c>gPortalHRet</c>, 6 ints).</param>
/// <param name="Home">Where each member stood when it was called home (<c>gPortalHome</c>, 6 places).</param>
// orig: SaveWorldGameData_, LoadWorldGameData_ (segwrite.c); the order of their fwrite and fread of the four globals
public sealed record PortalState(IReadOnlyList<int> Flag, IReadOnlyList<Vec3> Base, IReadOnlyList<int> HomeReturn, IReadOnlyList<Vec3> Home)
{
    /// <summary>The state the spells' world holds now.</summary>
    public static PortalState Of(SpellWorld world) => new([.. world.PortalFlag], [.. world.PortalBase], [.. world.PortalHomeReturn], [.. world.PortalHome]);

    /// <summary>Sets the state on the spells' world.</summary>
    public void ApplyTo(SpellWorld world)
    {
        for (var i = 0; i < SpellWorld.PortalLevels; i++)
        {
            (world.PortalFlag[i], world.PortalBase[i]) = (Flag[i], Base[i]);
        }
        for (var i = 0; i < Home.Count; i++)
        {
            (world.PortalHomeReturn[i], world.PortalHome[i]) = (HomeReturn[i], Home[i]);
        }
    }
}
