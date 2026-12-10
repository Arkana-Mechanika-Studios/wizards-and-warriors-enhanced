using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>What damage calls of the fight's own steps besides itself: the experience of a kill and the vampire's healing. The C#'s fight answers them; the tests stand in.</summary>
// new: the boundary between damage and the bookkeeping of a kill (fight.md)
public interface IDamageSteps
{
    /// <summary>Damage itself, when damage or a kill calls it again: a reflected part on the attacker, a creature killing itself. The amount it was asked to take.</summary>
    // orig: DamageMonster_ (combat.c); its calls of itself and MonsterSuicide_'s; C# (Damage.Hurt)
    int Hurt(int victim, int amount, int attacker, int sound, int kind);

    /// <summary>The vampire heals by the damage its bite did.</summary>
    // orig: VampireSuckBlood_ (combat.c); C# (Damage.SuckBlood)
    void SuckBlood(int attacker, int victim, int amount);

    /// <summary>The kill's experience is shared among the players whose members hurt the victim.</summary>
    // orig: DivvyExp_ (combat.c); C# (Damage.ShareExperience)
    void ShareExperience(int victim, int killer);
}

/// <summary>The party's counters a kill feeds, outside the creatures and the records. The panels and the latched props are the party's own (<see cref="PartyMotion"/>): one copy.</summary>
// orig: _gPCExpAcc (combat.c), _gPartyU (d6glob.c), _gNpcStatus (npc.c), _gPCLatchProp (monster.c)
// orig: _gMultiPlayer, _gController, _gLocalPlayer
// the panels and the latched props were a second copy of PartyMotion's, which the turns read; wired together they must be one
public sealed class KillBook(PartyMotion motion)
{
    /// <summary>
    /// How many NPC statuses there are: <c>gNpcStatus</c> is 320 bytes (the save keeps 320, and npc.c's next variable follows it), 160 words. A species of 160
    /// or more would write the globals after it in the original (the talk cursor, the spell accumulation's count, the Merlin and vampire flags); the C# refuses it
    /// (the alias check found the 256 words of earlier rounds over those globals).
    /// </summary>
    public const int NpcStatusCount = 160;

    /// <summary>Experience each party member has earned and not yet been given (<c>gPCExpAcc</c>).</summary>
    public int[] ExperienceOwed { get; } = new int[Party.Size];
    /// <summary>A party member's panel must be drawn again (<c>gPartyU</c>): the party's.</summary>
    public bool[] PanelStale => motion.PanelDirty;
    /// <summary>Each NPC's life state by species (<c>gNpcStatus</c>): a dead one is written here.</summary>
    public short[] NpcStatus { get; } = new short[NpcStatusCount];
    /// <summary>The prop each party member holds on to, 0 none (<c>gPCLatchProp</c>): only whether there is one is read.</summary>
    public int[] Latched => motion.LatchedProp;
    /// <summary>A network game (<c>gMultiPlayer</c>).</summary>
    public bool MultiPlayer { get; set; }
    /// <summary>This machine controls it (<c>gController</c>).</summary>
    public bool Controller { get; set; }
    /// <summary>The player at this machine (<c>gLocalPlayer</c>).</summary>
    public int LocalPlayer { get; set; }
    /// <summary>A party member is waiting on an NPC's reply (<c>PCReply</c>[m][0]): an NPC that leaves clears it.</summary>
    // orig: _PCReply (npc.c); 12 bytes a member, the first word
    public short[] ReplyOpen { get; } = new short[Party.Size];
    /// <summary>The NPC whose reply it waits on (<c>PCReply</c>[m][1]).</summary>
    // orig: _PCReply (npc.c); the second word
    public short[] ReplyFrom { get; } = new short[Party.Size];
    /// <summary>How many mounts the mounts' table holds.</summary>
    public const int MountCount = 16;
    /// <summary>Per mount (by the mount's index): a rider may not leave it unless forced (<c>gPCMount</c>[i] +4, meaning UNCERTAIN: the riders face with the mount).</summary>
    // orig: _gPCMount (pcmounts.c); 18 bytes a mount, the byte at +4
    public byte[] MountHeld { get; } = new byte[MountCount];
    /// <summary>Per member: its player is reviewing it (<c>gPlayerReview</c>, meaning UNCERTAIN): nothing can be stolen from it then.</summary>
    // orig: _gPlayerReview
    public int[] PlayerReview { get; } = new int[Party.Size];
}

