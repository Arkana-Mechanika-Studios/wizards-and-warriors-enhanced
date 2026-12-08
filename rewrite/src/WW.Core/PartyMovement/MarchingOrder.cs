using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.PartyMovement;

/// <summary>What the marching order calls outside itself: presentation and the network.</summary>
// new: the boundary of the marching order
public interface IMarchingSeams
{
    /// <summary>A member starts fading in or out (and the network is told).</summary>
    // orig: Monster_SetFade_ (monster.c) seam: presentation
    void SetFade(int member, int direction, sbyte level, sbyte limit, short time);

    /// <summary>A member that drags a prop and becomes a follower: the network is told.</summary>
    // orig: NetMsg_PCLATCH_ (network.c) seam
    void LatchTold(int member);

    /// <summary>A member's order was cleared: the network is told.</summary>
    // orig: NetMsg_PCORDERS_ (network.c) seam
    void OrdersCleared(int member);
}

/// <summary>
/// The marching order of single play: every member in the row of its banner leader that is not the leader becomes a copy of it (its orders cleared, its place,
/// fall time, ladder bit, angles, orientation and view), out of the object grid and back in at the leader's place; it then does nothing more this frame. The
/// leader that has just taken the lead is shown again. Every float is copied as it stands; those the original copies through the FPU go through
/// <see cref="X87.LoadStore"/>.
/// </summary>
// orig: MonsterUpdatePC_ (monster.c); its marching-order block, as the original behaves; tests: WorldMoveOracleTests
public sealed class MarchingOrder(ObjectWorld world, PartyMotion state, IMarchingSeams seams)
{
    private const byte FadedLight = 0x08;
    private const byte Hidden = 8;
    private const sbyte FadeOutLimit = 6;
    private const sbyte FadeInLimit = 8;
    private const short FadeTime = 50;

    /// <summary>One member's marching order this frame; true when it became a copy of its row's leader (the rest of its frame is then skipped).</summary>
    // orig: MonsterUpdatePC_ (monster.c); its marching-order block, as the original behaves; tests: WorldMoveOracleTests
    // C: in a network game the block does not run
    public bool March(int member, PartyFrame frame)
    {
        var body = world.CreatureObjects[member];
        var m = body.Creature!;
        var leader = state.BannerLeader[m.Group];
        if (member == leader)
        {
            TakeLead(member, body, m, frame);
            return false;
        }
        var leaderBody = world.CreatureObjects[leader];
        var l = leaderBody.Creature!;
        if (l.Group != m.Group)
        {
            return false;
        }
        state.ClearOrder(member);
        seams.OrdersCleared(member);
        if (state.LatchedProp[member] != 0)
        {
            seams.LatchTold(member);
        }
        state.CombatId[member] = state.CombatId[leader];
        state.CameraControl[leader].CopyTo(state.CameraControl[member], 0);
        m.PartyFollow = l.PartyFollow;
        world.Grid.Remove(body, m.Position);
        Copy(m, body, l, leaderBody, member, leader);
        world.Grid.Add(body, m.Position);
        body.SetCollisionBase(m.Position);
        if ((m.AiFlags & CreatureFlags.GhostLike) == 0)
        {
            seams.SetFade(member, 1, (sbyte)m.FadeLevel, FadeInLimit, FadeTime);
            body.LightFlags &= unchecked((byte)~FadedLight);
        }
        if (m.FadeLevel == Hidden)
        {
            body.Visible = 0;
        }
        m.LockedTarget = -1;
        m.AiFlags |= CreatureFlags.GhostLike;
        return true;
    }

    // orig: MonsterUpdatePC_ (monster.c); the leader that has just taken the lead, as the original behaves
    private void TakeLead(int member, WorldObject body, Creature m, PartyFrame frame)
    {
        if ((m.AiFlags & CreatureFlags.GhostLike) == 0)
        {
            return;
        }
        m.PathCost = 0;
        m.AiFlags &= ~CreatureFlags.GhostLike;
        m.LockedTarget = -1;
        if ((m.AiFlags & CreatureFlags.Gone) != 0)
        {
            return;
        }
        if (frame.ViewOwnCamera || member != frame.Steered)
        {
            body.Visible = 1;
        }
        if ((m.AiFlags & CreatureFlags.Unseen) != 0)
        {
            seams.SetFade(member, -1, (sbyte)m.FadeLevel, FadeOutLimit, FadeTime);
            body.LightFlags &= unchecked((byte)~FadedLight);
        }
        else if ((m.AiFlags & (CreatureFlags.Hidden | CreatureFlags.Hiding)) != 0)
        {
            m.AiFlags |= CreatureFlags.Hidden;
            seams.SetFade(member, -1, (sbyte)m.FadeLevel, FadeOutLimit, FadeTime);
            body.LightFlags |= FadedLight;
        }
        else
        {
            seams.SetFade(member, -1, (sbyte)m.FadeLevel, 0, FadeTime);
            body.LightFlags &= unchecked((byte)~FadedLight);
        }
    }

    // orig: MonsterUpdatePC_ (monster.c); the copy, as the original behaves
    // C: some words are moved as integers, the others loaded and stored through the FPU (which quiets a signalling NaN): kept word by word
    private void Copy(Creature m, WorldObject body, Creature l, WorldObject leaderBody, int member, int leader)
    {
        m.Position = l.Position;
        body.FallTime = X87.LoadStore(leaderBody.FallTime);
        m.Flags2 = (l.Flags2 & MoveFlags2.Ladder) != 0 ? m.Flags2 | MoveFlags2.Ladder : m.Flags2 & ~MoveFlags2.Ladder;
        m.Angles = new Vec3(l.Angles.X, X87.LoadStore(l.Angles.Y), X87.LoadStore(l.Angles.Z));
        var o = l.Orientation;
        m.Orientation = new Mat3(o.M00, X87.LoadStore(o.M01), X87.LoadStore(o.M02), o.M10, o.M11, X87.LoadStore(o.M12), o.M20, o.M21, X87.LoadStore(o.M22));
        var view = state.CameraRotation[leader];
        state.CameraRotation[member] = new Vec3(X87.LoadStore(view.X), X87.LoadStore(view.Y), X87.LoadStore(view.Z));
    }
}
