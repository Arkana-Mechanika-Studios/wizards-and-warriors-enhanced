using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Walking;
using WW.Core.World;
using MoveFlags = WW.Core.Physics.MoveFlags;
using VectorMath = WW.Core.Collision.VectorMath;

namespace WW.Core.Creatures;

/// <summary>
/// One creature's turn: the bookkeeping before its walk, the walk and the move, and what it decides next. The blow itself, the animation's frames and the damage are named seams.
/// </summary>
// orig: MonsterUpdateMON_ (monster.c); as the original behaves, less its world_move_ (CreatureWalker) and the timed damage (TurnDamage)
// tests: WorldMoveOracleTests
public sealed partial class CreatureTurn(CreatureTable table, ObjectWorld world, PartyMotion party, CreatureDecisions decisions, CreatureTurning turning, GameRandom random, ICreatureTurnSeams seams)
{
    private const byte MovedBit = 0x02;
    private const byte BreathingBit = 0x01;
    private const int EyeTypeBit = 0x10;
    private const int EyesAlwaysShutType = 0x57;
    private const int EyeShut = 5;
    private const int EyePartsMost = 9;
    /// <summary>The eye frame of an open eye; a dead creature's eyes are shown at this frame.</summary>
    public const int EyeOpen = 6;
    private const int NeverWalksType = 33;
    private const int AirClockPeriod = 4000;
    private const int AirUse = 4;
    private const int BumpedPathCost = 250;
    private const double ShadowRate = 768.0;
    private const double ShadowScale = 0.001;
    private const double MouthOffset = 192.0;
    private const double SwimRollScale = 1.0 / 256.0;
    private const float GreetReachMinimum = 2048f;
    private const float GreetRadiusFloor = 512f;
    private const double GreetFlyingExtra = 1024.0;
    private const float Tenth1000 = 1e-4f;
    private const int FadeUp = 1, FadeDownTarget = 8, FadePeriodMs = 500, FadeFloorSmallType = 4;
    private const int KindFadeFloorBit = 0x04;
    private const int TypeSinksLikeBodyA = 0x14, TypeSinksLikeBodyB = 0x17;
    private const double SinkStep = -1.0;
    private const int SinkPeriod = 100;

