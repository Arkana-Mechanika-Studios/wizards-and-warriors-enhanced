using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>One animation of a model: the frames it plays and the frame at which its deed happens.</summary>
/// <param name="First">The first frame.</param>
/// <param name="Last">The last frame; below <paramref name="First"/> it plays backwards.</param>
/// <param name="Action">The frame at which the blow lands, the missile leaves, the sound plays.</param>
// orig: Model_Read_ (model.c); the model's 256 six-byte animation entries (semantics/d6model.csv, animation_table)
public readonly record struct AnimationSequence(ushort First, ushort Last, ushort Action);

/// <summary>A key event: an item appears in the attacker's hand and a sound plays, a delay after its animation began.</summary>
// orig: _ATQKev (atqlist.c); 36 bytes an entry
public struct KeyEvent
{
    /// <summary>The creature's slot (+0).</summary>
    public int Creature;
    /// <summary>The word at +4 (meaning UNCERTAIN: <c>OpFight_</c> passes a flag).</summary>
    public int Extra;
    /// <summary>The animation it waits for (+8).</summary>
    public int Sequence;
    /// <summary>Frames after the animation's first frame (+0xC).</summary>
    public int Delay;
    /// <summary>The animation was seen playing (+0x10).</summary>
    public int Seen;
    /// <summary>What happens (+0x14): <see cref="AttackQueue.KeyAttachItem"/> puts an item in the hand.</summary>
    public int Kind;
    /// <summary>The item put in the hand, 0 none (+0x18).</summary>
    public int Item;
    /// <summary>The attach point it goes to (+0x1C).</summary>
    public int Part;
    /// <summary>The sound played, below 0 none (+0x20).</summary>
    public int Sound;
}

/// <summary>A sound played at an animation's action frame.</summary>
// orig: _ATQSfx (atqlist.c); 20 bytes an entry
public struct SoundEvent
{
    /// <summary>The creature's slot (+0).</summary>
    public int Creature;
    /// <summary>The animation it waits for (+4).</summary>
    public int Sequence;
    /// <summary>The animation was seen playing (+8).</summary>
    public int Seen;
    /// <summary>The word at +0xC (meaning UNCERTAIN: stored, never read by the queue).</summary>
    public int Extra;
    /// <summary>The sound (+0x10).</summary>
    public int Sound;
}

/// <summary>A deed done at an animation's action frame: a spell, a blow, a theft, a smash, an item let go.</summary>
// orig: _ATQEvent (atqlist.c); 24 bytes an entry
public struct DeedEvent
{
    /// <summary>The creature's slot (+0).</summary>
    public int Creature;
    /// <summary>The animation it waits for (+4).</summary>
    public int Sequence;
    /// <summary>The animation was seen playing (+8).</summary>
    public int Seen;
    /// <summary>The target (+0xC).</summary>
    public int Target;
    /// <summary>The deed (+0x10): one of the <c>Deed*</c> constants of <see cref="AttackQueue"/>.</summary>
    public int Kind;
    /// <summary>Its argument (+0x14): the spell, the blow's mode, the attach point.</summary>
    public int Argument;
}

