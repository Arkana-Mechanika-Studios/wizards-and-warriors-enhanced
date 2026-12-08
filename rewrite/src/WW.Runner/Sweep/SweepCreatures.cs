using WW.Core;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Runner.Sweep;

/// <summary>
/// The creature kinds' sweep: each kind the template reader makes is made 800 units from the party after the steered member, turned to face it, put into the
/// fight mode and left to fight for a few hundred frames. A kind that does not strike says why: a scripted NPC, a harmless one, one with no attack in its
/// record, or (a NOTE of its own, the one to look at) one that should fight.
/// </summary>
// new: the headless host's sweep; the kinds are D6MONS.DAT's records
internal static class SweepCreatures
{
    private const int MostKind = 400, FightFrames = 400, NearDistance = 250, WatchEvery = 10;

    /// <summary>Sweeps every kind with a template.</summary>
    public static void Run(SweepContext sweep)
    {
        var start = sweep.Start(0);
        var made = 0;
        for (var kind = 0; kind < MostKind; kind++)
        {
            if (start.Game.Summoned(kind) is null)
            {
                continue;
            }
            made++;
            var k = kind;
            sweep.Guard("creature", $"kind {k}", () =>
            {
                if (Strikes(sweep, k) is { } note)
                {
                    sweep.Log.Add("creature", $"kind {k}", "NOTE", note);
                }
            });
        }
        sweep.Log.Add("creature", "kinds", "NOTE", $"{made} kinds with a template of {MostKind} tried");
    }

    /// <summary>Null when the kind strikes; otherwise the note: when it struck only close up, or why it does not strike.</summary>
    internal static string? Strikes(SweepContext sweep, int kind)
    {
        // 800 units off first, where a creature that sees the party comes; then at arm's length, where one that waits for it strikes
        var far = Fight(sweep, kind, SweepArena.Far);
        if (far.Struck)
        {
            return null;
        }
        var near = Fight(sweep, kind, NearDistance);
        var note = near.Struck
            ? $"struck only when made at {NearDistance} units (moved {far.Moved} units from 800), hit points {far.HitPoints}"
            : $"no strike at 800 or at {NearDistance} units in {FightFrames} frames (moved {far.Moved} units), hit points {far.HitPoints}";
        return $"{note}; {far.Why}";
    }

    // one fight: the kind made at the distance, the party in the fight mode, the frames run; whether the creature struck (it was seen attacking, casting, using an item or stealing, a fight line was
    // written, or the party's hit points fell: a spell or a special power writes no fight line) and why a creature that did not is not expected to
    private static (bool Struck, int HitPoints, int Moved, string Why) Fight(SweepContext sweep, int kind, int distance)
    {
        var arena = new SweepArena(sweep, kind, distance, facesParty: true);
        if (arena.Creature < 0)
        {
            throw new InvalidOperationException("MakeCreature gave no slot for a kind with a template");
        }
        arena.Play.Click(WW.Core.Screens.ClassicInterface.ModeBall(0));
        var (lines, from, health) = (arena.Game.World.Log.Reports.Count, arena.Game.World.Creatures[arena.Creature].Position, PartyHitPoints(arena));
        var acted = false;
        for (var frame = 0; frame < FightFrames; frame += WatchEvery)
        {
            arena.Play.Frames(WatchEvery);
            acted |= arena.Game.World.Creatures[arena.Creature].Action is CreatureAction.Attacking or CreatureAction.Casting or CreatureAction.Using or CreatureAction.Stealing;
        }
        var creature = arena.Game.World.Creatures[arena.Creature];
        var moved = (int)Math.Sqrt((creature.Position.X - from.X) * (creature.Position.X - from.X) + (creature.Position.Z - from.Z) * (creature.Position.Z - from.Z));
        var struck = acted || arena.Game.World.Log.Reports.Count > lines || PartyHitPoints(arena) < health;
        return (struck, creature.HitPoints, moved, struck ? "" : Reason(creature));
    }

    private static int PartyHitPoints(SweepArena arena) => Enumerable.Range(0, CreatureTable.PartySlots).Sum(m => arena.Game.World.Creatures[m].HitPoints);

    // why a creature that did not strike is not expected to: what the record and the entry set; "SHOULD FIGHT" when none of it applies
    private static string Reason(Creature c)
    {
        if (c.Species != 0)
        {
            return $"scripted NPC (NPC {c.Species}): it fights only when its script says so";
        }
        if ((c.AiFlags & CreatureFlags.Untargetable) != 0 && (c.AiFlags & CreatureFlags.Pacifist) != 0)
        {
            return "ambient critter (never starts a fight)";
        }
        if ((c.AiFlags & CreatureFlags.Pacifist) != 0)
        {
            return "harmless (a mount, ship, raft or scenery: the pacifist flag)";
        }
        if ((c.AiFlags & CreatureFlags.Fleeing) != 0)
        {
            return "runs away";
        }
        var t = c.Type!;
        if (t.CanMelee == 0 && t.CastChance == 0 && t.Item1SpellChance == 0 && t.Item2SpellChance == 0 && t.StealChance == 0)
        {
            return "no attack in its record (no weapon, spell, special power or theft)";
        }
        return "SHOULD FIGHT: it has an attack and no reason to hold back";
    }
}