    /// <summary>The whole turn of one creature for one frame.</summary>
    public void Run(int mon, int ticks, in TurnFrame frame)
    {
        var c = table[mon];
        var body = world.CreatureObjects[mon];
        var ms = frame.Walk.FrameMs;
        decisions.ValidateTarget(mon);
        c.Flags2 = (MoveFlags2)((byte)c.Flags2 & ~MovedBit);
        var gameMs = frame.GameMs;
        RunOutEnchants(mon, c, gameMs, frame);
        if (c.FadeDirection != 0)
        {
            Fade(mon, c, body, ms);
        }
        if (frame.CreaturesStopped)
        {
            return;
        }
        if (ticks > 0)
        {
            seams.Animate(mon, ticks);
        }
        if (c.Action == CreatureAction.Dead)
        {
            SinkTheDead(mon, c, body, ms, frame);
        }
        Blink(mon, c, ticks);
        if ((c.AiFlags & CreatureFlags.Vanishing) != 0)
        {
            Vanish(mon, c, body, frame);
            if ((c.AiFlags & CreatureFlags.Gone) != 0)
            {
                return;
            }
            c.AiFlags |= CreatureFlags.VanishStarted;
        }
        EaseShadow(mon, c, body, ms);
        c.PathCost = c.PathCost > ms ? c.PathCost - ms : 0;
        if (c.Voice is { } voice)
        {
            voice.Idle = voice.Idle > ms ? (short)(voice.Idle - (short)ms) : 0;
            voice.Growl = voice.Growl > ms ? (short)(voice.Growl - (short)ms) : 0;
        }
        if (c.DeathState is DeathStates.Alive or DeathStates.Mount)
        {
            c.PhaseClock = (uint)gameMs >= c.PhaseClock ? 0 : c.PhaseClock - (uint)gameMs;
        }
        decisions.WearOffAfflictions(mon, gameMs, frame.PhaseMultiplier);
        if (c.Action == CreatureAction.Waiting && c.PhaseClock < 1)
        {
            var next = (c.AiFlags & CreatureFlags.IdleWhenFreed) != 0 ? -1 : 0;
            c.ActionArg = (short)next;
            c.Action = (ushort)next;
            c.PhaseClock = 0;
        }
        if (c.Action != CreatureAction.Waiting)
        {
            c.Afflictions[Affliction.Asleep] = 0;
            c.Afflictions[Affliction.Paralyzed] = 0;
        }
        if (c.Action is CreatureAction.Ready or CreatureAction.Walking or CreatureAction.Waiting)
        {
            c.ActionTimer = 0;
        }
        if ((c.AiFlags & CreatureFlags.SpecialKind) != 0)
        {
            c.Air = c.AirMax;
        }
        else if (frame.Authority)
        {
            seams.TimedDamage(mon, frame);
        }
        if (NpcHeld(mon, c, frame))
        {
            return;
        }
        Breathe(mon, c, gameMs, frame);
        if (c.Riding != CreatureTable.NoTarget && table[c.Riding].DeathState == DeathStates.Mount)
        {
            return;
        }
        if (c.Mount != CreatureTable.NoTarget && c.DeathState != DeathStates.Mount)
        {
            return;
        }
        var sub = mon;
        var mover = c;
        if (c.Riding != CreatureTable.NoTarget)
        {
            sub = c.Riding;
            mover = table[sub];
            mover.Flags2 = (MoveFlags2)((byte)mover.Flags2 & ~MovedBit);
            mover.Target = c.Target;
            mover.TargetFlag = c.TargetFlag;
            mover.WalkDistance = c.WalkDistance;
            mover.WalkGoal = new Vec3(c.WalkGoal.X, (float)((double)c.WalkGoal.Y + world.CreatureObjects[sub].ModelLift - body.ModelLift), X87.LoadStore(c.WalkGoal.Z));
        }
        var move = seams.Walk(mon, sub, seams.SensePhysics(sub));
        if (move is not { } m)
        {
            if (c.DeathState == DeathStates.Alive)
            {
                Decide(mon, c, frame);
            }
            return;
        }
        var (wallHit, hitObject) = seams.Move(m);
        if (c.RiseLimit != 0f && X87.Above(c.Position.Y, m.OldPosition.Y))
        {
            c.Position = c.Position with { Y = m.OldPosition.Y };
        }
        if (frame.MultiPlayer && frame.Controller)
        {
            seams.NetPush();
        }
        seams.PushedObjects();
        if (c.DeathState is not (DeathStates.Alive or DeathStates.Mount))
        {
            return;
        }
        if ((wallHit & 8) != 0)
        {
            mover.PathCost = BumpedPathCost;
        }
        if (hitObject != 0)
        {
            if (frame.Authority && ObjectRef.Of(hitObject).IsCreature)
            {
                decisions.Bumped(sub, ObjectRef.Of(hitObject).Index);
                if (mon != sub)
                {
                    decisions.SetTarget(mon, mover.Target, mover.TargetFlag);
                }
            }
        }
        else
        {
            mover.LastBump = -1;
        }
        if (sub != mon)
        {
            seams.MountFollows(sub, mover.Mount);
        }
        else if (mover.Mount != CreatureTable.NoTarget)
        {
            seams.MountFollows(mon, mover.Mount);
        }
        Decide(mon, c, frame);
    }

    // orig: MonsterUpdateMON_ (monster.c);: an NPC greets the banner leader, anyone else looks to its fight
    private void Decide(int mon, Creature c, in TurnFrame frame)
    {
        if (!frame.Authority || c.Target == CreatureTable.NoTarget)
        {
            return;
        }
        var target = c.Target;
        if (c.Species != 0 && c.Npc is { TalkingTo: -1 } && target < CreatureTable.PartySlots)
        {
            Greet(mon, c, table[target].Group, frame);
            return;
        }
        if (c.Action is CreatureAction.Ready or CreatureAction.Walking && seams.CanSee(mon, c.Target) && turning.FacingTarget(mon, c.Target))
        {
            decisions.ChooseAction(mon);
        }
    }