/// <summary>A missile that leaves the hand at an animation's action frame, with what <c>Missile_Launch_</c> is given.</summary>
// orig: _ATQMsl (atqlist.c); 72 bytes an entry
public struct MissileEvent
{
    /// <summary>The creature's slot (+0).</summary>
    public int Creature;
    /// <summary>The animation it waits for (+4).</summary>
    public int Sequence;
    /// <summary>The animation was seen playing (+8).</summary>
    public int Seen;
    /// <summary>The target, -1 none (+0xC).</summary>
    public int Target;
    /// <summary>The hand that throws (+0x10): 0 right, 1 left, otherwise none.</summary>
    public int Hand;
    /// <summary>The missile's object kind (+0x14).</summary>
    public int Kind;
    /// <summary>Whether it tracks its target (+0x18).</summary>
    public int Tracking;
    /// <summary>What the creature's thrown-item word becomes when the missile leaves the hand (+0x1C).</summary>
    public int ThrownWord;
    /// <summary>The weapon that shoots (+0x20).</summary>
    public int Weapon;
    /// <summary>The item that flies (+0x24).</summary>
    public int Ammunition;
    /// <summary>The inventory slot it comes from, -1 none (+0x28).</summary>
    public int Slot;
    /// <summary>The parry value (+0x2C; meaning UNCERTAIN).</summary>
    public int Parry;
    /// <summary>The bonus to hit (+0x30).</summary>
    public int AccuracyBonus;
    /// <summary>The heft (+0x34; meaning UNCERTAIN).</summary>
    public int Heft;
    /// <summary>The damage dice: count (+0x38).</summary>
    public int DiceCount;
    /// <summary>The damage dice: sides (+0x3C).</summary>
    public int DiceSides;
    /// <summary>The damage dice: bonus (+0x40).</summary>
    public int DiceBonus;
    /// <summary>The speed (+0x44).</summary>
    public float Speed;
}

/// <summary>A spell's visual started from the caster's hand at an animation's action frame.</summary>
// orig: _ATQEfx (atqlist.c); 32 bytes an entry
public struct EffectEvent
{
    /// <summary>The creature's slot (+0).</summary>
    public int Creature;
    /// <summary>The animation it waits for (+4).</summary>
    public int Sequence;
    /// <summary>The animation was seen playing (+8).</summary>
    public int Seen;
    /// <summary>The target (+0xC): a creature's slot, or with <see cref="AttackQueue.EffectAtSceneObject"/> a scene object's number; -1 none.</summary>
    public int Target;
    /// <summary>The effect (+0x10).</summary>
    public int Effect;
    /// <summary>Its argument (+0x14).</summary>
    public int Argument;
    /// <summary>The attach point it starts from, -1 none (+0x18).</summary>
    public int Attach;
    /// <summary>Its flags (+0x1C).</summary>
    public short Flags;
    /// <summary>The word after the flags (+0x1E), never written by the queue.</summary>
    public short Pad;
}

/// <summary>A scene object's animation played one frame per update tick: a door, a lever, a trap.</summary>
// orig: _ATQAnm (atqlist.c); 12 bytes an entry
public struct SceneAnimation
{
    /// <summary>The object (+0).</summary>
    public WorldObject? Object;
    /// <summary>1 until its first step (+4).</summary>
    public short Pending;
    /// <summary>The animation (+6).</summary>
    public short Sequence;
    /// <summary>Milliseconds towards the next tick (+8).</summary>
    public int Time;
}

/// <summary>The part of <see cref="IAttackQueueDeeds"/> the composition answers outside the ported C# (the item objects, sound, the network, the missiles and effects it starts); <see cref="PortedQueueDeeds"/> passes these calls on.</summary>
// new: the attack queue's seams the C# does not answer (fight.md)
public interface IAttackQueueEffectSeams
{
    /// <summary>An item appears in the hand.</summary>
    // orig: LoadAttachItemObject_ (atqlist.c), NetMsg_NEWATTACH_ (network.c) seam: the item's object
    void AttachItem(int mon, int item, int part);

    /// <summary>A sound starts at the creature.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam: sound
    void Sound(int sound, int mon);

    /// <summary>The blow lands; true when it made a message for the fight's log.</summary>
    // orig: ExecFight_ (combat.c); C# (BlowLanding.Land)
    bool LandBlow(int attacker, int defender, int mode);

    /// <summary>The fight's message is shown.</summary>
    // orig: CombatMessage_ (combat.c), OutputRDMsg_ (combat.c) seam: messages
    void ShowMessage();

    /// <summary>The item in a hand is let go into the world.</summary>
    // orig: GraphObj_UnAttachObject_ (graphobj.c), NetMsg_DETACHITEM_ (network.c); seam: the item's object
    // the calls from the first to the second
    void DropFromHand(int mon, int part);

