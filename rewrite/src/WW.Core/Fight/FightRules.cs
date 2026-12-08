using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>
/// The start of a deed of the fight: the blow is chosen and its animation started, and what it will do is queued until the animation's frame (<see cref="AttackQueue"/>).
/// Also the wait an attacker keeps when it cannot strike, and how long an action takes.
/// </summary>
// orig: OpFight_ (combat.c), OpBite_ (combat.c), CheckGag_ (combat.c), MonsterSetAttackWait_ (combat.c)
// orig: MonsterRampTime_ (monster.c), FightRampAdjust_ (monster.c)
// as the original behaves; tests: WW.FunctionTests FightAdapters
public sealed class FightRules(CreatureTable table, Party party, IReadOnlyList<ItemKind> items, AttackQueue queue, GameRandom random, IFightSeams seams)
{
    private const int ThrowSequence = 80, BowSequence = 70, BiteSequence = 120, ClawSequence = 125, PunchSequence = 90, StrongPunchSequence = 91;
    private const int KickSequence = 93, StrongKickSequence = 94, StabSequence = 56, SwingSequence = 50, ThrustSequence = 49;
    private const int SwingSound = 579, ThrowSound = 581, BowSound = 7, BowStringSound = 6, AttackVoice = 4;
    private const int BareRightHand = 56, BareLeftHand = 57, AmmunitionSlot = 4, MemberBowDelay = 8, ShootingHand = 13;
    private const int SpoilMessage = 199;
    private const byte StyleBite = 4, StyleClaw = 2, StyleStab = 8, StyleReturns = 0x20, StylePunch = 0x40, StyleKick = 0x80;
    private const byte SpecialBlow = 1, OffHandFollows = 2;
    private const int SpecialBlowChance = 25;
    private const int MinimumWait = 500;
    private const float MissileSpeed = 4096f;
    private const int FlusteredRoll = 20, DazedRoll = 24;
    private const double WaitScale = 1e-4;

    /// <summary>The animation the last deed chose (<c>gIAnimset</c>): a scratch value other code reads after the call.</summary>
    public int Animation { get; set; }