    // orig: MonsterUpdateMON_ (monster.c);: the NPC goes to the banner leader and greets within its sight range
    private void Greet(int mon, Creature c, byte row, in TurnFrame frame)
    {
        var leader = frame.BannerLeader[row];
        decisions.SetTarget(mon, CreatureTable.NoTarget, 0);
        c.AiFlags &= ~CreatureFlags.LostSight;
        if (c.NpcBusyFor[leader] != 0 || c.Npc!.Value.BusyTime > 0 || c.NpcWait[leader] > 0)
        {
            return;
        }
        decisions.SetTarget(mon, leader, 1);
        if (c.Action is CreatureAction.Ready or CreatureAction.Walking)
        {
            var myRadius = world.CreatureObjects[mon].ModelRadius;
            if (X87.Below(myRadius, GreetRadiusFloor))
            {
                myRadius = GreetRadiusFloor;
            }
            var theirRadius = world.CreatureObjects[leader].ModelRadius;
            if (X87.Below(theirRadius, GreetRadiusFloor))
            {
                theirRadius = GreetRadiusFloor;
            }
            var reach = (float)((double)myRadius + theirRadius + GreetRadiusFloor);
            if ((c.Flags & MoveFlags.Hover) != 0)
            {
                reach = (float)(reach + GreetFlyingExtra);
            }
            if (X87.Below(reach, GreetReachMinimum))
            {
                reach = GreetReachMinimum;
            }
            if (!decisions.InRange(mon, leader, reach))
            {
                c.AiFlags |= CreatureFlags.LostSight;
            }
        }
        var delta = VectorMath.Delta(c.Position, table[leader].Position);
        if (X87.Above(c.NpcGreetRange, (float)X87.Sqrt(VectorMath.Dot(delta, delta))) && c.NpcGreeted[leader] == 0 && seams.NpcSees(mon, leader))
        {
            seams.NpcGreets(mon, leader);
        }
    }

    /// <summary>The creature's timed enchantments run out with game time.</summary>
    // orig: CheckEnchants_ (enchants.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the time left is a 64-bit integer times the 1e-4 scale of the phase, cut with __CHP; what remains is scaled back by fistp to a 64-bit integer, of which the low word is stored
    public void RunOutEnchants(int mon, Creature c, int gameMs, in TurnFrame frame)
    {
        if (!frame.Authority)
        {
            return;
        }
        var removed = false;
        var i = 0;
        while (i < c.EnchantCount)
        {
            var scale = (float)(frame.PhaseMultiplier * (double)Tenth1000);
            var period = X87.Chop((double)(uint)c.EnchantTime[i] * scale);
            if (gameMs >= period)
            {
                seams.RemoveEnchant(mon, i);
                removed = true;
            }
            else
            {
                c.EnchantTime[i] = X87.ChopLowWord((double)(period - gameMs) / scale);
                i++;
            }
        }
        if (removed)
        {
            seams.NetState(mon);
        }
    }

    /// <summary>One frame of a fade: the level moves by a step when its clock runs out; a period of 0 or less steps once a frame (BUG: the original spins).</summary>
    // orig: Monster_DoFade_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public void Fade(int mon, Creature c, WorldObject body, int ms)
    {
        c.FadeClock = (short)(c.FadeClock - (short)ms);
        if (c.FadeClock > 0)
        {
            return;
        }
        var steps = c.FadePeriod > 0 ? 0 : 1;
        while (c.FadeClock <= 0 && c.FadePeriod > 0)
        {
            c.FadeClock = (short)(c.FadeClock + c.FadePeriod);
            steps++;
        }
        while (steps-- > 0 && c.FadeDirection != 0)
        {
            if (c.FadeDirection > 0)
            {
                c.FadeLevel = (byte)(c.FadeLevel + 1);
                if ((sbyte)c.FadeLevel > (sbyte)c.FadeTarget)
                {
                    c.FadeDirection = 0;
                    c.FadeClock = 0;
                    c.FadeLevel = c.FadeTarget;
                    if ((c.AiFlags & CreatureFlags.Hiding) != 0)
                    {
                        c.AiFlags = (c.AiFlags & ~(CreatureFlags.Hidden | CreatureFlags.Hiding)) | CreatureFlags.Hidden;
                        body.LightFlags |= 8;
                    }
                }
            }
            else
            {
                var floor = (sbyte)c.FadeTarget;
                if (c.Type is { } type && (type.KindFlags & KindFadeFloorBit) != 0 && floor < FadeFloorSmallType)
                {
                    floor = FadeFloorSmallType;
                }
                c.FadeLevel = (byte)(c.FadeLevel - 1);
                if ((sbyte)c.FadeLevel < floor)
                {
                    c.FadeLevel = (byte)floor;
                    c.FadeDirection = 0;
                    c.FadeClock = 0;
                }
            }
            SetTranslucency(body, (sbyte)c.FadeLevel);
        }
    }