    /// <summary>The item in a hand becomes the missile's object; the creature's frame is kept.</summary>
    // orig: GraphObj_UnAttachObject_ (graphobj.c), GraphObj_CalcCollBase_ (graphobj.c); seam: the item's object
    // the calls from the first to the second
    void ReleaseMissile(int mon, int part, in MissileEvent missile);

    /// <summary>The thrown item is told to the network.</summary>
    // orig: NetMsg_DETACHITEM_ (network.c) seam
    void MissileReleased(int mon);

    /// <summary>A party member's thrown item loses a charge.</summary>
    // orig: DepletePCCharges_ (atqlist.c) seam: the inventory
    void DepleteMemberCharges(int member, int slot, int weapon, int item);

    /// <summary>A creature's thrown weapon may run out.</summary>
    // orig: DepleteMONCharges_ (atqlist.c) seam: the inventory
    void DepleteCreatureCharges(int mon, int item);

    /// <summary>The missile flies: <paramref name="held"/> is the object that left the hand, or null when the hand held none.</summary>
    // orig: Missile_Launch_ (missile.c) seam: the missile's flight; ATQCheck_ (atqlist.c) passes the hand's object in ecx
    void LaunchMissile(int mon, in MissileEvent missile, WorldObject? held);

    /// <summary>Whether a creature's object has the attach point.</summary>
    // orig: GraphObj_ValidAttach_ (graphobj.c) seam: the model
    bool HasAttach(int mon, int attach);

    /// <summary>The effect starts.</summary>
    // orig: NetMsg_EFX_ (network.c) seam: the spell's visual with its geometry
    void StartEffect(in EffectEvent effect, int attach);
}

/// <summary>What a fired entry does outside the queue: the blow is the C#'s fight, the rest are the effects' seams.</summary>
// new: the boundary of the attack queue (fight.md); each call stands where ATQCheck_ makes it
public interface IAttackQueueDeeds : IAttackQueueEffectSeams
{
    /// <summary>A spell takes effect at a creature's collision base.</summary>
    // orig: SpellCollide_ (combat.c) seam: spells
    void SpellHits(int spell, int caster, int target, int at);

    /// <summary>A theft is tried.</summary>
    // orig: ExecSteal_ (combat.c) seam: theft
    void Steal(int thief, int victim);

    /// <summary>A smash is tried.</summary>
    // orig: ExecSmash_ (combat.c) seam: smashing
    void Smash(int attacker, int victim);
}

/// <summary>
/// The attack queue: a deed does not happen when it is begun. The attacker plays an animation, and what it does is queued here until the animation reaches its frame.
/// Six lists of 128: key events, sounds, deeds, missiles, effects, and the scene objects' own animations.
/// </summary>
// orig: _ATQKev, _ATQSfx, _ATQEvent, _ATQMsl, _ATQEfx, _ATQAnm, _ATQkevidx, _ATQsfxidx, _ATQevidx, _ATQmslidx, _ATQefxidx, _ATQanmidx (atqlist.c)
// tests: WW.FunctionTests FightAdapters
public sealed class AttackQueue(CreatureTable table, ObjectWorld world)
{
    /// <summary>Entries a list holds; the last is overwritten when it is full.</summary>
    public const int Capacity = 128;
    /// <summary>A key event that puts an item in the hand.</summary>
    public const int KeyAttachItem = 32;
    /// <summary>The deeds.</summary>
    public const int DeedSpell = 16, DeedBlow = 21, DeedSteal = 34, DeedDrop = 38, DeedSmash = 74;
    /// <summary>The effect's target is a scene object.</summary>
    public const short EffectAtSceneObject = 0x20;
    private const int RightHand = 13, LeftHand = 14;

    /// <summary>The key events.</summary>
    public KeyEvent[] KeyEvents { get; } = new KeyEvent[Capacity];
    /// <summary>The sounds.</summary>
    public SoundEvent[] Sounds { get; } = new SoundEvent[Capacity];
    /// <summary>The deeds.</summary>
    public DeedEvent[] Deeds { get; } = new DeedEvent[Capacity];
    /// <summary>The missiles.</summary>
    public MissileEvent[] Missiles { get; } = new MissileEvent[Capacity];
    /// <summary>The effects.</summary>
    public EffectEvent[] Effects { get; } = new EffectEvent[Capacity];
    /// <summary>The scene objects' animations.</summary>
    public SceneAnimation[] SceneAnimations { get; } = new SceneAnimation[Capacity];

