using WW.Core.Camera;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Sound;

namespace WW.Core.Composition;

/// <summary>What the party's steering, marching order and view call outside themselves: the level's queries are the ported C#, everything else a labelled stand-in.</summary>
// new: the composition the oracle tests make call by call (WorldMoveOracleTests.Party.cs), without a recording
public sealed class WalkPartySeams(WalkLevel level, WalkMoveSeams world, WorldMover mover, IAnimationSets animations) : IPartySeams, IMarchingSeams, IViewSeams
{
    /// <summary>The frame's physics, set by the world before it steps.</summary>
    public PhysicsFrame Physics { get; set; }

    /// <inheritdoc />
    public int AreaAt(Vec3 position) => level.AreaAt(position);

    /// <inheritdoc />
    public int LeafContents(int area, Vec3 point) => level.LeafContents(area, point);

    /// <inheritdoc />
    public double BspWaterY(Vec3 point) => world.BspWaterY(point);

    /// <inheritdoc />
    public bool IsUnderTerrainWater(Vec3 point, out float surface) => world.IsUnderTerrainWater(point, out surface);

    /// <inheritdoc />
    public IGround Ground => mover;

    /// <inheritdoc />
    public void Move(MoveRequest request) => mover.Move(request, Physics);

    /// <summary>The creatures' AI turn (<see cref="CreatureTurning.Rotate"/> with the frame's facts); null: the turn is done at once, none made.</summary>
    public Func<int, int, int>? Rotate { get; set; }

    /// <inheritdoc/>
    // orig: MonsterRotate_ (monster.c); C# (CreatureTurning.Rotate), through Rotate (the steered member faces the target it struck
    // at; before, nothing turned it)
    public int TurnTowards(int slot, int heading) => Rotate?.Invoke(slot, heading) ?? 0;

    /// <summary>The ships' turning (ShipTurning over WalkShipSeams); null: no ship turns.</summary>
    public ShipTurning? Ships { get; set; }

    /// <inheritdoc/>
    // orig: WarshipRotate_ (monster.c); C# (ShipTurning.Rotate), through Ships
    public void SteerShip(int host, float heading) => Ships?.Rotate(host, heading);

    /// <summary>What follows the move: the rider's follow or the ammunition's gathering (set by the world); null: nothing follows.</summary>
    public Action<int, int>? Followed { get; set; }

    /// <inheritdoc/>
    /// <remarks>No push is told (single play); the rest is <see cref="Followed"/>.</remarks>
    // orig: MoveInTheWorld_ (monster.c); CheckPushyExtObjects_ (objext.c); C# (WalkObjectExtensions.Pushed)
    // after world_move_: the push, then the ammunition's gathering for a member on foot, the rider's mount seated
    public void AfterMove(int member, int host)
    {
        Extensions?.Pushed(mover.PushList);
        Followed?.Invoke(member, host);
    }

    /// <summary>The objects bound to boxes (set by the world); null: a pushed prop carries nothing.</summary>
    public WalkObjectExtensions? Extensions { get; set; }

    /// <summary>The movement sound's rule (set by the world); null: the move is silent.</summary>
    public MovementSounds? Movement { get; set; }

    /// <summary>The world's sounds a fall makes (set by the world); null: a fall is silent.</summary>
    public WorldSounds? Sounds { get; set; }

    /// <inheritdoc/>
    // orig: MoveInTheWorld_ (monster.c); the sound part, C# (MovementSounds.Choose), through Movement
    public void MovementSound(MovementSoundFacts facts) => Movement?.Choose(facts);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); a fall's scream (type 1, the member) or its splash and thud (type 4, a point)
    public void FallSound(int sound, int kind, int member, Vec3? where)
    {
        if (kind == (int)SoundPlace.Creature)
        {
            Sounds?.Creature(sound, member);
        }
        else if (where is { } at)
        {
            Sounds?.Point(sound, at);
        }
    }

    /// <summary>The fall's damage (<see cref="PartyMovement.FallDamage"/> over WalkFallSeams); null: a fall hurts nobody.</summary>
    public FallDamage? Falls { get; set; }

    /// <inheritdoc/>
    // orig: FallDamage_ (monster.c); C# (FallDamage.Apply), through Falls
    public void FallDamage(int member, int drop, int area) => Falls?.Apply(member, drop, area);

    /// <inheritdoc/>
    public IAnimationSets Animations => animations;

    /// <summary>The random encounters' forced roll (RandomEncounters.Roll with force), null none.</summary>
    public Action<int>? Encounter { get; set; }

    /// <inheritdoc/>
    // orig: RollForRandomEncounter_ (genenc.c); C# (RandomEncounters.Roll, forced), through Encounter
    public void RandomEncounter(int member) => Encounter?.Invoke(member);

    /// <summary>STAND-IN(NetMsg_PCORDERS_): there is no network to tell.</summary>
    // new: STAND-IN(NetMsg_PCORDERS_): see the behaviour above (network.c).
    public void OrdersCleared(int member)
    {
    }

    /// <summary>The creatures' fade (the C# of the creature's turn, set by the world); null leaves a member's fade unstarted.</summary>
    public Action<int, int, int, int, int>? Fade { get; set; }

    /// <inheritdoc/>
    // orig: Monster_SetFade_ (monster.c); C# (CreatureTurn.BeginFade, through Fade)
    public void SetFade(int member, int direction, sbyte level1, sbyte limit, short time) => Fade?.Invoke(member, direction, level1, limit, time);

    /// <inheritdoc/>
    // orig: NetMsg_PCLATCH_ (network.c); C# (PropLatch.LetGo, through LatchLetGo)
    public void LatchTold(int member) => LatchLetGo?.Invoke(member);

    /// <summary>A member lets go of what it drags (PropLatch.LetGo, set by the world); null: nothing is let go.</summary>
    public Action<int>? LatchLetGo { get; set; }

    /// <summary>STAND-IN(SetRemoteCamera_): dormant in the original too (the flag is only loaded from a save).</summary>
    // new: STAND-IN(SetRemoteCamera_): (thirdeye.c); DORMANT
    public void RemoteView(CameraState camera, Creature man)
    {
    }

    /// <summary>STAND-IN(scam_Init_, scam_Process_): dormant in the original too.</summary>
    // new: STAND-IN(scam_Init_, scam_Process_): scam_Init_ and scam_Process_ (smartcam.c); DORMANT
    public void SmartView(CameraState camera, Creature man)
    {
    }
}
