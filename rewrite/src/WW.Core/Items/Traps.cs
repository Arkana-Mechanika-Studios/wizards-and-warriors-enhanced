using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.World;

namespace WW.Core.Items;

/// <summary>
/// A box's lock and trap (a 36-byte record of the level's <c>D6TRAPnn.DAT</c>): the object it guards, which traps it may be and which it is once decided,
/// its level, what each member has learnt of it, and the chest monster that may wait inside instead.
/// </summary>
// orig: _gTrap (traps.c), InitSpokeTraps_ (traps.c); the records it reads; the fields as traps.c's functions read them (as the original behaves)
public sealed class Trap
{
    /// <summary>The states of <see cref="State"/>.</summary>
    public const short Open = 0, Undecided = 1, Decided = 2;
    /// <summary>How many trap kinds <see cref="Kinds"/> names (bits 0 to 13).</summary>
    public const int KindCount = 14;

    /// <summary>The object id it guards (+0; <c>gOBJTag[GetObjNum(id)]</c> is the box's tag).</summary>
    public int ObjectId;
    /// <summary>The kinds it may be, a bit each (+4); once decided, 0 when it is not (or no longer) armed.</summary>
    public int Kinds;
    /// <summary>The kind it is once decided (+8): the trap names' index and <c>TrapEffect_</c>'s case, 0 none.</summary>
    public int Kind;
    /// <summary>The state (+0xC): <see cref="Open"/>, <see cref="Undecided"/>, <see cref="Decided"/>.</summary>
    public short State;
    /// <summary>The box's treasure record in <c>D6TREAS.DAT</c> (+0xE).</summary>
    public short TreasureRecord;
    /// <summary>The members who have inspected it, a bit each (+0x10).</summary>
    public short Inspected;
    /// <summary>How often it was set off (+0x12); -1 once it jammed.</summary>
    public short SetOffs;
    /// <summary>Its level (+0x14), against the members' skill.</summary>
    public byte Level;
    /// <summary>The byte at +0x15: when set, setting it off never springs the box (meaning UNCERTAIN).</summary>
    public byte NeverSprings;
    /// <summary>What each member made of it when inspecting (+0x16, one byte a member): the kind, or 0.</summary>
    public byte[] Ratings { get; } = new byte[Party.Size];
    /// <summary>The percent chance, when it is decided, that it is not armed after all (+0x1C).</summary>
    public byte AbsentChance;
    /// <summary>The percent chance a chest monster waits inside an unarmed box (+0x1D).</summary>
    public byte MonsterChance;
    /// <summary>The chest monster's type (+0x1E), none when not above 0.</summary>
    public short MonsterType;
    /// <summary>How the chest monster comes (+0x20): 1 out of the chest (raised 140 and bound to it), 2 the other sequence.</summary>
    public int MonsterKind;
}

/// <summary>A trap's or a lock's line, by the text the original writes (the text is presentation's).</summary>
// orig: BlowTheTrap_, PryTheBox_, ExamineTrap_, DisarmTheTrap_, SetOffTheTrap_ (traps.c)
// the text pointers their
// sprintf_ calls read, named by what is said (meaning UNCERTAIN where marked)
public enum TrapLine
{
    /// <summary>The trap goes off (0xB0598C): the member and the trap's name.</summary>
    Blown,
    /// <summary>The box is pried open (0xB05ABC).</summary>
    Pried,
    /// <summary>The prying fails (0xB05AC0).</summary>
    NotPried,
    /// <summary>The lock is jammed (0xB05A84; meaning UNCERTAIN).</summary>
    Jammed,
    /// <summary>The trap is disarmed (0xB0599C): the member and the trap's name.</summary>
    Disarmed,
    /// <summary>There was no trap (0xB05A14).</summary>
    NoTrap,
    /// <summary>Setting it off did nothing, quietly (0xB05A7C; meaning UNCERTAIN).</summary>
    NothingQuiet,
    /// <summary>Setting it off jammed it (0xB05A88; meaning UNCERTAIN).</summary>
    JammedNow,
    /// <summary>Setting it off failed, the second way (0xB05A8C; meaning UNCERTAIN).</summary>
    StillShutQuiet,
    /// <summary>Setting it off failed (0xB05998; meaning UNCERTAIN).</summary>
    StillShut,
    /// <summary>Setting it off from afar sprang the box (0xB05A80): the member and the prop.</summary>
    SprungFromAfar,
}