    /// <summary>How many key events are queued.</summary>
    public int KeyEventCount { get; set; }
    /// <summary>How many sounds are queued.</summary>
    public int SoundCount { get; set; }
    /// <summary>How many deeds are queued.</summary>
    public int DeedCount { get; set; }
    /// <summary>How many missiles are queued.</summary>
    public int MissileCount { get; set; }
    /// <summary>How many effects are queued.</summary>
    public int EffectCount { get; set; }
    /// <summary>How many scene animations are queued.</summary>
    public int SceneAnimationCount { get; set; }

    /// <summary>Empties the six lists.</summary>
    // orig: InitATQList_ (atqlist.c)
    public void Clear()
    {
        KeyEventCount = 0;
        SoundCount = 0;
        EffectCount = 0;
        MissileCount = 0;
        DeedCount = 0;
        SceneAnimationCount = 0;
    }

    // a full list keeps its count at the last entry, which the next add overwrites
    private static int Grow(int count) => count + 1 >= Capacity ? count : count + 1;

    /// <summary>Queues a deed.</summary>
    // orig: ATQAnimEvent_ (atqlist.c)
    public void AddDeed(int mon, int sequence, int target, int kind, int argument)
    {
        Deeds[DeedCount] = new DeedEvent { Creature = mon, Sequence = sequence, Seen = 0, Target = target, Kind = kind, Argument = argument };
        DeedCount = Grow(DeedCount);
    }

    /// <summary>Queues a missile.</summary>
    // orig: ATQAnimMsl_ (atqlist.c)
    public void AddMissile(in MissileEvent missile)
    {
        Missiles[MissileCount] = missile with { Seen = 0 };
        MissileCount = Grow(MissileCount);
    }

    /// <summary>Queues an effect.</summary>
    // orig: ATQAnimEfx_ (atqlist.c); C: the word after the flags is not written
    public void AddEffect(int mon, int sequence, int target, int effect, int argument, int attach, short flags)
    {
        ref var e = ref Effects[EffectCount];
        e.Creature = mon;
        e.Sequence = sequence;
        e.Target = target;
        e.Effect = effect;
        e.Seen = 0;
        e.Argument = argument;
        e.Attach = attach;
        e.Flags = flags;
        EffectCount = Grow(EffectCount);
    }

    /// <summary>Queues a sound.</summary>
    // orig: ATQAnimSfx_ (atqlist.c)
    public void AddSound(int mon, int sequence, int extra, int sound)
    {
        Sounds[SoundCount] = new SoundEvent { Creature = mon, Sequence = sequence, Seen = 0, Extra = extra, Sound = sound };
        SoundCount = Grow(SoundCount);
    }

    /// <summary>Queues a key event.</summary>
    // orig: ATQAnimKev_ (atqlist.c)
    public void AddKeyEvent(int mon, int sequence, int delay, int extra, int kind, int item, int part, int sound)
    {
        KeyEvents[KeyEventCount] = new KeyEvent { Creature = mon, Sequence = sequence, Delay = delay, Seen = 0, Extra = extra, Kind = kind, Item = item, Part = part, Sound = sound };
        KeyEventCount = Grow(KeyEventCount);
    }

    /// <summary>Plays a scene object's animation from its next step: it replaces the object's entry, or takes a new one; the controller of a network game tells the others.</summary>
    // orig: ATQAnimSet_ (atqlist.c)
    public void PlaySceneAnimation(WorldObject o, short sequence, bool controllerOfNetworkGame, IFightWorldSeams seams)
    {
        var i = 0;
        while (i < SceneAnimationCount && !ReferenceEquals(SceneAnimations[i].Object, o))
        {
            i++;
        }
        SceneAnimations[i] = new SceneAnimation { Object = o, Sequence = sequence, Pending = 1, Time = 0 };
        if (i == SceneAnimationCount)
        {
            SceneAnimationCount = Grow(SceneAnimationCount);
        }
        if (controllerOfNetworkGame)
        {
            seams.SceneAnimationTold(o, sequence);
        }
    }

