using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>The NPCs' clocks, which run down every frame before their scripts run: how long each stays busy, and how long before it may greet each party member again.</summary>
// orig: NpcUpdate_ (npc.c); its first loop, as the original behaves, less NextMonsterAnimSet_ (a seam: the animation); tests: WorldMoveOracleTests
public sealed class NpcTimers(CreatureTable table, ObjectWorld world)
{
    /// <summary>One frame of the clocks.</summary>
    // C: the busy time stops at 0 when not above the frame's length, a wait when the frame's length is not below it; both compare as signed
    public void Run(int ms)
    {
        for (var slot = 0; slot < table.Count; slot++)
        {
            var c = table[slot];
            if (c.InUse == 0 || c.Npc is not { } npc)
            {
                continue;
            }
            c.Npc = npc with { BusyTime = npc.BusyTime > ms ? npc.BusyTime - ms : 0 };
            foreach (var member in world.Party)
            {
                c.NpcWait[member] = ms >= c.NpcWait[member] ? 0 : c.NpcWait[member] - ms;
            }
        }
    }
}
