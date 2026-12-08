using WW.Core;
using WW.Core.PartyMovement;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Sweep;

/// <summary>
/// The test ground of the spell, item and creature areas: level 0 (the outdoor valley), the party set down facing the point where a creature of any kind is
/// made 800 units north of it, the creature after the steered member.
/// </summary>
// new: the headless host's sweep; no original counterpart
internal sealed class SweepArena
{
    private const int Level = 0, Slot = -1, PickRange = 400_000;

    /// <summary>The usual distance between the party and the made creature.</summary>
    public const int Far = 800;
    private const uint CreatureTag = 0x20000000;

    /// <summary>The game.</summary>
    public WalkGame Game { get; }

    /// <summary>The sweep's player.</summary>
    public SweepInput Play { get; }

    /// <summary>The made creature's slot, -1 for none (the kind has no template) or when the arena has no creature.</summary>
    public int Creature { get; }

    /// <summary>The steered member's slot.</summary>
    public int Member => Game.World.Steered;

    /// <summary>
    /// Makes the arena; <paramref name="kind"/> is the creature kind to make, or -1 for none; <paramref name="facesParty"/> makes it look at the party (a creature a
    /// level places has its own angle; one that has to turn first only waits, see the creature area).
    /// </summary>
    public SweepArena(SweepContext sweep, int kind, int distance = Far, bool facesParty = false)
    {
        var ground = sweep.Ground ??= new WalkGame(sweep.Start(Level), Core.Screens.TownGates.Place(Level, 0, default)).World.Creatures[sweep.Start(Level).Game.Steered].Position;
        var facing = CreatureMotion.Heading((int)ground.X, (int)ground.Z, (int)ground.X, (int)ground.Z + distance);
        Game = new WalkGame(LevelLoader.Placed(sweep.Start(Level), [ground.X, ground.Y + 200f, ground.Z, facing]));
        Play = new SweepInput(Game);
        Play.Frames(20);
        if (kind >= 0)
        {
            Creature = Game.World.MakeCreature(Slot, kind, new Vec3(ground.X, ground.Y, ground.Z + distance), new Vec3(0f, facesParty ? CreatureMotion.Heading((int)ground.X, (int)ground.Z + distance, (int)ground.X, (int)ground.Z) : 0f, 0f), Member, 0);
        }
        else
        {
            Creature = -1;
        }
    }

    /// <summary>The picture's pick of the creature (the object under a click on it), -1 when it is not on the screen.</summary>
    public int CreaturePick()
    {
        var tag = CreatureTag | (uint)Creature;
        return Enumerable.Range(0, PickRange).FirstOrDefault(p => Game.Scene.TagOf(p) == tag, -1);
    }
}