    /// <summary>Marks every key event of a creature unseen; the index of the last, -1 none.</summary>
    // orig: ResetATQKev_ (atqlist.c)
    public int ResetKeyEvents(int mon)
    {
        var found = -1;
        for (var i = 0; i < KeyEventCount; i++)
        {
            if (KeyEvents[i].Creature == mon)
            {
                found = i;
                KeyEvents[i].Seen = 0;
            }
        }
        return found;
    }

    /// <summary>Marks every deed of a creature unseen; the index of the last, -1 none.</summary>
    // orig: ResetATQEvent_ (atqlist.c)
    public int ResetDeeds(int mon)
    {
        var found = -1;
        for (var i = 0; i < DeedCount; i++)
        {
            if (Deeds[i].Creature == mon)
            {
                found = i;
                Deeds[i].Seen = 0;
            }
        }
        return found;
    }

    /// <summary>Marks every effect of a creature unseen; the index of the last, -1 none.</summary>
    // orig: ResetATQEfx_ (atqlist.c)
    public int ResetEffects(int mon)
    {
        var found = -1;
        for (var i = 0; i < EffectCount; i++)
        {
            if (Effects[i].Creature == mon)
            {
                found = i;
                Effects[i].Seen = 0;
            }
        }
        return found;
    }

    /// <summary>Marks every missile of a creature unseen; the index of the last, -1 none.</summary>
    // orig: ResetATQMsl_ (atqlist.c)
    public int ResetMissiles(int mon)
    {
        var found = -1;
        for (var i = 0; i < MissileCount; i++)
        {
            if (Missiles[i].Creature == mon)
            {
                found = i;
                Missiles[i].Seen = 0;
            }
        }
        return found;
    }

    /// <summary>Marks every sound of a creature unseen; the index of the last, -1 none.</summary>
    // orig: ResetATQSfx_ (atqlist.c)
    public int ResetSounds(int mon)
    {
        var found = -1;
        for (var i = 0; i < SoundCount; i++)
        {
            if (Sounds[i].Creature == mon)
            {
                found = i;
                Sounds[i].Seen = 0;
            }
        }
        return found;
    }

    // takes entry i out by moving the later ones down; the old last entry stays behind as it was
    private static void Remove<T>(T[] list, ref int count, int i)
    {
        count--;
        for (var j = i; j < count; j++)
        {
            list[j] = list[j + 1];
        }
    }

    /// <summary>
    /// Takes a creature out of the fight. With <paramref name="all"/> everything of it goes; without (it merely died) its blows, thefts and smashes go but its other deeds stay,
    /// and its sounds stay when they belong to its dying animations.
    /// </summary>
    // orig: ClearATQMonster_ (atqlist.c)
    // as the original behaves; C: the dying sequences are asked again for each sound of the creature, the death's with the entry's creature, the fall's with mon
    public void RemoveCreature(int mon, bool all, IFightWorldSeams seams)
    {
        var n = KeyEventCount;
        for (var i = 0; i < n;)
        {
            if (KeyEvents[i].Creature == mon)
            {
                Remove(KeyEvents, ref n, i);
            }
            else
            {
                i++;
            }
        }
        KeyEventCount = n;
        n = DeedCount;
        for (var i = 0; i < n;)
        {
            var d = Deeds[i];
            if (d.Creature == mon && (all || d.Kind is DeedBlow or DeedSteal or DeedSmash))
            {
                Remove(Deeds, ref n, i);
            }
            else
            {
                i++;
            }
        }
        DeedCount = n;
        n = EffectCount;
        for (var i = 0; i < n;)
        {
            if (Effects[i].Creature == mon)
            {
                Remove(Effects, ref n, i);
            }
            else
            {
                i++;
            }
        }
        EffectCount = n;
        n = MissileCount;
        for (var i = 0; i < n;)
        {
            if (Missiles[i].Creature == mon)
            {
                Remove(Missiles, ref n, i);
            }
            else
            {
                i++;
            }
        }
        MissileCount = n;
        n = SoundCount;
        for (var i = 0; i < n;)
        {
            var s = Sounds[i];
            if (s.Creature != mon || (!all && (seams.Animations.DeathAnimation(s.Creature, AnimationSequences.Death) == s.Sequence || seams.Animations.DeadDownAnimation(mon, AnimationSequences.DeadDown) == s.Sequence)))
            {
                i++;
            }
            else
            {
                Remove(Sounds, ref n, i);
            }
        }
        SoundCount = n;
    }

