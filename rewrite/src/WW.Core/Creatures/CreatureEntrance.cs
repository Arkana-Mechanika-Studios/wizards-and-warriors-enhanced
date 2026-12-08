using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>The callees of <see cref="CreatureEntrance"/>: the record's and the body's loads, the set-up's rules, the ground, the object list, the animations, the NPCs.</summary>
// new: the calls MonsterEntry_ (monster.c) makes, one member each
public interface ICreatureEntranceSeams
{
    /// <summary>The slot's record cleared (<c>memset_</c> of 0x2A8 bytes), its body pointer (+4) and in-use word (+8) 0.</summary>
    void Clear(int mon);

    /// <summary>The template's record of the kind is read and becomes the creature's (<c>MonRec_Load_</c>, its answer stored at +0).</summary>
    void LoadRecord(int mon, int kind);

    /// <summary>The creature's body made (<c>LoadMonsterGFX_</c>: its model by the template's word +0xB0, the angles).</summary>
    void LoadBody(int mon, int kind, Vec3 angles);

    /// <summary>The record set up from its template at the place (<c>InitMONSToMonster_</c>).</summary>
    void Init(int mon, int kind, Vec3 at, Vec3 angles);

    /// <summary>The place set on the ground under it (<c>D6_AdjustBase_</c> with lift 0).</summary>
    Vec3 AdjustBase(Vec3 at);

    /// <summary>The body listed in the world at the creature's place and its collision base set (<c>AddOList_</c>, <c>GraphObj_CalcCollBase_</c>).</summary>
    void File(int mon);

    /// <summary>Its loot rolled from its template (<c>MakeMonInventory_</c> with 0x38).</summary>
    void MakeLoot(int mon);

    /// <summary>Its worn items rolled and hung on it (<c>MakeMonAttachList_</c> into a cleared list, then <c>SetMonEquipment_</c> with the flags).</summary>
    void Dress(int mon, int flags);

    /// <summary>The creature's body (its +0x7D and +0x7E bytes, its model's lift).</summary>
    WorldObject Body(int mon);

    /// <summary>Whether its template may wait under ground (the template's byte +0x132, bit 8).</summary>
    bool MayWaitUnderGround(int mon);

    /// <summary>A hold trigger added for it: the party within <paramref name="radius"/> wakes it (<c>gHoldTriggerMon</c>, <c>gHoldTriggerRad</c>).</summary>
    void Hold(int mon, float radius);

    /// <summary>Its ready animation for a cause (<c>Anim_Ready_</c> with the cause and -1, -1).</summary>
    int ReadyAnimation(int mon, int cause);

    /// <summary>Its dead-down animation (<c>Anim_DeadDown_</c> with 0x1A and -1, -1).</summary>
    int DeadDownAnimation(int mon);

    /// <summary>An animation played (<c>IntrMonsterAnimSet_</c>: the animation, the one after it, and -1, -1).</summary>
    void PlayAnimation(int mon, int animation, int next);

    /// <summary>A fade begins (<c>Monster_SetFade_</c>: direction, level, last level, milliseconds a step).</summary>
    void Fade(int mon, int direction, int level, int target, int period);

    /// <summary>An NPC's set-up (<c>NpcInitNPC_</c>), after the active NPCs' count grew.</summary>
    void EnterNpc(int mon);
}

/// <summary>
/// A creature enters the level in a slot: its record cleared and loaded, its body made, its record set up at the place, set on the ground unless flag 8, its
/// body filed, its loot and worn items rolled; then the entry flags: 0x10 buries a type that may wait under ground (with 0x40, or on levels 0, 3 and 11),
/// held by a trigger unless 0x20, and gives it flag 1; 1 stands it in its waiting animation; 4 fades it in; 2 lays it dead; an NPC's type sets it up as one.
/// </summary>
// orig: MonsterEntry_ (monster.c); as the original behaves
public sealed class CreatureEntrance(CreatureTable table, ICreatureEntranceSeams seams)
{
    private const int StaysWhereSet = 0x08, Burrows = 0x10, Searched = 0x40, NoHold = 0x20, Waits = 0x01, FadesIn = 0x04, LiesDead = 0x02;
    private const float HoldRadius = 4096f;
    // orig: MonsterEntry_ (monster.c); its constants (-512.0, a double) and (2.0, a float)
    private const double ShadowBelow = -512.0;
    private const float LiftScale = 2f;
    private const int WaitAnimation = 250, WaitingAction = 13, WaitingArgument = 14;
    private const int DeadCause = 0x1A, DeadAction = 7, DeadState = 3, FadeLevel = 8, FadePeriodMs = 500;
    private const int MostActiveNpcs = 128;

