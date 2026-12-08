using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.PartyMovement;

/// <summary>What the party's steering asks of the world, and the calls it makes to code it does not own.</summary>
// new: the boundary of the party's steering; the world's queries are the move chain's own C# (WorldClip, InteriorMap, TerrainWater), the rest are seams
public interface IPartySeams : Creatures.IWaterQueries
{
    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>The move itself: <see cref="WorldMover.Move"/>.</summary>
    // orig: world_move_ (wcoll.c); C#
    void Move(MoveRequest request);

    /// <summary>A creature turns towards a heading at its own rate; less than 0 while it is still turning.</summary>
    // orig: MonsterRotate_ (monster.c) seam: the AI turn
    int TurnTowards(int slot, int heading);

    /// <summary>A member steering the ship it rides turns it (and its deck object).</summary>
    // orig: WarshipRotate_ (monster.c), GraphObj_UpdateMatrix_ (graphobj.c) seams: no recording steers a ship
    void SteerShip(int host, float heading);

    /// <summary>After the move: the push list told to the network and the pushed objects' outside effects, then the rider follows its mount or the member picks up the ammunition it walked over.</summary>
    // orig: CheckPushyExtObjects_ (pcorders.c), SetMonsterMount_ (monster.c), GatherAmmoInRadius_ (monster.c) seams
    void AfterMove(int member, int host);

    /// <summary>The looping movement sound, chosen from what the move achieved: presentation.</summary>
    // orig: MoveInTheWorld_ (monster.c); its sound part, a seam: presentation, with Random_ for pants and creaks
    void MovementSound(MovementSoundFacts facts);

    /// <summary>A sound of the fall rule (a splash, a scream, a thud), told to the network: presentation.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam
    void FallSound(int sound, int kind, int member, Vec3? where);

    /// <summary>A fall of at least 2048 units hurts the party.</summary>
    // orig: FallDamage_ (monster.c) seam: no recording falls that far
    void FallDamage(int member, int drop, int area);

    /// <summary>The animation sets: the steered body's walk, run and ready stance, and their playing.</summary>
    // new: the one service in place of the per-caller asets.c seams
    IAnimationSets Animations { get; }

    /// <summary>The steered member walked far enough for a random encounter to be rolled.</summary>
    // orig: RollForRandomEncounter_ (genenc.c) seam
    void RandomEncounter(int member);

    /// <summary>A member's order was cleared: the network is told.</summary>
    // orig: NetMsg_PCORDERS_ (network.c) seam
    void OrdersCleared(int member);
}

/// <summary>What the movement sound is chosen from.</summary>
/// <param name="Member">The steered member.</param>
/// <param name="Host">The creature that moved: the member or its mount.</param>
/// <param name="Water">0 none, 1 water, 2 the second liquid, under the member's feet.</param>
/// <param name="WaterY">The surface found.</param>
/// <param name="Area">The interior the host stands in, or -1.</param>
/// <param name="Length">The step's length, falling left out.</param>
/// <param name="FlatLength">Its length on the ground.</param>
/// <param name="Running">Whether the member ran.</param>
/// <param name="AnimalMount">Whether it rides an animal.</param>
/// <param name="Ship">Whether it rides a ship.</param>
/// <param name="FeetY">The member's own height in the world (the wading test).</param>
/// <param name="HeadDepth">The member's top over the host's water surface, cut to whole units; below 0 the head is under.</param>
// orig: MoveInTheWorld_ (monster.c); the locals its sound part reads
public readonly record struct MovementSoundFacts(int Member, int Host, int Water, float WaterY, int Area, float Length, float FlatLength, bool Running, bool AnimalMount, bool Ship, float FeetY, int HeadDepth);