    /// <summary>
    /// The scene objects' animations, one frame per whole update tick: a new one first jumps to its first frame, then the frame steps towards the last
    /// (down when the last is below the first); an animation that has reached its last frame leaves the list.
    /// </summary>
    // orig: CheckATQAnimObjects_ (atqlist.c)
    // as the original behaves; C: the ticks are the signed quotient, the rest is kept; the step compares the frame as signed
    public void StepSceneAnimations(int frameMs, int updateMs)
    {
        var n = SceneAnimationCount;
        for (var i = 0; i < n;)
        {
            ref var a = ref SceneAnimations[i];
            var o = a.Object!;
            var seq = o.Sequences[a.Sequence];
            if (a.Pending != 0)
            {
                o.Frame = seq.First;
                a.Pending = 0;
                a.Time = 0;
            }
            else
            {
                a.Time += frameMs;
            }
            var ticks = a.Time / updateMs;
            a.Time -= updateMs * ticks;
            var done = false;
            for (var t = 0; t < ticks && !done; t++)
            {
                if (seq.Last >= seq.First)
                {
                    if (seq.Last <= o.Frame)
                    {
                        done = true;
                    }
                    else
                    {
                        o.Frame++;
                    }
                }
                else if (seq.Last >= o.Frame)
                {
                    done = true;
                }
                else
                {
                    o.Frame--;
                }
            }
            if (done)
            {
                Remove(SceneAnimations, ref n, i);
                SceneAnimationCount = n;
            }
            else
            {
                i++;
            }
        }
    }

    // the creature's object and the animation it plays now
    private (WorldObject Body, int Playing) Playing(int mon) => (world.CreatureObjects[mon], table[mon].AnimSeq);

    // due at the action frame while its animation plays; once it was seen, due at once when another plays
    private bool AtAction(int mon, int sequence, ref int seen)
    {
        var (body, playing) = Playing(mon);
        if (playing != sequence)
        {
            return seen != 0;
        }
        seen = 1;
        return body.Sequences[playing].Action <= body.Frame;
    }

    /// <summary>
    /// Walks the queue once, every update: the key events, the sounds, the deeds, the missiles and the effects, in that order. An entry fires when its animation has reached
    /// its frame, or when it was seen and its creature now plays another animation; it then leaves the list.
    /// </summary>
    // orig: ATQCheck_ (atqlist.c); as the original behaves; the effects of a fired entry are seams (IAttackQueueDeeds) in the original's order
    public void Check(IAttackQueueDeeds deeds)
    {
        FireKeyEvents(deeds);
        FireSounds(deeds);
        FireDeeds(deeds);
        FireMissiles(deeds);
        FireEffects(deeds);
    }

    // C: a key event is due at the first frame plus its delay, not at the action frame
    private void FireKeyEvents(IAttackQueueDeeds deeds)
    {
        for (var i = 0; i < KeyEventCount;)
        {
            ref var k = ref KeyEvents[i];
            var mon = k.Creature;
            var (body, playing) = Playing(mon);
            bool due;
            if (playing == k.Sequence)
            {
                k.Seen = 1;
                due = body.Sequences[playing].First + k.Delay <= body.Frame;
            }
            else
            {
                due = k.Seen != 0;
            }
            if (!due)
            {
                i++;
                continue;
            }
            if (k.Kind == KeyAttachItem)
            {
                if (k.Item != 0)
                {
                    deeds.AttachItem(mon, k.Item, k.Part);
                }
                if (k.Sound >= 0)
                {
                    deeds.Sound(k.Sound, mon);
                }
            }
            var n = KeyEventCount;
            Remove(KeyEvents, ref n, i);
            KeyEventCount = n;
        }
    }