/// <summary>What the trap rules call that is not theirs.</summary>
// new: the seams of TrapRules, by the original callee each stands for
public interface ITrapSeams
{
    /// <summary>A trap's or lock's line; <paramref name="toPlayer"/> when the original sends it to the member's player rather than to all.</summary>
    // orig: sprintf_, CombatMessage_ (combat.c) seam: messages (the names come from MyName_, gTrapName, the item or prop)
    void Line(TrapLine line, int member, int kind, bool toPlayer);

    /// <summary>A member says one of its cries (18 disarmed, 19 a trap went off).</summary>
    // orig: NetMsg_PCTALK_ (network.c) seam: speech
    void Talk(int member, int cry);

    /// <summary>The trap's spell goes off: an effect from a place toward the member's chest, with the member, the power and the spell's row.</summary>
    // orig: VecBaseToDestDirMat_ (vector.c), NetMsg_EFX_ (network.c) seam: the effect and its direction
    void TrapSpell(int effect, Vec3 from, Vec3 toward, int member, int power, int spellRow);

    /// <summary>A sound at a place.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam: sound (called with 4 and -1)
    void Sound(int sound, Vec3 at);

    /// <summary>The box's object plays its opening (sequence 0).</summary>
    // orig: ATQAnimSet_ (atqlist.c) seam: animation
    void OpenAnimation(int slot);

    /// <summary>The box's opening sound.</summary>
    // orig: OpenChestSFX_ (traps.c) seam: sound
    void OpenSound(int slot);

    /// <summary>The box's lid is hidden (an empty box: <c>GraphObj_HidePolys_(obj, 1, 0)</c>).</summary>
    // orig: GraphObj_HidePolys_ (graphobj.c) seam: the box's look
    void HideLid(int slot);

    /// <summary>A chest monster of a type comes at a place; its creature slot, 0 none.</summary>
    // orig: ChestMonster_ (genenc.c) seam: making creatures
    int ChestMonster(int member, Vec3 place, Vec3 turn, int type);

    /// <summary>The chest monster starts its sequence (250 or 251).</summary>
    // orig: InitTrapMonster_ (traps.c) seam: animation (it writes the creature's action words, +0x10E among them, and calls IntrMonsterAnimSet_)
    void ReadyChestMonster(int mon, int sequence);

    /// <summary>An object is bound to another as an extension of a kind (0 a box's treasure, 3 its monster).</summary>
    // orig: NetMsg_ADDOEXT_ (network.c) seam: the object extensions
    void AddExtension(int slot, int other, int kind);

    /// <summary>The chest monster bound to the box follows it.</summary>
    // orig: UpdateChestMonster_ (objext.c) seam: the object extensions
    void UpdateChestMonster(int slot);

    /// <summary>A prop's lock that is a switch is hit (as by a deed, with 1).</summary>
    // orig: HitTheSwitch_ (events.c) seam: events
    void HitSwitch(int member, int tag, int power);

    /// <summary>The member is told how the trap looks (only a line).</summary>
    // orig: RateTrap_ (traps.c) seam: messages
    void RateLine(int member, int tag);

    /// <summary>The member starts its disarming sequence.</summary>
    // orig: SetTrapDisarm_ (traps.c) seam: animation (it writes the creature's action words, +0x10E among them, and calls IntrMonsterAnimSet_)
    void StartDisarming(int member);

    /// <summary>The 200-byte treasure record of a box: ten entries.</summary>
    // orig: open_, lseek_, read_, close_ of D6TREAS.DAT (clib) seam: the file (WW.Content's TreasureTables reads it)
    IReadOnlyList<TreasureEntry> TreasureRecord(int record);
}