    /// <summary>The active NPCs counted (<c>numActiveNpc</c>): an NPC's entry adds one.</summary>
    public int ActiveNpcs { get; set; }

    /// <summary>Creature <paramref name="mon"/> of <paramref name="kind"/> enters at <paramref name="at"/>, turned by the heading of <paramref name="angles"/>, with the entry flags.</summary>
    /// <param name="mon">Its slot.</param>
    /// <param name="kind">Its template's record id.</param>
    /// <param name="at">Its place.</param>
    /// <param name="angles">Its angles; the pitch and roll are set to 0 (the caller's vector too, in the original).</param>
    /// <param name="flags">The entry flags.</param>
    /// <param name="spoke">The level (<c>gSpokeNumber</c>).</param>
    public void Enter(int mon, int kind, Vec3 at, Vec3 angles, int flags, int spoke)
    {
        seams.Clear(mon);
        seams.LoadRecord(mon, kind);
        angles = new Vec3(0f, angles.Y, 0f);
        seams.LoadBody(mon, kind, angles);
        seams.Init(mon, kind, at, angles);
        var c = table[mon];
        if ((flags & StaysWhereSet) == 0)
        {
            c.Position = seams.AdjustBase(c.Position);
        }
        seams.File(mon);
        seams.MakeLoot(mon);
        seams.Dress(mon, flags);
        if (flags != 0)
        {
            flags = Bury(mon, c, flags, spoke);
            Wait(mon, c, flags);
            if ((flags & FadesIn) != 0)
            {
                seams.Fade(mon, -1, FadeLevel, 0, FadePeriodMs);
            }
            LieDead(mon, c, flags);
        }
        if (c.Species != 0)
        {
            ActiveNpcs++;
            if (ActiveNpcs >= MostActiveNpcs)
            {
                throw new InvalidOperationException("more than 127 active NPCs (the original's D6Err_)");
            }
            seams.EnterNpc(mon);
        }
    }

    // 0x10, with 0x40 or on levels 0, 3 and 11, for a type that may wait under ground: its offset flag, its shadow below its model (minus twice the model's
    // lift, minus 512), its body hidden, flag 1; held by a trigger of 4,096 unless 0x20 (single play)
    // orig: MonsterEntry_ (monster.c)
    private int Bury(int mon, Creature c, int flags, int spoke)
    {
        if ((flags & Burrows) == 0 || ((flags & Searched) == 0 && spoke is not (0 or 3 or 11)) || !seams.MayWaitUnderGround(mon))
        {
            return flags;
        }
        var body = seams.Body(mon);
        c.AiFlags |= CreatureFlags.HasPositionOffset;
        c.ShadowOffset = (float)(-((double)body.ModelLift * LiftScale) + ShadowBelow);
        body.Visible = 0;
        flags |= Waits;
        body.ShadowTexture = WorldObject.NoShadow;
        if ((flags & NoHold) == 0)
        {
            seams.Hold(mon, HoldRadius);
        }
        return flags;
    }

    // flag 1: the waiting animation (250) played, its ready animation after it, action 13 with argument 14, no gait, its phase clock 0, its animation its
    // sequence
    // orig: MonsterEntry_ (monster.c)
    private void Wait(int mon, Creature c, int flags)
    {
        if ((flags & Waits) == 0)
        {
            return;
        }
        seams.PlayAnimation(mon, WaitAnimation, seams.ReadyAnimation(mon, 0));
        c.Action = WaitingAction;
        c.ActionArg = WaitingArgument;
        c.Gait = 0;
        c.PhaseClock = 0;
        c.ActionAnimation = c.AnimSeq;
    }

    // flag 2: its dead-down animation played, action and argument 7, no gait, its hit points 0, its animation its sequence, its death state 3
    // orig: MonsterEntry_ (monster.c)
    private void LieDead(int mon, Creature c, int flags)
    {
        if ((flags & LiesDead) == 0)
        {
            return;
        }
        seams.PlayAnimation(mon, seams.DeadDownAnimation(mon), -1);
        c.Gait = 0;
        c.HitPoints = 0;
        c.Action = DeadAction;
        c.ActionArg = DeadAction;
        c.ActionAnimation = c.AnimSeq;
        c.PhaseClock = 0;
        c.DeathState = DeadState;
    }
}