    private void FireSounds(IAttackQueueDeeds deeds)
    {
        for (var i = 0; i < SoundCount;)
        {
            ref var s = ref Sounds[i];
            if (!AtAction(s.Creature, s.Sequence, ref s.Seen))
            {
                i++;
                continue;
            }
            deeds.Sound(s.Sound, s.Creature);
            var n = SoundCount;
            Remove(Sounds, ref n, i);
            SoundCount = n;
        }
    }

    // C: a spell with no target above 0 is placed at the caster's own collision base; a deed of an unknown kind is dropped
    private void FireDeeds(IAttackQueueDeeds deeds)
    {
        for (var i = 0; i < DeedCount;)
        {
            ref var d = ref Deeds[i];
            var mon = d.Creature;
            if (!AtAction(mon, d.Sequence, ref d.Seen))
            {
                i++;
                continue;
            }
            switch (d.Kind)
            {
                case DeedSpell:
                    deeds.SpellHits(d.Argument, mon, d.Target, d.Target > 0 ? d.Target : mon);
                    break;
                case DeedBlow:
                    if (deeds.LandBlow(mon, d.Target, d.Argument))
                    {
                        deeds.ShowMessage();
                    }
                    break;
                case DeedSteal:
                    deeds.Steal(mon, d.Target);
                    break;
                case DeedSmash:
                    deeds.Smash(mon, d.Target);
                    break;
                case DeedDrop:
                    if (world.CreatureObjects[mon].Parts[d.Argument] is not null)
                    {
                        deeds.DropFromHand(mon, d.Argument);
                    }
                    break;
            }
            var n = DeedCount;
            Remove(Deeds, ref n, i);
            DeedCount = n;
        }
    }

    // C: the missile's creature word is written before the charges, the network is told between; a missile with no target is not launched but still leaves the list
    private void FireMissiles(IAttackQueueDeeds deeds)
    {
        for (var i = 0; i < MissileCount;)
        {
            ref var m = ref Missiles[i];
            var mon = m.Creature;
            if (!AtAction(mon, m.Sequence, ref m.Seen))
            {
                i++;
                continue;
            }
            var body = world.CreatureObjects[mon];
            var part = m.Hand switch { 0 => RightHand, 1 => LeftHand, _ => 0 };
            var held = part != 0 ? body.Parts[part] : null;
            if (held is not null)
            {
                deeds.ReleaseMissile(mon, part, m);
                table[mon].ThrownWord = m.ThrownWord;
                deeds.MissileReleased(mon);
                if (mon < CreatureTable.PartySlots)
                {
                    deeds.DepleteMemberCharges(mon, m.Slot, m.Weapon, m.Ammunition);
                }
                else
                {
                    deeds.DepleteCreatureCharges(mon, m.Ammunition);
                }
            }
            if (m.Target != CreatureTable.NoTarget)
            {
                deeds.LaunchMissile(mon, m, held);
            }
            var n = MissileCount;
            Remove(Missiles, ref n, i);
            MissileCount = n;
        }
    }

    // C: an attach point the model lacks counts as none
    private void FireEffects(IAttackQueueDeeds deeds)
    {
        for (var i = 0; i < EffectCount;)
        {
            ref var f = ref Effects[i];
            var mon = f.Creature;
            if (!AtAction(mon, f.Sequence, ref f.Seen))
            {
                i++;
                continue;
            }
            var attach = f.Attach;
            if (attach != -1 && !deeds.HasAttach(mon, attach))
            {
                attach = -1;
            }
            deeds.StartEffect(f, attach);
            var n = EffectCount;
            Remove(Effects, ref n, i);
            EffectCount = n;
        }
    }
}