    // orig: GraphObj_SetTL_ (graphobj.c); the object's translucency, the top nibble of its word at +0x74
    private static void SetTranslucency(WorldObject body, int level) => body.LightFlags = (byte)((body.LightFlags & 0x0F) | ((level < 0 ? 0 : level > 8 ? 8 : level) << 4));

    /// <summary>A fade begins: the level now, its direction, the last level and the milliseconds per step.</summary>
    // orig: Monster_SetFade_ (monster.c); as the original behaves (C: GraphObj_SetTL_ gets the level as a signed byte); tests: WorldMoveOracleTests
    public void BeginFade(int mon, Creature c, WorldObject body, int direction, int level, int target, int period, in TurnFrame frame)
    {
        c.FadeLevel = (byte)level;
        c.FadeDirection = (sbyte)direction;
        c.FadePeriod = (short)period;
        c.FadeClock = (short)period;
        c.FadeTarget = (byte)target;
        SetTranslucency(body, FadeStart(c));
        if (frame.MultiPlayer && frame.Controller)
        {
            seams.NetFade(mon);
        }
    }

    /// <summary>The creature starts to vanish, or leaves play when the fade is done.</summary>
    // orig: MonsterVanish_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public void Vanish(int mon, Creature c, WorldObject body, in TurnFrame frame)
    {
        if ((c.AiFlags & CreatureFlags.Gone) != 0)
        {
            return;
        }
        if ((c.AiFlags & CreatureFlags.Vanishing) == 0)
        {
            c.AiFlags |= CreatureFlags.Vanishing;
            var floor = c.Type is { } type && (type.KindFlags & KindFadeFloorBit) != 0 ? FadeFloorSmallType : 0;
            BeginFade(mon, c, body, FadeUp, body.LightFlags >> 4 < floor ? floor : body.LightFlags >> 4, FadeDownTarget, FadePeriodMs, frame);
        }
        if (c.FadeDirection == 0 && frame.Authority && mon >= CreatureTable.PartySlots)
        {
            seams.VanishRemove(mon);
        }
    }

    /// <summary>A dead body sinks by steps until its time is up; then it vanishes.</summary>
    // orig: SinkTheDead_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: the sinking body stands on a tile (+0x24 of its object); fields +0x60 and +0x64 are the sink floor and its step timer here
    public void SinkTheDead(int mon, Creature c, WorldObject body, int ms, in TurnFrame frame)
    {
        if (mon < CreatureTable.PartySlots || c.Type is not { } type || c.Action != CreatureAction.Dead)
        {
            return;
        }
        var done = false;
        if (body.TileX != -1)
        {
            if (X87.Above(c.Position.Y, c.RiseLimit))
            {
                if (c.SinkClock > ms)
                {
                    c.SinkClock -= ms;
                }
                else
                {
                    c.Position = c.Position with { Y = (float)(c.Position.Y + SinkStep) };
                    c.SinkClock = SinkPeriod;
                }
            }
            else
            {
                c.SinkClock = 0;
                done = true;
            }
        }
        if (c.FallStart > ms)
        {
            c.FallStart -= ms;
        }
        else
        {
            c.FallStart = 0;
            done = true;
        }
        if (type.TypeId is TypeSinksLikeBodyA or TypeSinksLikeBodyB && (c.AnimSeq == seams.DyingAnimation(mon) || c.AnimSeqBack == seams.DyingAnimation(mon)))
        {
            done = true;
        }
        if (done && (c.AiFlags & CreatureFlags.VanishStarted) == 0 && (c.AiFlags & CreatureFlags.Gone) == 0)
        {
            Vanish(mon, c, body, frame);
            c.AiFlags |= CreatureFlags.VanishStarted;
        }
    }

