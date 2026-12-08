using WW.Core.Characters;

namespace WW.Core.Composition;

/// <summary>The level rules' seams in the world: only the queries (spell levels, spells known, the level reached) are asked of it; a level-up has its own screen's.</summary>
// new: the null seams of the world's Levels; the gain of hit points runs through the level-up screen's own Levels (WalkSheet.LevelUp)
internal sealed class LevelQueries : ILevelSeams
{
    /// <inheritdoc/>
    public int StatusFlag => 0;

    /// <inheritdoc/>
    public void SendHitPoints(int member, int gain) => throw Gains();

    /// <inheritdoc/>
    public void HitPointsLine(int gain) => throw Gains();

    private static InvalidOperationException Gains() => new("the world's level rules only answer queries; a level-up uses the sheet's own");
}