/// <summary>
/// A creature takes damage: a part may be reflected on the attacker, the hit points go down, a vampire heals, a creature may cheat death; a dead one falls, its rider and its
/// kill are seen to, its experience is shared and its body comes to rest; a hurt one flinches once, cries and turns on the attacker.
/// </summary>
// orig: DamageMonster_ (combat.c), VampireSuckBlood_ (combat.c), DivvyExp_ (combat.c), MonsterSuicide_ (combat.c)
// orig: DamageDice_ (combat.c), FatigueDice_ (combat.c)
// as the original behaves; tests: WW.FunctionTests FightAdapters
public sealed class Damage(CreatureTable table, Party party, AttackQueue queue, FightRules rules, BlowLanding landing, CreatureDecisions decisions, FightFlags flags, KillBook book,
    GameRandom random, IFightSeams seams, IDamageSteps steps)
{
    private const int NoAttacker = -1, NoSound = -1, NoEffect = -2;
    private const short ClassGhostA = 2, ClassGhostB = 3, ClassUndead = 6;
    private const int HurtEffect = 29, BloodEffect1 = 34, BloodEffect2 = 35, BloodEffect3 = 42;
    private const short DeathDead = 3;
    private const byte HoverBit = 0x20, LandedBit = 0x04, MovedBit = 0x02;
    private const int DeathThud = 3, WoundVoice = 2, DeathVoice = 3;
    private const int NoSequence = 250;
    private const int BodyTurnRange = 768, BodyTurnHalf = 384, BodySinkMs = 2000, BodyRestMs = 5000;
    private const byte KillCounting = 2;
    private const byte RiderMountKind = 0x40, RiderMountKind2 = 1;
    private const double WaitScale = 1e-4;

    /// <summary>
    /// A creature takes damage from an attacker (-1 none), with the hit's sound and its kind (-2: no effect, no sounds). Returns the amount asked, or 0 when nothing happened
    /// (no creature, already dead, or it cannot be hurt).
    /// </summary>
    // orig: DamageMonster_ (combat.c); as the original behaves
    // C: the amount returned is the one asked, not the one taken; the reflected part is a call of this function on the attacker, before the victim's own loss;
    // the draws are: the reflection, the thorns, the last stand, the body's turn
    public int Hurt(int mon, int amount, int attacker, int sound, int kind)
    {
        MadeLine = false;
        SurvivalLine = 0;
        if (mon == NoAttacker)
        {
            return 0;
        }
        var c = table[mon];
        var line = false;
        if (c.HitPoints <= 0 || landing.Invulnerable(mon, kind))
        {
            return 0;
        }
        var asked = amount;
        if (mon is >= 0 and < CreatureTable.PartySlots && amount > 0)
        {
            seams.Splatter(mon, amount);
        }
        if (attacker >= 0 && mon != attacker && table[attacker].InUse != 0 && table[attacker].DeathState == 0)
        {
            Reflection(mon, amount, attacker, sound, kind);
        }
        if (amount > c.HitPoints)
        {
            amount = c.HitPoints;
        }
        c.HitPoints -= (short)amount;
        if (flags.VampireDrain && (c.AiFlags & CreatureFlags.NoReward) == 0)
        {
            steps.SuckBlood(attacker, mon, amount);
        }
        if (c.HitPoints <= 0)
        {
            if ((c.Status & CreatureStatus.CheatsDeath) != 0)
            {
                c.HitPoints = 1;
                c.Status = (byte)(c.Status & ~CreatureStatus.CheatsDeath);
                line = true;
                SurvivalLine = CheatedDeathLine;
            }
            else if (seams.Traits.HasTrait(mon, (int)Trait.GuardianAngel) && amount > 1 && random.Next(100) > 50)
            {
                c.HitPoints = 1;
                line = true;
                SurvivalLine = LastStandLine;
            }
        }
        if (kind != NoEffect)
        {
            seams.CombatEffect(attacker, mon, BloodEffect(c), -1);
        }
        if (c.HitPoints <= 0)
        {
            Dies(mon, c, attacker, sound, kind);
            line = true;
        }
        else
        {
            Survives(mon, c, attacker, sound);
        }
        if (mon < CreatureTable.PartySlots)
        {
            c.MemberHitPoints = c.HitPoints;
            if (c.MemberHitPoints <= 0)
            {
                party[mon]!.Petrified = DeathDead;
                c.DeathState = DeathStates.Dead;
            }
            book.PanelStale[mon] = true;
        }
        seams.StateTold(mon);
        MadeLine = line;
        return asked;
    }

    /// <summary>The last damage wrote a line for the victim: it died, or cheated death.</summary>
    public bool MadeLine { get; private set; }

    /// <summary>The combat string the last damage wrote when its victim lived on one hit point: 131 (cheated death) or 163 (the last stand); 0 when it wrote none or the victim died.</summary>
    // orig: DamageMonster_ (combat.c); as the original behaves: combatstr[131], combatstr[163]
    public int SurvivalLine { get; private set; }

    private const int CheatedDeathLine = 131, LastStandLine = 163;

    // a reflecting victim returns half the damage and up to half again; thorns add a quarter and up to a quarter again against ghosts
    // C: the thorns' trait is asked whatever the reflection; both parts go to the attacker in one call
    private void Reflection(int mon, int amount, int attacker, int sound, int kind)
    {
        var reflect = 0;
        if ((table[mon].Status & CreatureStatus.Reflects) != 0)
        {
            var half = amount / 2;
            reflect = half + 1 + random.Next(half);
        }
        var extra = 0;
        if (seams.Traits.TraitUsable(mon, (int)Trait.SoulBane) && table[attacker].Type is { Class: ClassGhostA or ClassGhostB })
        {
            var quarter = amount / 4;
            extra = quarter + 1 + random.Next(quarter);
        }
        if (reflect != 0)
        {
            steps.Hurt(attacker, extra + reflect, NoAttacker, sound, kind);
        }
        else if (extra != 0)
        {
            steps.Hurt(attacker, extra, NoAttacker, sound, kind);
        }
    }

    // the effect of the hit: 29 killed, 30 hurt, or the kind's blood
    private static int BloodEffect(Creature c)
    {
        var fx = (c.HitPoints > 0 ? 1 : 0) + HurtEffect;
        return c.Type?.Blood switch { 1 => BloodEffect1, 2 => BloodEffect2, 3 => BloodEffect3, _ => fx };
    }

    // C: the queue is cleared of its blows before its state changes; the dying animation is the death's then the fall's; a dead mount only logs
    private void Dies(int mon, Creature c, int attacker, int sound, int kind)
    {
        if (((byte)c.Flags & HoverBit) != 0)
        {
            c.Flags = (MoveFlags)((byte)c.Flags & ~HoverBit);
            c.Flags2 = (MoveFlags2)((byte)c.Flags2 | LandedBit);
        }
        c.Flags2 = (MoveFlags2)((byte)c.Flags2 & ~MovedBit);
        queue.RemoveCreature(mon, false, seams);
        c.Action = CreatureAction.Dead;
        c.ActionArg = (short)CreatureAction.Dead;
        c.PhaseClock = 0;
        c.Afflictions[Affliction.Asleep] = 0;
        if (mon < CreatureTable.PartySlots)
        {
            c.MemberAfflictions[Affliction.Asleep] = 0;
        }
        c.Afflictions[Affliction.Paralyzed] = 0;
        if (mon < CreatureTable.PartySlots)
        {
            c.MemberAfflictions[Affliction.Paralyzed] = 0;
        }
        c.Afflictions[Affliction.PoisonClock] = 0;
        if (mon < CreatureTable.PartySlots)
        {
            c.MemberAfflictions[Affliction.PoisonClock] = 0;
        }
        c.CorpseTurn = (short)(random.Next(BodyTurnRange) - BodyTurnHalf);
        var fall = seams.Animations.DeadDownAnimation(mon, AnimationSequences.DeadDown);
        seams.Animations.PlayAnimation(mon, seams.Animations.DeathAnimation(mon, AnimationSequences.Death), fall, -1, -1);
        if (kind != NoEffect)
        {
            if (sound != NoSound)
            {
                seams.Sound(sound, mon);
            }
            seams.Sound(DeathThud, mon);
        }
        Cry(mon, false, DeathVoice);
        if (c.Riding != -1)
        {
            var mount = table[c.Riding];
            c.AiFlags |= CreatureFlags.RiderGone;
            if (mount.DeathState == DeathStates.Mount)
            {
                c.AiFlags &= ~CreatureFlags.RiderGone;
            }
            if (mount.Type is { } mt && ((mt.KindFlags & RiderMountKind) != 0 || (mt.KindFlags2 & RiderMountKind2) != 0))
            {
                c.AiFlags &= ~CreatureFlags.RiderGone;
            }
            seams.Dismount(mon, c.Riding, 0, 1);
        }
        c.HitPoints = 0;
        c.DeathState = DeathStates.Dead;
        RumphyReforms(c);
        if ((c.AiFlags & CreatureFlags.NoReward) == 0)
        {
            Reward(mon, c, attacker);
        }
        if (c.Species != 0)
        {
            book.NpcStatus[c.Species] = c.DeathState;
            seams.NpcLeavesAll(mon);
        }
        var y = seams.Ground.AdjustBase(c.Position, 0f).Y;
        c.SinkClock = BodySinkMs;
        c.RiseLimit = (float)((double)y - c.Height);
        c.FallStart = BodyRestMs;
    }

    /// <summary>The rules the game plays with (Classic when none is given): a kill asks switch G47.</summary>
    public RuleSets.GameRules GameRules { get; set; } = RuleSets.GameRules.Classic;

    /// <summary>Shows a text of TEXTPAK by number on the message line (none in tests).</summary>
    public Action<int>? ShowText { get; set; }

    // the Spirit of Rumphy (D6MONS record 12, NPC 86) and the game's unused text of his reforming
    private const short RumphyKind = 12;
    private const int RumphyReformsText = 1130;

    // BUG: with switch G47 on (Fixed) the Spirit of Rumphy pays his experience and drops his treasure once: level 1's triggers make him anew (T142) each time
    // the party walks from Kerah's statue into his chamber after his death, each copy with its full 6,954 and its treasure, so he could be farmed. A copy made
    // after his first death (his NPC's life state already written) pays 0 and drops nothing (Reward), and each death shows text 1130, which the game has but
    // no trigger shows ("...the remnants of the ghost begin to reform")
    private void RumphyReforms(Creature c)
    {
        if (c.Kind != RumphyKind || !GameRules.IsOn(RuleSets.RuleSwitches.RumphyPaysOnce))
        {
            return;
        }
        if (IsReformedRumphy(c))
        {
            c.ExperienceValue = 0;
        }
        ShowText?.Invoke(RumphyReformsText);
    }

    // a copy of Rumphy made after his first death, with switch G47 on; his NPC's life state is written only after the reward, so it holds the earlier death
    private bool IsReformedRumphy(Creature c) =>
        c.Kind == RumphyKind && GameRules.IsOn(RuleSets.RuleSwitches.RumphyPaysOnce) && c.Species != 0 && book.NpcStatus[c.Species] != 0;

    // the kill's credit, counters, quests, experience and treasure
    // C: the killer's latched prop is told first; its kill counts only with its record's flag, and a remote member's score is told to the network
    private void Reward(int mon, Creature c, int attacker)
    {
        if (attacker is >= 0 and < CreatureTable.PartySlots)
        {
            if (book.Latched[attacker] != 0)
            {
                seams.LatchTold(attacker);
            }
            c.Damagers |= (byte)(1 << attacker);
            var pc = party[attacker]!;
            if ((pc.CountFlags & KillCounting) != 0)
            {
                pc.Kills++;
                if (book.MultiPlayer && book.Controller && book.LocalPlayer != table[attacker].Player)
                {
                    seams.ScoreTold(attacker);
                }
            }
        }
        seams.QuestKill(mon);
        seams.PowerKill(attacker, mon);
        steps.ShareExperience(mon, attacker);
        c.ExperienceValue = 0;
        c.Damagers = 0;
        if (mon >= CreatureTable.PartySlots && c.Type is { } t && !IsReformedRumphy(c))
        {
            seams.DropTreasure(t.Treasure, mon);
        }
    }

    // a hurt creature: its sleep ends with its wait shortened, it flinches once (its queued deed made unseen), it cries, it remembers and turns on the attacker
    // C: the flinch's animation is the one it played before, or the ready stance when nothing of its deed was queued
    private void Survives(int mon, Creature c, int attacker, int sound)
    {
        if (c.Afflictions[Affliction.Asleep] != 0 && c.Afflictions[Affliction.Paralyzed] == 0)
        {
            c.Afflictions[Affliction.Asleep] = 0;
            if (mon < CreatureTable.PartySlots)
            {
                c.MemberAfflictions[Affliction.Asleep] = 0;
            }
            var wait = X87.Chop(rules.ActionTimeOf(mon) * ((double)rules.PhaseMultiplier * (float)WaitScale));
            if ((uint)wait < c.PhaseClock)
            {
                c.PhaseClock = (uint)wait;
            }
        }
        if (c.ActionTimer < 1)
        {
            c.ActionTimer++;
            if (c.Action != CreatureAction.Hurt && c.Action != CreatureAction.Blocking)
            {
                c.ActionAnimation = c.AnimSeq;
                if (c.AnimSeq == NoSequence)
                {
                    c.AnimSeq = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Idle);
                }
            }
            c.Action = CreatureAction.Hurt;
            if (c.ActionArg == 2)
            {
                var deed = queue.ResetDeeds(mon);
                var missile = queue.ResetMissiles(mon);
                var key = queue.ResetKeyEvents(mon);
                queue.ResetSounds(mon);
                if (deed == -1 && missile == deed && key == missile)
                {
                    c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
                }
            }
            else if (c.ActionArg is 3 or 4)
            {
                var effect = queue.ResetEffects(mon);
                queue.ResetSounds(mon);
                if (effect == -1)
                {
                    c.ActionAnimation = (short)seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready);
                }
            }
            var wound = seams.Animations.WoundAnimation(mon, AnimationSequences.Wound);
            seams.Animations.PlayAnimation(mon, wound, seams.Animations.ReadyAnimation(mon, AnimationSequences.Ready), -1, -1);
        }
        if (sound != NoSound)
        {
            seams.Sound(sound, mon);
        }
        Cry(mon, true, WoundVoice);
        if (attacker is >= 0 and < CreatureTable.PartySlots)
        {
            c.Damagers |= (byte)(1 << attacker);
        }
        if (attacker >= 0 && mon >= CreatureTable.PartySlots)
        {
            c.TargetFlag = 1;
            if (c.Target == -1)
            {
                decisions.SetTarget(mon, attacker, 1);
            }
        }
    }

    // a party member's wound sound, or the creature's own voice
    private void Cry(int mon, bool hurt, int voice)
    {
        if (mon is >= 0 and < CreatureTable.PartySlots)
        {
            seams.MemberWoundSound(mon, hurt ? 1 : 0);
        }
        else if (mon >= CreatureTable.PartySlots)
        {
            var s = seams.CreatureSound(mon, voice);
            if (s != 0)
            {
                seams.Sound(s, mon);
            }
        }
    }

    /// <summary>A vampire (trait 43) that is hurt heals by what its bite took, unless the victim has blood of its own kind or is undead.</summary>
    // orig: VampireSuckBlood_ (combat.c); as the original behaves; C: the amount itself is the flag that a living victim leaves, 0 for one that heals nothing
    public void SuckBlood(int attacker, int victim, int amount)
    {
        if (attacker < 0)
        {
            return;
        }
        var a = table[attacker];
        if (a.InUse == 0 || a.DeathState != 0 || a.MaxHitPoints == a.HitPoints || !seams.Traits.TraitUsable(attacker, (int)Trait.Vampirism))
        {
            return;
        }
        if (table[victim].Type is { } t && (t.Blood != 0 || t.Class == ClassUndead))
        {
            return;
        }
        if (amount == 0)
        {
            return;
        }
        flags.VampireHeal = true;
        seams.Heal(attacker, amount);
        flags.VampireHeal = false;
    }

    /// <summary>
    /// A kill's experience goes to the players whose living members hurt the victim, a share each, divided among each player's living members; the counters of blows,
    /// assists, deaths and NPC kills are kept. Slayers of ghosts get double, quick learners a tenth more.
    /// </summary>
    // orig: DivvyExp_ (combat.c)
    // as the original behaves; C: a member whose player is not found counts for nothing (the original only logs); the divisions are signed, of whole numbers
    public void ShareExperience(int victim, int killer)
    {
        var v = table[victim];
        var bane = v.Type is { Class: ClassGhostA or ClassGhostB };
        var players = new byte[Party.Size];
        var count = 0;
        for (var p = 0; p < Party.Size; p++)
        {
            if ((v.Damagers & (1 << p)) == 0 || table[p].InUse == 0 || table[p].DeathState != 0)
            {
                continue;
            }
            var pi = seams.PlayerIndex(table[p].Player);
            if (pi != -1 && players[pi] == 0)
            {
                players[pi] = 1;
                count++;
            }
            var pc = party[p]!;
            if (p == killer)
            {
                pc.FinalBlows++;
            }
            else
            {
                pc.Assists++;
            }
            if (victim is >= 0 and < CreatureTable.PartySlots)
            {
                pc.MemberKills++;
            }
            if (v.Species != 0)
            {
                pc.NpcKills++;
            }
        }
        if (count < 1)
        {
            return;
        }
        var share = v.ExperienceValue / count;
        var members = new byte[Party.Size];
        for (var p = 0; p < Party.Size; p++)
        {
            if (table[p].InUse == 0 || table[p].DeathState != 0)
            {
                continue;
            }
            var pi = seams.PlayerIndex(table[p].Player);
            if (pi != -1 && players[pi] != 0)
            {
                members[pi]++;
            }
        }
        for (var p = 0; p < Party.Size; p++)
        {
            if (table[p].InUse == 0 || table[p].DeathState != 0)
            {
                continue;
            }
            var pi = seams.PlayerIndex(table[p].Player);
            if (pi == -1 || players[pi] == 0)
            {
                continue;
            }
            var gain = share / members[pi];
            if (bane && seams.Traits.HasTrait(p, (int)Trait.Crusade))
            {
                gain += gain;
            }
            if (seams.Traits.HasTrait(p, (int)Trait.QuickLearner))
            {
                gain += gain / 10;
            }
            book.ExperienceOwed[p] += gain;
        }
    }

    /// <summary>A creature kills itself: it stops casting, keeps one hit point, loses its statuses and its credits, then takes 1,000 damage of no kind; the line is shown if asked.</summary>
    // orig: MonsterSuicide_ (combat.c); as the original behaves; C: the damage's sound and kind are -1, so its effect and sounds play
    public void Suicide(int mon, bool show)
    {
        var c = table[mon];
        c.HitPoints = 1;
        c.AiFlags &= ~CreatureFlags.SpecialKind;
        c.Status = 0;
        c.Status2 = 0;
        c.Damagers = 0;
        steps.Hurt(mon, 1000, NoAttacker, NoSound, -1);
        if (show && MadeLine)
        {
            seams.Log.Report(new FightReport(FightLine.Death, mon, NoAttacker, 0, 0, -1, 0));
        }
    }

    /// <summary>The sum of the dice.</summary>
    // orig: DamageDice_ (combat.c), DiceRoll_ (deep6.c); as the original behaves; C: each die is a draw below its sides, plus 1; the bonus is the start
    public int Roll(Dice dice) => dice.Roll(random);

    /// <summary>A tired party member's dice weaken: the sides and the bonus lose a tenth for each tenth of the member's tiredness against its limit, at most all.</summary>
    // orig: FatigueDice_ (combat.c); as the original behaves; C: dice left with under 2 sides become one die of as many sides as there were dice
    public Dice Tire(int member, Dice dice)
    {
        if (member is < 0 or >= CreatureTable.PartySlots)
        {
            return dice;
        }
        var tenths = table[member].Fatigue * 10 / party[member]!.FatigueLimit;
        tenths = tenths < 0 ? 0 : tenths > 10 ? 10 : tenths;
        var count = dice.Count;
        var sides = dice.Sides - dice.Sides * tenths / 10;
        if (sides < 2)
        {
            sides = count;
            count = 1;
        }
        var bonus = dice.Bonus - dice.Bonus * tenths / 10;
        return new Dice(count, sides, bonus < 1 ? 0 : bonus);
    }
}