    // orig: MonsterUpdateMON_ (monster.c);: the eye blink: two random draws, then the drawing's seam
    private void Blink(int mon, Creature c, int ticks)
    {
        if ((c.Type!.KindFlags & EyeTypeBit) == 0)
        {
            return;
        }
        int eyes;
        if (c.Type.TypeId == EyesAlwaysShutType)
        {
            eyes = EyeShut;
        }
        else if (c.DeathState != DeathStates.Alive)
        {
            eyes = EyeOpen;
        }
        else if (BlinkDraw(c, ticks) is { } drawn)
        {
            eyes = drawn;
        }
        else
        {
            return;
        }
        ShowEyes(mon, c, eyes);
    }

    /// <summary>Which eye polygons show: frames 5 and up are shown or hidden in the model's polygon flags; the bytes 5 and 6 are what the next blink reads.</summary>
    // orig: TwiddleEyes_ (monster.c), GraphObj_HidePolys_ (graphobj.c); as the original behaves; tests: WorldMoveOracleTests
    public void ShowEyes(int mon, Creature c, int frame)
    {
        SetEyes(c, frame);
        seams.Eyes(mon, frame);
    }

    /// <summary>A creature whose type has eyes is loaded with them shut (frame 5), as the load dresses it (the walk left them unset, so no blink reopened them).</summary>
    // orig: SegRead_SetMonAttachments_ (segwrite.c); as the original behaves: TwiddleEyes_ (gobj, 5) when the template's byte +0x131 has bit 0x10
    public static void ShutEyesAtLoad(Creature c)
    {
        if (c.Type is { } type && (type.KindFlags & EyeTypeBit) != 0)
        {
            ShutEyes(c);
        }
    }

    /// <summary>The eyes are shut (frame 5): a creature's at its load, a member's when its costume is dressed (PCMSetCostume_).</summary>
    // orig: TwiddleEyes_ (monster.c); with 5, the polygon flags only (the drawing's seam is not called at a load)
    public static void ShutEyes(Creature c) => SetEyes(c, EyeShut);

    // the polygon flags TwiddleEyes_ writes: frames 5 and 6 hidden, then the one asked for shown, each only below the model's group count
    // orig: TwiddleEyes_ (monster.c), GraphObj_HidePolys_ (graphobj.c); as the original behaves
    private static void SetEyes(Creature c, int frame)
    {
        var limit = c.EyeParts < EyePartsMost ? c.EyeParts : EyePartsMost;
        if (EyeShut < limit)
        {
            c.EyeShutShown = 0;
        }
        if (EyeOpen < limit)
        {
            c.EyeOpenShown = 0;
        }
        if (frame == EyeShut && frame < limit)
        {
            c.EyeShutShown = 1;
        }
        else if (frame == EyeOpen && frame < limit)
        {
            c.EyeOpenShown = 1;
        }
    }

    /// <summary>The eyes' two random draws: which frame to show this tick, or none.</summary>
    // orig: MonsterUpdateMON_ (monster.c), MonsterUpdatePC_ (monster.c); the blink both turns share
    public int? BlinkDraw(Creature c, int ticks)
    {
        if (c.EyeShutShown != 0)
        {
            if (ticks == 0 || random.Next(16 / ticks) != 0)
            {
                return null;
            }
            return EyeOpen + random.Next(3);
        }
        if (c.EyeOpenShown != 0)
        {
            return EyeShut;
        }
        return ticks == 0 || random.Next(8 / ticks) != 0 ? null : EyeShut;
    }

