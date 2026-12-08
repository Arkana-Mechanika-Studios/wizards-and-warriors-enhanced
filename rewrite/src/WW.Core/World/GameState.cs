using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.PartyMovement;

namespace WW.Core.World;

/// <summary>
/// The game's state that the original keeps in globals and nearly every part reads: the creature table (<c>_gMonster</c>), the objects in the world,
/// the party's records, the party's motion and panels, and the random generator. One object passed in place of the five.
/// </summary>
/// <param name="Creatures">The creature table, members first.</param>
/// <param name="World">The objects in the world and their grid.</param>
/// <param name="Party">The members' records by slot.</param>
/// <param name="Motion">The party's motion, timers and panels.</param>
/// <param name="Random">The game's random generator (<c>Random_</c>).</param>
// new: the aggregate of the original's globals, in place of five constructor parameters
public sealed record GameState(CreatureTable Creatures, ObjectWorld World, Party Party, PartyMotion Motion, GameRandom Random);