    /// <summary>
    /// A fighter starts a blow at a target: the weapon and hand, the style and its animation, then the queue's entries: the blow lands at the animation's frame, or
    /// a missile leaves the hand. A fighter that is not ready or walking, a target out of play, an affliction that spoils it, or a weapon that cannot be used stop it.
    /// </summary>
    // orig: OpFight_ (combat.c); as the original behaves
    // C: the two draws for the swing's sound and the voice come before the affliction's test; a monster's second hand is drawn for only when it has one;
    // the off-hand flag is taken off even when the blow does not start
    public void StartBlow(int mon, int target)
    {
        var c = table[mon];
        var offHand = (c.BlowFlags & OffHandFollows) != 0;
        if (offHand)
        {
            c.BlowFlags = (byte)(c.BlowFlags & ~OffHandFollows);
        }
        if (mon < 0 || target == CreatureTable.NoTarget || table[target].InUse == 0 || (c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking))
        {
            return;
        }
        Animation = seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        var swingSound = random.Next(2) == 0 ? SwingSound : 0;
        var voice = random.Next(2) != 0;
        if (Spoiled(mon, SpoilMessage))
        {
            return;
        }
        var lastOne = false;
        int skill, weaponSlot = 0, quiverSlot = 0, weapon, quiver;
        short hand = 0;
        if (mon < CreatureTable.PartySlots)
        {
            var pc = party[mon]!;
            skill = pc.SkillLevel(Skill.KungFu);
            if (skill > 0 && pc.Ready[0] == BareRightHand && pc.Ready[1] == BareLeftHand)
            {
                hand = (short)(random.Next(2) != 0 ? 1 : 0);
            }
            else if (offHand)
            {
                var second = pc.Ready[1];
                if (seams.MemberWeaponUnfit(mon, target, second) != 0 || items[pc.Items[second].Id].WeaponKind != ItemKind.CloseWeapon)
                {
                    SetAttackWait(mon);
                    return;
                }
                hand = 1;
            }
            else
            {
                seams.MemberReadyWeapons(mon, target);
            }
            weaponSlot = pc.Ready[hand];
            weapon = pc.Items[weaponSlot].Id;
            quiverSlot = pc.Ready[AmmunitionSlot];
            quiver = quiverSlot != -1 ? pc.Items[quiverSlot].Id : 0;
            var kind = items[weapon].WeaponKind;
            if (kind == ItemKind.ThrownWeapon)
            {
                lastOne = (items[weapon].Flags & ItemKind.Stacks) == 0 || pc.Items[weaponSlot].Charges <= 1;
            }
            else if (kind == ItemKind.Bow)
            {
                if (quiver == 0)
                {
                    seams.Log.Report(new FightReport(FightLine.NoAmmunition, mon, target, 0, 0, -1, 0));
                    return;
                }
                lastOne = (items[quiver].Flags & ItemKind.Stacks) == 0 || pc.Items[quiverSlot].Charges <= 1;
            }
        }
        else
        {
            skill = c.Type?.Skill ?? 0;
            var second = c.Equipment[1];
            if (second != -1 && random.Next(3) == 0 && seams.CreatureWeaponUnfit(mon, target, second) == 0)
            {
                hand = 1;
            }
            if (hand == 0)
            {
                seams.CreatureReadyWeapons(mon, target);
            }
            weapon = c.Equipment[hand];
            quiver = c.Equipment[4];
            var kind = items[weapon].WeaponKind;
            if (kind == ItemKind.ThrownWeapon)
            {
                lastOne = (items[weapon].Flags & ItemKind.Stacks) == 0 && (items[weapon].StyleB & StyleReturns) == 0;
            }
            else if (kind == ItemKind.Bow)
            {
                if (quiver is -1 or 0)
                {
                    return;
                }
                lastOne = (items[quiver].Flags & ItemKind.Stacks) == 0;
            }
        }
        var w = items[weapon];
        var thrown = 0;
        var keep = 0;
        var bow = false;
        var flying = 0;
        var verb = -1;
        var special = 0;
        switch (w.WeaponKind)
        {
            case ItemKind.CloseWeapon:
                voice = CloseStyle(mon, w, skill, offHand, ref verb, ref special, voice);
                Animation = seams.Animations.SwingAnimation(mon, Animation);
                break;
            case ItemKind.ThrownWeapon:
                swingSound = ThrowSound;
                verb = random.Next(2);
                voice = false;
                Animation = seams.Animations.ThrowAnimation(mon, ThrowSequence);
                flying = weapon;
                thrown = 1;
                keep = lastOne ? 0 : weapon;
                break;
            case ItemKind.Bow:
                verb = random.Next(2);
                bow = true;
                Animation = seams.Animations.BowAnimation(mon, BowSequence);
                voice = false;
                if (!seams.Animations.HasAnimation(mon, Animation))
                {
                    Animation = seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
                }
                var delay = mon < CreatureTable.PartySlots ? MemberBowDelay : c.Type?.BowDelay ?? 0;
                queue.AddKeyEvent(mon, Animation, delay, target, AttackQueue.KeyAttachItem, quiver, ShootingHand, BowStringSound);
                swingSound = BowSound;
                flying = quiver;
                break;
        }
        if (!seams.Animations.HasAnimation(mon, Animation))
        {
            Animation = seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        }
        c.AttackHand = hand;
        c.Action = CreatureAction.Attacking;
        c.ActionArg = (short)CreatureAction.Attacking;
        c.ActionAnimation = (short)Animation;
        seams.Animations.PlayAnimation(mon, Animation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
        if (flying != 0)
        {
            queue.AddMissile(Missile(mon, target, weapon, weaponSlot, bow ? quiver : weapon, bow ? quiverSlot : weaponSlot, bow, thrown, flying, keep));
        }
        else
        {
            if (voice)
            {
                var sound = seams.CreatureSound(mon, AttackVoice);
                if (sound != 0)
                {
                    seams.Sound(sound, mon);
                }
            }
            queue.AddDeed(mon, Animation, target, AttackQueue.DeedBlow, offHand ? 1 : 0);
        }
        queue.AddSound(mon, Animation, target, swingSound);
        seams.Log.Report(new FightReport(FightLine.Attack, mon, target, bow ? quiver : weapon, bow ? quiverSlot : weaponSlot, verb, special));
    }

    // the close weapon's style and animation; returns whether the attacker shouts
    // C: a punch tries the strong punch only above skill 3 and on a draw, a kick above skill 6; each falls back to the other sequence when the model lacks it,
    // and a punch the model cannot show at all becomes a stab or a swing
    private bool CloseStyle(int mon, ItemKind w, int skill, bool offHand, ref int verb, ref int special, bool voice)
    {
        if ((w.StyleB & StyleBite) != 0)
        {
            Animation = BiteSequence;
            return true;
        }
        if ((w.StyleB & StyleClaw) != 0)
        {
            Animation = seams.Animations.AnimationVariant(mon, ClawSequence, 2) + ClawSequence;
            return true;
        }
        if ((w.StyleA & StylePunch) != 0)
        {
            Animation = skill > 3 && random.Next(2) != 0 ? Either(mon, StrongPunchSequence, PunchSequence) : Either(mon, PunchSequence, StrongPunchSequence);
            if (!seams.Animations.HasAnimation(mon, Animation))
            {
                Animation = (w.StyleB & StyleStab) != 0 ? seams.Animations.AnimationVariant(mon, StabSequence, 4) + StabSequence : seams.Animations.AnimationVariant(mon, SwingSequence, 3) + SwingSequence;
            }
            return true;
        }
        if ((w.StyleA & StyleKick) != 0)
        {
            Animation = skill > 6 && random.Next(2) != 0 ? Either(mon, StrongKickSequence, KickSequence) : Either(mon, KickSequence, StrongKickSequence);
            return true;
        }
        // a plain weapon: the verb is the variant's number, the stab's two upper variants share one
        if ((w.StyleB & StyleStab) != 0)
        {
            var b = seams.Animations.AnimationVariant(mon, StabSequence, 4);
            Animation = b + StabSequence;
            if (seams.Animations.HasAnimation(mon, Animation))
            {
                verb = b != 1 ? 2 : b;
            }
            else
            {
                verb = seams.Animations.AnimationVariant(mon, SwingSequence, 3);
                Animation = verb + SwingSequence;
            }
        }
        else
        {
            verb = 0;
            Animation = ThrustSequence;
            if ((w.Flags & ItemKind.Thrusts) == 0 || !seams.Animations.HasAnimation(mon, ThrustSequence))
            {
                verb = seams.Animations.AnimationVariant(mon, SwingSequence, 3);
                Animation = verb + SwingSequence;
            }
        }
        if (!offHand && seams.Traits.TraitUsable(mon, (int)Trait.GiantStrike) && random.Next(100) < SpecialBlowChance)
        {
            table[mon].BlowFlags |= SpecialBlow;
            special = 1;
        }
        return voice;
    }

    // the wanted sequence, or the other when the model lacks it
    private int Either(int mon, int wanted, int other) => seams.Animations.HasAnimation(mon, wanted) ? wanted : other;

    // what the missile is given: the ammunition's dice and parry, the weapon's hit bonus and heft with the ammunition's added for a bow
    // C: a member's values are its items' own copies, a creature's its kinds'; a creature's slots are 0
    private MissileEvent Missile(int mon, int target, int weapon, int weaponSlot, int ammunition, int ammunitionSlot, bool bow, int thrown, int flying, int keep)
    {
        Dice dice;
        int parry, hit, heft;
        if (mon < CreatureTable.PartySlots)
        {
            var pc = party[mon]!;
            var a = pc.Items[ammunitionSlot];
            var wi = pc.Items[weaponSlot];
            dice = a.Damage;
            parry = a.Parry;
            hit = wi.HitBonus + (bow ? a.HitBonus : 0);
            heft = wi.Heft + (bow ? a.Heft : 0);
        }
        else
        {
            var a = items[ammunition];
            var wk = items[weapon];
            dice = a.Damage;
            parry = a.Parry;
            hit = wk.HitBonus + (bow ? a.HitBonus : 0);
            heft = wk.Heft + (bow ? a.Heft : 0);
        }
        return new MissileEvent
        {
            Creature = mon, Sequence = Animation, Target = target, Hand = thrown, Kind = flying, Speed = MissileSpeed, Tracking = 1, ThrownWord = keep, Weapon = weapon,
            Ammunition = ammunition, Slot = ammunitionSlot, Parry = parry, AccuracyBonus = hit, Heft = heft, DiceCount = dice.Count, DiceSides = dice.Sides, DiceBonus = dice.Bonus,
        };
    }

    /// <summary>A party member bites: its bite takes the bite's hand slot, its animation is the bite's or a lunge's, and the blow is queued like a close one.</summary>
    // orig: OpBite_ (combat.c); as the original behaves; C: no affliction spoils a bite; the queued blow's argument is -1
    public void StartBite(int member, int target)
    {
        if (member < 0 || target == CreatureTable.NoTarget || table[target].InUse == 0 || member >= CreatureTable.PartySlots)
        {
            return;
        }
        var c = table[member];
        if (c.Action != CreatureAction.Ready && c.Action != CreatureAction.Walking)
        {
            return;
        }
        Animation = seams.Animations.ReadyAnimation(member, AnimationSequences.Ready);
        var swingSound = random.Next(2) == 0 ? SwingSound : 0;
        var pc = party[member]!;
        pc.Ready[BiteHand] = BiteSlot;
        Animation = BiteSequence;
        if (!seams.Animations.HasAnimation(member, BiteSequence))
        {
            Animation = LungeSequence;
        }
        if (!seams.Animations.HasAnimation(member, Animation))
        {
            Animation = seams.Animations.ReadyAnimation(member, AnimationSequences.Ready);
        }
        c.Action = CreatureAction.Attacking;
        c.ActionArg = (short)CreatureAction.Attacking;
        c.AttackHand = BiteHand;
        c.ActionAnimation = (short)Animation;
        seams.Animations.PlayAnimation(member, Animation, seams.Animations.ReadyAnimation(member, AnimationSequences.Ready), -1, -1);
        queue.AddDeed(member, Animation, target, AttackQueue.DeedBlow, -1);
        queue.AddSound(member, Animation, target, swingSound);
        seams.Log.Report(new FightReport(FightLine.Attack, member, target, pc.Items[BiteSlot].Id, BiteSlot, -1, 0));
    }

    private const short BiteHand = 3, BiteSlot = 59;
    private const int LungeSequence = 102;

    /// <summary>An affliction spoils the attack: the flustered (9) by a draw of 20, the dazed (12) by one of 24, each above the creature's composure. True when it did.</summary>
    // orig: CheckGag_ (combat.c); as the original behaves; C: a creature that is both is tested for the first only when its draw spoils nothing
    public bool Spoiled(int mon, int message)
    {
        var c = table[mon];
        foreach (var (affliction, roll) in new[] { ((int)Affliction.Nauseous, FlusteredRoll), ((int)Affliction.Cursed, DazedRoll) })
        {
            if (c.Afflictions[affliction] != 0 && random.Next(roll) > c.Composure)
            {
                SetAttackWait(mon);
                seams.Log.Report(new FightReport(FightLine.Spoiled, mon, CreatureTable.NoTarget, 0, 0, message, affliction));
                return true;
            }
        }
        return false;
    }

    /// <summary>The attacker cannot strike: it waits in its ready stance for an action's time, at least half a second, scaled by the speed of game time.</summary>
    // orig: MonsterSetAttackWait_ (combat.c); as the original behaves; C: the phase clock is only raised, compared unsigned; the product is truncated
    public void SetAttackWait(int mon)
    {
        var c = table[mon];
        var t = AdjustActionTime(mon, ActionTimeOf(mon));
        c.Action = CreatureAction.Waiting;
        c.ActionTimer = 0;
        if (t < MinimumWait)
        {
            t = MinimumWait;
        }
        var wait = X87.Chop(t * ((double)PhaseMultiplier * (float)WaitScale));
        if ((uint)wait > c.PhaseClock)
        {
            c.PhaseClock = (uint)wait;
        }
        c.AttackHand = 0;
        c.ActionArg = (short)CreatureAction.Waiting;
        c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
        seams.Animations.PlayAnimation(mon, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1, -1);
    }

    /// <summary>A member's disarming ends in a wait: in the disarming action (16) it takes the wait (12) for its action's time, its action's animation
    /// <paramref name="sequence"/> played, then its ready stance; with only the argument 16, the argument and the time.</summary>
    // orig: SetMonsterWait_ (d6spoke.c); as the original behaves: MonsterRampTime_ (with its draw) times UserPhaseMult times 1e-4f, truncated
    public void SetDisarmWait(int mon, int sequence)
    {
        var c = table[mon];
        var inAction = c.Action == CreatureAction.Disarming;
        if (!inAction && c.ActionArg != CreatureAction.Disarming)
        {
            return;
        }
        c.ActionAnimation = (short)sequence;
        if (inAction)
        {
            c.Action = CreatureAction.Waiting;
        }
        c.ActionArg = (short)CreatureAction.Waiting;
        c.AttackHand = 0;
        c.PhaseClock = unchecked((uint)X87.Chop(ActionTimeOf(mon) * ((double)PhaseMultiplier * (float)WaitScale)));
        if (inAction)
        {
            seams.Animations.PlayAnimation(mon, c.ActionAnimation, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
        }
    }

    /// <summary>The speed of game time (<c>UserPhaseMult</c>), set by the frame.</summary>
    public float PhaseMultiplier { get; set; }

    /// <summary>How long the creature's next action takes: its action time plus a draw up to a quarter of it (a party member) or a half, the extra time once, at least 500.</summary>
    // orig: MonsterRampTime_ (monster.c); as the original behaves; C: the quarter and the half are signed divisions
    public int ActionTimeOf(int mon)
    {
        var c = table[mon];
        var t = c.ActionTime;
        t += random.Next(mon < CreatureTable.PartySlots ? t / 4 : t / 2);
        if (c.ExtraActionTime != 0)
        {
            t += c.ExtraActionTime;
            c.ExtraActionTime = 0;
        }
        return t < MinimumWait ? MinimumWait : t;
    }

    /// <summary>A special blow takes twice as long; each step of quickness takes off a third, then a sixth, and so on, and each step of slowness adds a third.</summary>
    // orig: FightRampAdjust_ (monster.c); as the original behaves; C: the third is of the time before doubling; the flag is used up
    public int AdjustActionTime(int mon, int t)
    {
        var c = table[mon];
        var third = t / 3;
        if ((c.BlowFlags & SpecialBlow) != 0)
        {
            c.BlowFlags = (byte)(c.BlowFlags & ~SpecialBlow);
            t += t;
        }
        int n = c.Quickness;
        for (; n > 0; n--)
        {
            t -= third;
            third /= 2;
        }
        for (; n < 0; n++)
        {
            t += third;
        }
        return t;
    }
}