    // orig: MonsterUpdateMON_ (monster.c)
    // the shadow's offset eases back to 0, in float arithmetic of the frame's milliseconds
    private void EaseShadow(int mon, Creature c, WorldObject body, int ms)
    {
        if ((c.AiFlags & CreatureFlags.HasPositionOffset) == 0)
        {
            return;
        }
        var amount = (float)(ms * ShadowRate * ShadowScale);
        body.Visible = 1;
        if (!X87.BelowOrEqual(c.ShadowOffset, amount))
        {
            c.ShadowOffset = (float)((double)c.ShadowOffset - amount);
        }
        else if (!X87.BelowOrEqual(-amount, c.ShadowOffset))
        {
            c.ShadowOffset = (float)((double)c.ShadowOffset + amount);
        }
        else
        {
            c.ShadowOffset = 0f;
            c.AiFlags &= ~CreatureFlags.HasPositionOffset;
            seams.Shadow(mon);
        }
    }

    /// <summary>Whether the party's stop spell holds this NPC: true while it is out of everyone's sight.</summary>
    // orig: MonsterNpcStop_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    public bool NpcHeld(int mon, Creature c, in TurnFrame frame)
    {
        if (frame.NpcStopMs <= 0 || !frame.NpcsStopped.Contains((short)mon))
        {
            return false;
        }
        var limit = (double)((frame.ViewDistance + 1) << 10);
        foreach (var slot in world.Party)
        {
            var delta = VectorMath.Delta(c.Position, table[slot].Position);
            if (X87.Above(limit, (float)X87.Sqrt(VectorMath.Dot(delta, delta))))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Air running out under water; the drowning itself is a seam.</summary>
    // orig: BreathUnderwater_ (monster.c); as the original behaves; tests: WorldMoveOracleTests
    // C: a creature's mouth is 192 below its head, a member following its row uses its leader's height; the swim roll is half the whole height, times the roll, times 1/256, rounded with the 192 to a float
    public void Breathe(int mon, Creature c, int gameMs, in TurnFrame frame)
    {
        c.Flags2 = (MoveFlags2)((byte)c.Flags2 & ~BreathingBit);
        if (!frame.Authority || c.DeathState != 0)
        {
            return;
        }
        var isMember = mon < CreatureTable.PartySlots;
        if ((c.Flags & MoveFlags.InWater) == 0)
        {
            if (c.AirMax > c.Air)
            {
                Refreshed(mon, isMember);
            }
            return;
        }
        var height = X87.Chop(isMember && (c.AiFlags & CreatureFlags.GhostLike) != 0 ? table[frame.BannerLeader[c.Group]].Height : c.Height);
        var swim = 0f;
        if (isMember && frame.SwimRollEnabled && frame.SwimRoll[mon] != 0f)
        {
            swim = (float)((height / 2) * (double)frame.SwimRoll[mon] * SwimRollScale);
        }
        var mouth = (double)height + c.Position.Y - (float)(swim + MouthOffset);
        if (!X87.Below(mouth, c.WaterY))
        {
            if (c.AirMax > c.Air)
            {
                Refreshed(mon, isMember);
            }
            return;
        }
        c.Flags2 |= (MoveFlags2)BreathingBit;
        if (c.AirClock > frame.Walk.FrameMs)
        {
            c.AirClock -= frame.Walk.FrameMs;
            return;
        }
        c.AirClock = AirClockPeriod;
        var use = AirUse;
        if (frame.Walk.Ramping)
        {
            c.AirDamage += gameMs;
            if (use > X87.Chop(c.AirDamage / (frame.PhaseMultiplier * (double)Tenth1000)))
            {
                use = 0;
            }
        }
        if (use != 0)
        {
            seams.UseAir(mon, use);
            c.AirDamage = 0;
        }
        var bubbles = (c.AiFlags & CreatureFlags.GhostLike) == 0;
        if (c.Type is { } type && (type.KindFlags & 8) != 0)
        {
            c.Air = c.AirMax;
            bubbles = false;
        }
        if (c.Air <= 0)
        {
            c.Air = 0;
            seams.Drown(mon);
            return;
        }
        if (bubbles)
        {
            seams.Bubbles(mon);
        }
        if (isMember)
        {
            party.PanelDirty[mon] = true;
            seams.NetState(mon);
        }
    }

    // orig: BreathUnderwater_ (monster.c); the air comes back; for a member the panel is drawn again and the network told
    private void Refreshed(int mon, bool isMember)
    {
        seams.RefreshAir(mon);
        if (isMember)
        {
            party.PanelDirty[mon] = true;
            seams.NetState(mon);
        }
    }
}
