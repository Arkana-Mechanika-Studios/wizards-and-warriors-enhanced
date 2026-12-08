using WW.Core;

namespace WW.Runner.Walk;

/// <summary>
/// What a host's checks read of the walk's rules, and the one scene they set up (<c>--tactical-pick</c>): a host reaches the rules
/// through the runner, never the core.
/// </summary>
// new: no original counterpart; read-only views of the walk's state for host checks, and a test setup through the rules' own drop
public static class WalkChecks
{
    /// <summary>The frame's target, as the cursor keeps it (gTargetId after CheckTarget_).</summary>
    public static uint FrameTarget(WalkGame game) => game.World.Simulation.Target;

    /// <summary>How many of the level's switches are on.</summary>
    public static int SwitchesOn(WalkGame game) => game.World.Events?.World.Switches.Count(s => s.On != 0) ?? 0;

    /// <summary>
    /// A test's setup: an item of the first loot kind a creature of the level carries (kind 1 when none does) dropped at (x, y, z) by the rules' own drop
    /// (<c>DropItemInTheWorld_</c>); returns its kind and its slot (0 when the world has no room).
    /// </summary>
    public static (int Kind, int Slot) DropLoot(WalkGame game, float x, float y, float z)
    {
        var kind = 0;
        for (var slot = 0; slot < game.World.Creatures.Count && kind == 0; slot++)
        {
            kind = game.World.Creatures[slot].Loot.FirstOrDefault(k => k > 0);
        }
        kind = kind > 0 ? kind : 1;
        return (kind, game.World.Items.World.Drop(kind, new Vec3(x, y, z), 0, null));
    }
}