/// <summary>
/// Locks and traps on boxes: the members' skill against them, deciding a trap when it is first touched, inspecting, prying, disarming and setting it off,
/// what it does when it goes off, and opening the box (its treasure, its switch or the item it is).
/// </summary>
// orig: DisarmSkill_, InspectSkill_, IsTrapActive_, FixTheTrap_, InspectTrap_
// orig: OpenTheBox_ (traps.c)
// orig: TrapEffect_, TrapSpell_, BlowTheTrap_, PryTheBox_, ExamineTrap_
// orig: DisarmTheTrap_ (traps.c)
// orig: SetOffTheTrap_ (traps.c); as the original behaves; tests: WW.FunctionTests TrapAdapters
public sealed class TrapRules(IReadOnlyList<Trap> traps, ObjectIds ids, LevelObjects objects, CreatureTable table, Party party, CharacterSheet sheet, KeyRules keys,
    IReadOnlyList<EventSwitch> switches, BlowLanding landing, SpellRules spellRules, BoxTreasure boxes, ItemDeeds deeds, GameRandom random, ITrapSeams seams)
{
    private const int NoTrap = -1, Busy = -2, Unlocked = -1;
    private const int FighterRoles = CharacterSheet.FighterRoles, AnyRole = 0, Thief = 3, MostLevels = 10;
    private const int DisarmCry = 18, BlownCry = 19, OutSequence = 250, OtherSequence = 251, MonsterExtension = 3, SpringsQuietly = 2, FromAfar = 4;
    private const float MonsterLift = 140f;
    private const short MonsterOut = 1, MonsterOther = 2;

    /// <summary>The rules the game plays with: trap kind 2's spell asks <see cref="RuleSets.RuleSwitches.TrapKindTwoByLevel"/>.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>How likely the member disarms a trap of a level, percent, 5 to 95: a thief (class 3) 25, a fighter 20, else 5 plus twice its level; plus three times its fighter level (at most 10), the dexterity, 15 with the keen eye, ten per level of the locks skill above the trap's.</summary>
    // orig: DisarmSkill_ (traps.c)
    // as the original behaves; C: the dexterity is the ability word at pc +0x24; a member with no fighter level counts its level in every role (ClassExpLevel_ kind 0)
    public int DisarmChance(int member, int level)
    {
        var pc = party[member]!;
        var fighter = CharacterSheet.ClassLevel(pc, FighterRoles);
        int chance;
        if (pc.ClassCode == Thief || fighter > 0)
        {
            chance = pc.Abilities[Dexterity] + (pc.ClassCode == Thief ? 25 : 20) + 3 * Math.Min(fighter, MostLevels);
        }
        else
        {
            chance = pc.Abilities[Dexterity] + 5 + 2 * Math.Min(CharacterSheet.ClassLevel(pc, AnyRole), MostLevels);
        }
        if (sheet.TraitUsable(member, (int)Trait.Trickery))
        {
            chance += 15;
        }
        chance += 10 * (pc.SkillLevel(Skill.TrapsAndLocks) - level);
        return chance < 5 ? 5 : chance > 95 ? 95 : chance;
    }

    /// <summary>How likely the member sees what a trap is, percent, 10 to 90: 50 plus three times its fighter level (at most 10) for a thief or a fighter, else 15 plus its level in every role (at most 10); 15 with the keen eye, ten per level of the locks skill above the trap's.</summary>
    // orig: InspectSkill_ (traps.c); as the original behaves
    public int InspectChance(int member, int level)
    {
        var pc = party[member]!;
        var fighter = CharacterSheet.ClassLevel(pc, FighterRoles);
        int chance;
        int levels;
        if (pc.ClassCode == Thief || fighter > 0)
        {
            levels = Math.Min(fighter, MostLevels);
            chance = 50 + 2 * levels;
        }
        else
        {
            chance = 15;
            levels = CharacterSheet.ClassLevel(pc, AnyRole);
        }
        chance += Math.Min(levels, MostLevels);
        if (sheet.TraitUsable(member, (int)Trait.Trickery))
        {
            chance += 15;
        }
        chance += 10 * (pc.SkillLevel(Skill.TrapsAndLocks) - level);
        return chance < 10 ? 10 : chance > 90 ? 90 : chance;
    }

    private const int Dexterity = 3;

    /// <summary>Whether the first trap on a tag is still shut (not open).</summary>
    // orig: IsTrapActive_ (traps.c); as the original behaves
    public bool IsActive(int tag) => First(tag) is var i && i != NoTrap && traps[i].State != Trap.Open;

    /// <summary>
    /// A trap is decided when first touched: cleared, then perhaps not armed after all; an armed one becomes one of its kinds at random; an unarmed one may
    /// hold a chest monster, which comes out (the box opens) and leaves the box open.
    /// </summary>
    // orig: FixTheTrap_ (traps.c)
    // as the original behaves; C: the state stays Decided when no monster comes (no draw, no type or no object), Open once one was tried
    public void Decide(int member, int index, int tag)
    {
        var t = traps[index];
        if (t.State == Trap.Decided)
        {
            return;
        }
        t.State = Trap.Decided;
        Array.Clear(t.Ratings);
        t.Kind = 0;
        t.SetOffs = 0;
        t.Inspected = 0;
        if (random.Next(100) < t.AbsentChance)
        {
            t.Kinds = 0;
        }
        if (t.Kinds != 0)
        {
            var possible = Enumerable.Range(0, Trap.KindCount).Where(k => (t.Kinds & (1 << k)) != 0).ToArray();
            if (possible.Length > 0)
            {
                t.Kind = possible[random.Next(possible.Length)];
            }
            else
            {
                t.Kinds = 0;
            }
            return;
        }
        if (random.Next(100) >= t.MonsterChance || t.MonsterType <= 0 || objects[ObjectRef.Of(tag).Index] is not { } box)
        {
            return;
        }
        var slot = ObjectRef.Of(tag).Index;
        var place = box.Place;
        if (t.MonsterKind == MonsterOut)
        {
            place = place with { Y = (float)(place.Y + (double)MonsterLift) };
        }
        seams.OpenAnimation(slot);
        seams.OpenSound(slot);
        var mon = seams.ChestMonster(member, place, box.Turn, t.MonsterType);
        if (mon != 0)
        {
            seams.ReadyChestMonster(mon, t.MonsterKind == MonsterOther ? OtherSequence : OutSequence);
            if (t.MonsterKind == MonsterOut)
            {
                seams.AddExtension(slot, mon, MonsterExtension);
                seams.UpdateChestMonster(slot);
            }
        }
        t.State = Trap.Open;
    }

    /// <summary>The member inspects a trap: it is marked as inspected by the member, who learns its kind (an armed trap's kind is always learnt when above 0).</summary>
    // orig: InspectTrap_ (traps.c); as the original behaves; C: a failed draw clears only a kind not above 0, so the draw changes nothing that can be seen
    public void Inspect(int member, int index)
    {
        var t = traps[index];
        t.Inspected |= (short)(1 << member);
        t.Ratings[member] = 0;
        if (t.Kinds == 0)
        {
            return;
        }
        var kind = t.Kind;
        var skill = InspectChance(member, t.Level);
        if (random.Next(100) >= skill && kind <= 0)
        {
            kind = 0;
        }
        t.Ratings[member] = (byte)kind;
    }

    /// <summary>
    /// The box opens: a prop that is a box gets its treasure, a prop with a lock that is a switch has the switch hit, an item is taken; the trap is then open.
    /// Nothing happens when the object is gone.
    /// </summary>
    // orig: OpenTheBox_ (traps.c); as the original behaves
    public void Open(int member, int tag, int index, int power)
    {
        var slot = ObjectRef.Of(tag).Index;
        if (objects[slot] is not { } box)
        {
            return;
        }
        if (ObjectRef.Of(tag).IsProp)
        {
            if ((box.PropFlags & LevelObject.BoxProp) != 0)
            {
                boxes.FillChest(member, tag, traps[index].TreasureRecord);
            }
            else if ((box.PropFlags & LevelObject.LockProp) != 0)
            {
                seams.HitSwitch(member, tag, power);
            }
        }
        else if (ObjectRef.Of(tag).IsItem)
        {
            deeds.GetItem(member, slot, 0);
        }
        traps[index].State = Trap.Open;
    }

    /// <summary>
    /// The trap goes off when it is armed and decided: the member cries (unless quiet), the line, the trap's spell; disarmed after if asked.
    /// </summary>
    // orig: BlowTheTrap_ (traps.c); as the original behaves
    public void Blow(int member, int index, int tag, bool disarmAfter, bool quiet)
    {
        var t = traps[index];
        if (t.Kinds == 0 || t.Kind == 0)
        {
            return;
        }
        var kind = t.Kind;
        if (!quiet)
        {
            seams.Talk(member, BlownCry);
        }
        seams.Line(TrapLine.Blown, member, kind, false);
        Effect(member, kind, tag, t.Level);
        if (disarmAfter)
        {
            t.Kinds = 0;
            t.Kind = 0;
        }
    }

    /// <summary>A trap kind's spell from the box at the member: kinds 1 to 13, each an effect, a sound and a spell; the power is minus the level (at least 1).</summary>
    // orig: TrapEffect_ (traps.c); as the original behaves; C: only an item's or a prop's tag with its object (else a debug line and nothing)
    // BUG: kind 2 picks its spell by the power, which is negative here, so always the first (93); the Fixed rules pick it by the level (switch 1.1.18c)
    public void Effect(int member, int kind, int tag, int level)
    {
        if (!(ObjectRef.Of(tag).IsItem || ObjectRef.Of(tag).IsProp) || objects[ObjectRef.Of(tag).Index] is not { } box)
        {
            return;
        }
        var power = -(level < 1 ? 1 : level);
        if (kind is < 1 or > 13)
        {
            return;
        }
        var (effect, sound, spell) = TrapSpell(kind);
        if (kind == 2)
        {
            spell = (GameRules.IsOn(RuleSets.RuleSwitches.TrapKindTwoByLevel) ? -power : power) switch { < 4 => 93, < 9 => 98, _ => 102 };
        }
        Spell(effect, sound, spell, box.Place, member, power);
    }

    // TrapEffect_'s cases 1 to 13: the effect, the sound, the spell (kind 2's spell is chosen in Effect)
    private static (int Effect, int Sound, int Spell) TrapSpell(int kind) => kind switch
    {
        1 => (77, 59, 61), 2 => (88, 605, 93), 3 => (20, 66, 65), 4 => (4, 11, 31), 5 => (85, 64, 1012), 6 => (11, 55, 99), 7 => (92, 59, 83),
        8 => (24, 604, 43), 9 => (84, 64, 1016), 10 => (0, 11, 24), 11 => (6, 12, 77), 12 => (13, 13, 72), _ => (90, 62, 90),
    };

    /// <summary>A trap's spell: aimed from the box at the member's chest (three quarters of its height), with its sound, then the effect with the spell's row.</summary>
    // orig: TrapSpell_ (traps.c)
    // as the original behaves; C: fld height; fmul 3.0f; fmul 0.25f; fadd y; fstp: the sum in a double, then a float; no member (-1), nothing
    public void Spell(int effect, int sound, int spell, Vec3 from, int member, int power)
    {
        if (member == -1)
        {
            return;
        }
        var c = table[member];
        var toward = c.Position with { Y = (float)((double)c.Height * 3f * 0.25f + c.Position.Y) };
        if (sound != 0)
        {
            seams.Sound(sound, from);
        }
        seams.TrapSpell(effect, from, toward, member, power, spellRules.ItemSpell(spell));
    }

    /// <summary>
    /// The member pries a box open with a power: the chance is 45 plus 20 for each point of power above the trap's level less 1 (0 to 95). Careful, a success
    /// disarms it and a failure sets it off one time in power + 1; not careful, it goes off quietly. Then the line, and a success opens the box.
    /// </summary>
    // orig: PryTheBox_ (traps.c); as the original behaves (items part 2's function test found that the first port passed the wrong member and object here)
    public void Pry(int member, int tag, int power, bool careful)
    {
        var index = First(tag);
        if (index == NoTrap || traps[index].State == Trap.Open)
        {
            return;
        }
        if (traps[index].State == Trap.Undecided)
        {
            Decide(member, index, tag);
            if (traps[index].State == Trap.Open)
            {
                return;
            }
        }
        var t = traps[index];
        var chance = 20 * (power + 1 - t.Level) + 45;
        chance = chance < 0 ? 0 : chance > 95 ? 95 : chance;
        var opened = random.Next(100) < chance;
        if (careful && opened)
        {
            t.Kinds = 0;
        }
        else if (!careful || random.Next(power + 1) == 0)
        {
            Blow(member, index, tag, false, true);
        }
        if (opened)
        {
            seams.Line(TrapLine.Pried, member, tag, false);
            Open(member, tag, index, Unlocked);
        }
        else
        {
            seams.Line(TrapLine.NotPried, member, tag, false);
        }
    }

    /// <summary>
    /// The member examines a box with a key (a slot): -2 when it is busy or the box is opened or jammed; -1 when no trap is shut on it; else the trap's kind,
    /// with the level out. The right key disarms a locked prop's trap; an unarmed trap opens the box; the member inspects it once, is told how it looks and
    /// starts disarming.
    /// </summary>
    // orig: ExamineTrap_ (traps.c); as the original behaves; C: busy is the creature's action word above 1
    public int Examine(int member, int tag, int key, out int level)
    {
        level = 0;
        if (table[member].Action is not (CreatureAction.Ready or CreatureAction.Walking))
        {
            return Busy;
        }
        var index = First(tag);
        if (index == NoTrap || traps[index].State == Trap.Open)
        {
            return NoTrap;
        }
        if (traps[index].State == Trap.Undecided)
        {
            Decide(member, index, tag);
            if (traps[index].State == Trap.Open)
            {
                return NoTrap;
            }
        }
        var t = traps[index];
        if (ObjectRef.Of(tag).IsProp && objects[ObjectRef.Of(tag).Index] is { } box && (box.PropFlags & LevelObject.LockProp) != 0 && keys.RightKey(member, tag, key, switches, ids))
        {
            t.Kinds = 0;
        }
        if (t.Kinds == 0)
        {
            Open(member, tag, index, key);
            return Busy;
        }
        if (t.SetOffs < 0)
        {
            seams.Line(TrapLine.Jammed, member, 0, true);
            return Busy;
        }
        if ((t.Inspected & (1 << member)) == 0)
        {
            Inspect(member, index);
        }
        seams.RateLine(member, tag);
        seams.StartDisarming(member);
        level = t.Level;
        return t.Kind;
    }

    /// <summary>The member disarms the last shut trap on a tag: practice in locks (when asked) of the level plus 5 and a draw below it, the cry, the line, and the box opens. Always 1.</summary>
    // orig: DisarmTheTrap_ (traps.c); as the original behaves; C: the search keeps the last match
    public int Disarm(int member, int tag, int practice)
    {
        var index = LastShut(tag);
        if (index == NoTrap)
        {
            return 1;
        }
        var t = traps[index];
        var kind = t.Kind;
        t.Kinds = 0;
        if (practice > 0)
        {
            var points = t.Level + 5;
            landing.Train(member, (int)Skill.TrapsAndLocks, random.Next(points) + points);
        }
        seams.Talk(member, DisarmCry);
        seams.Line(kind != 0 ? TrapLine.Disarmed : TrapLine.NoTrap, member, kind, false);
        Open(member, tag, index, Unlocked);
        return 1;
    }

    /// <summary>
    /// The member sets the last shut trap on a tag off (the flags: 2 quietly, 4 from afar): the count goes up; the box springs open when a draw below the
    /// count passes the level plus 1 (not from afar, nor when it never springs). An armed trap goes off (disarmed if it sprang or from afar); an unarmed one
    /// may jam (a draw below five times the count). 1 when the box opened (or no trap), else 0.
    /// </summary>
    // orig: SetOffTheTrap_ (traps.c); as the original behaves
    public int SetOff(int member, int tag, int flags)
    {
        var index = LastShut(tag);
        if (index == NoTrap)
        {
            return 1;
        }
        var t = traps[index];
        var kind = t.Kind;
        t.SetOffs++;
        var fromAfar = (flags & FromAfar) != 0;
        var sprang = !fromAfar && t.NeverSprings == 0 && random.Next(t.SetOffs) > t.Level + 1;
        if (kind == 0)
        {
            if (sprang)
            {
                seams.Line((flags & SpringsQuietly) != 0 ? TrapLine.NothingQuiet : TrapLine.NoTrap, member, 0, true);
            }
            else if (fromAfar)
            {
                seams.Line(TrapLine.NothingQuiet, member, 0, true);
            }
            else if (random.Next(100) < 5 * t.SetOffs)
            {
                t.SetOffs = -1;
                seams.Line(TrapLine.JammedNow, member, 0, true);
            }
            else
            {
                seams.Line((flags & SpringsQuietly) != 0 ? TrapLine.StillShutQuiet : TrapLine.StillShut, member, 0, true);
            }
        }
        else
        {
            Blow(member, index, tag, sprang || fromAfar, false);
            if (fromAfar)
            {
                seams.Line(TrapLine.SprungFromAfar, member, tag, true);
            }
        }
        if (!sprang && !fromAfar)
        {
            return 0;
        }
        Open(member, tag, index, Unlocked);
        return 1;
    }

    // the first trap whose object's tag is this one (the searches of IsTrapActive_, PryTheBox_, ExamineTrap_ stop there)
    private int First(int tag)
    {
        for (var i = 0; i < traps.Count; i++)
        {
            if (ids.Tag(traps[i].ObjectId) == tag)
            {
                return i;
            }
        }
        return NoTrap;
    }

    // the last trap on the tag that is not open (the searches of DisarmTheTrap_ and SetOffTheTrap_ go on to the end)
    private int LastShut(int tag)
    {
        var found = NoTrap;
        for (var i = 0; i < traps.Count; i++)
        {
            if (ids.Tag(traps[i].ObjectId) == tag && traps[i].State != Trap.Open)
            {
                found = i;
            }
        }
        return found;
    }
}
