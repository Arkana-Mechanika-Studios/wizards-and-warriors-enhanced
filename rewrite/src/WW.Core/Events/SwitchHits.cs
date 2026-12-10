using WW.Core.Characters;
using WW.Core.Fight;

namespace WW.Core.Events;

/// <summary>What hitting a switch reaches outside the event state: the party's records past what <see cref="Party"/> holds, presentation and the network.</summary>
// new: the outside calls of HitTheSwitch_ (events.c)
public interface ISwitchSeams
{
    /// <summary>Whether the member may work a locked switch: its key <paramref name="key"/> in hand (pack slot <paramref name="slot"/>, -1 none).</summary>
    // orig: SwitchItemOK_ (events.c) seam: it reads the inventory and talks
    bool KeyFits(int member, int key, int slot);

    /// <summary>Sets the scores of the item in a member's pack slot (level 12's quest items).</summary>
    // orig: SetItemStats_ (events.c) seam
    void SetItemStats(int member, int slot, int enchantment, int a, int b, int c, int d, int e, int f);

    /// <summary>The member's gender word (pc +0x18): 1 female.</summary>
    // orig: _pc (d6glob.c) +0x18
    int Gender(int member);

    /// <summary>A member's quest flag (pc +0x1CE6 + n).</summary>
    // orig: _pc (d6glob.c) +7398 (semantics/pc.csv)
    byte QuestFlag(int member, int flag);

    /// <summary>Sets a member's quest flag.</summary>
    void SetQuestFlag(int member, int flag, byte value);

    /// <summary>The other players are told of a quest flag.</summary>
    // orig: NetMsg_PCQFLAG_ (network.c) seam
    void TellQuestFlag(int member, int flag);

    /// <summary>A pack slot went empty: the others are told.</summary>
    // orig: NetMsg_ZEROINVITEM_ (network.c) seam
    void TellSlotEmptied(int member, int slot);

    /// <summary>The switch gives its key back to the member.</summary>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c) seam; its last two arguments are 0
    void GiveItem(int member, int item);

    /// <summary>The switch gives its key back to the member with the flags the key had when the lock took it (switch X6).</summary>
    // new: a deviation from NetMsg_GIVEITEMTOPC_'s new item; without the walk's items, the item as GiveItem gives it
    void GiveItemMarked(int member, int item, byte flags) => GiveItem(member, item);

    /// <summary>The others are told a prop's polygon group was hidden or shown.</summary>
    // orig: NetMsg_XPOLYS_ (network.c) seam
    void TellPolygons(int objectSlot, int group, int hide);

    /// <summary>A sound at a place: kind 11 a BSP entity (who = bsp * 100,000 + entity), 10 a terrain object (who = its slot).</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam
    void Sound(int sound, int kind, int who, Vec3 place);

    /// <summary>Where a BSP entity is in the world.</summary>
    // orig: GetEntityWorldPos_ (entity.c) seam
    Vec3 EntityPlace(int bsp, int entity);

    /// <summary>The height a terrain object's model gives a sound's place (its model +0x6A0).</summary>
    // orig: gTerrObj[slot]->model (+0x68) +0x6A0 (model.c's height)
    float ModelHeight(int objectSlot);

    /// <summary>A terrain object's prop record: its name (the record's first bytes) and its sound (the word at +0x30).</summary>
    // orig: _gTerrObjData, _Prop (scenload.c)
    (string Name, short Sound) Prop(int objectSlot);

    /// <summary>A BSP entity's name.</summary>
    // orig: GetBspEntityName_ (bspfile.c) seam
    string EntityName(int packed);

    /// <summary>The member says something: 6 a switch worked, 20 "it does nothing" with what was touched.</summary>
    // orig: NetMsg_PCTALK_ (network.c) seam
    void Talk(int member, int message, string text);
}

/// <summary>
/// A party member (or the world) hits a switch: a lever, a gate's wheel, a door's handle. Every switch of the object hit is worked: a locked one wants its key, a key
/// may be used up, stay in the lock or come back; the switch toggles, sets its world state or runs its trigger, plays its sound and animation, hides or shows its
/// polygons, drives the switches linked to it, and a single-use one goes out of order. A switch out of order only makes the member say what it touched.
/// </summary>
// orig: HitTheSwitch_ (events.c); as the original behaves; tests: EventAdapters (function tests)
public sealed class SwitchHits(EventWorld w, EventMachine machine, Party party, IReadOnlyList<ItemKind> items, ISwitchSeams seams)
{
    /// <summary>Bit 31 of a key: a BSP entity, its BSP in bits 16..23 and the entity in the low word; else a terrain object's tag, its slot in the low word.</summary>
    public const uint EntityKey = 0x80000000;

    private const int PerBsp = 100000;
    private const int QuestSpoke = 12, QuestSwitch = 12;
    private const short BlessedItem = 0xC4, CursedItem = 0xCC;      // the two quest items of level 12
    private const int BlessedState = 74, CursedState = 77;           // their world states (WState[3146], WState[3149])
    private const int Female = 1, QuestFlag = 21;
    private const int SaysItWorked = 6, SaysNothing = 0x14;
    private const int EntitySound = 11, ObjectSound = 10;
    private const float SoundHeight = 24576f;                        // 0x46C00000
    private const byte Animates = 0x01, UsesKey = 0x02, GivesKey = 0x04, HidesPolygons = 0x08, KeyStays = 0x10, Relocks = 0x20, FromAfarOk = 0x40;

    /// <summary>Member <paramref name="member"/> (-1 the world) hits the switches of <paramref name="key"/>, holding pack slot <paramref name="slot"/> (-1 none); <paramref name="fromAfar"/> a missile's hit.</summary>
    // orig: HitTheSwitch_ (events.c); as the original behaves. Its answer is never read by a caller, so it is not kept.
    public void Hit(int member, uint key, int slot, int fromAfar)
    {
        if (w.MultiPlayer && !w.Controller)
        {
            return;                                                  // in a network game only the controller decides
        }
        var low = (int)(key & 0xFFFF);
        var kind = (key & EntityKey) != 0 ? 1 : 0;
        var obj = kind == 1 ? 0 : low;
        var entity = low;                                            // C: for a terrain object the entity and the BSP are stale stack words; only kind 1 reads them
        var bsp = (int)((key & 0xFF0000) >> 16);
        var packed = (PerBsp * bsp) + entity;
        for (var n = 1; n < w.Switches.Length; n++)
        {
            var sw = w.Switches[n];
            if (sw.IsEntity != kind)
            {
                continue;
            }
            var matches = kind == 1
                ? sw.ObjectId / PerBsp == bsp && sw.ObjectId % PerBsp == entity    // C: idiv, C division
                : unchecked((int)key) == w.Ids.Tag(sw.ObjectId);
            if (!matches)
            {
                continue;
            }
            if (w.States.Spoke == QuestSpoke && n == QuestSwitch && slot != -1 && QuestItem(member, slot))
            {
                return;
            }
            if (sw.Enabled == 0)
            {
                // out of order: the member says what it touched
                var touched = kind == 0 ? seams.Prop(obj).Name : seams.EntityName(packed);
                seams.Talk(member, SaysNothing, touched);
                continue;
            }
            // the lock: asked when the switch is off (always with the relock flag) unless its key is in the lock; a missile may pass it (flag 0x40)
            if ((sw.On == 0 || (sw.Flags & Relocks) != 0) && sw.Unlocked == 0 && sw.KeyItem > 0 && (fromAfar == 0 || (sw.Flags & FromAfarOk) == 0)
                && !seams.KeyFits(member, sw.KeyItem, slot))
            {
                return;
            }
            sw.On ^= 1;
            if (w.States.Spoke == QuestSpoke && n == QuestSwitch && sw.On != 0 && seams.Gender(member) == Female && seams.QuestFlag(member, QuestFlag) == 0)
            {
                seams.SetQuestFlag(member, QuestFlag, 1);
                if (w.MultiPlayer && w.Controller)
                {
                    seams.TellQuestFlag(member, QuestFlag);
                }
            }
            if (sw.Unlocked == 0 && !Keys(sw, member, slot, kind, obj, fromAfar))
            {
                return;
            }
            // what the switch does: a world state, or (a negative number) a trigger's routine for the member
            if (sw.Target >= 0)
            {
                SetTarget(sw);
            }
            else
            {
                var t = w.Triggers[-sw.Target];             // C: cdq, xor, sub: the absolute value
                machine.Run(t.Code, member, t.Data);
            }
            if (sw.OneShot != 0 || SpawnsOnce(n))
            {
                sw.Enabled = 0;
            }
            Sound(sw, kind, bsp, entity, packed, obj);
            if (kind != 1 && (sw.Flags & Animates) != 0)
            {
                AnimateProp(sw, obj);
            }
            if (sw.Link != 0)
            {
                machine.HitLinkSwitch(n, sw.Link, sw.On);
            }
            seams.Talk(member, SaysItWorked, "");
        }
    }

    /// <summary>The rules the game plays with (Classic when none is given): the level-3 drawer asks the Stout Mines' switch (D-S2, on in both presets), a socket
    /// X6, level 10's scorpion levers RU-3.</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>What the game keeps beyond the original's save: the marks of the keys the sockets hold (X6); null: none kept.</summary>
    public RuleSets.GameExtras? Extras { get; set; }

    // BUG: with switch X6 on (Fixed) a lock that uses up a single key and gives it back when switched off (a socket: the Evil Eye's in level 6) keeps the key's
    // flags and gives it back with them: the original gives a new item (NetMsg_GIVEITEMTOPC_ with no instance), so an Eye that was invoked came back fresh
    private bool KeepsMarks(EventSwitch sw) =>
        Extras is not null && (sw.Flags & (UsesKey | GivesKey)) == (UsesKey | GivesKey) && (items[sw.KeyItem].Flags & ItemKind.Stacks) == 0
        && GameRules.IsOn(RuleSets.RuleSwitches.SocketKeepsTheEye);

    // The writ put in the level-3 drawer (switch W10, state 24) clears state 30, "the party is inside the mines": a party at that drawer stands on level 3,
    // outside. The guard (NPC 14) reads state 30 to know which way the party goes; only his level-5 path (L00f4, which needs 5,73) sets it back to 0, so a
    // party that left the mines another way was told "Some 'o yer friends are still outside..." for good and never let in again (repro-3.md, D-S2).
    // orig: HitTheSwitch_ (events.c) sets the switch's world state; new: level 3's state 24 also clears 30 (switch D-S2, data-protecting)
    private void SetTarget(EventSwitch sw)
    {
        w.States[sw.Target] = sw.On;
        if (w.States.Spoke == MinesSpoke && sw.Target == DrawerState && sw.On != 0 && GameRules.IsOn(RuleSets.RuleSwitches.StoutMinesReentry))
        {
            w.States[InsideState] = 0;
        }
    }

    private const int MinesSpoke = 3, DrawerState = 24, InsideState = 30;

    // BUG: with switch RU-3 on (Fixed) level 10's levers W3, W4 and W5 work once, as one-shot switches: each runs a SPAWNAMONSTER trigger (T14 to T16, a Gold
    // Scorpion of 3,454 experience) that is not one-shot, and neither is the lever, so a lever pulled again and again made a scorpion each time, a farm
    private bool SpawnsOnce(int n) => ScorpionLeverOnce(w.States.Spoke, n, GameRules);

    /// <summary>Whether switch <paramref name="n"/> of level <paramref name="spoke"/> turns itself off after a pull under <paramref name="rules"/> (RU-3).</summary>
    public static bool ScorpionLeverOnce(int spoke, int n, RuleSets.GameRules rules) =>
        spoke == ScorpionSpoke && n is >= FirstScorpionLever and <= LastScorpionLever && rules.IsOn(RuleSets.RuleSwitches.ScorpionLeversOnce);

    private const int ScorpionSpoke = 10, FirstScorpionLever = 3, LastScorpionLever = 5;

    // level 12, switch 12: one of two quest items in hand becomes a magic item and sets its world state; the hit ends there
    private bool QuestItem(int member, int slot)
    {
        var item = party[member]!.Items[slot];
        if (item.Id == BlessedItem)
        {
            w.States[BlessedState] = 1;
            item.Flags |= InventoryItem.Magical;
            seams.SetItemStats(member, slot, 0x3F5, 4, 6, 8, 5, 5, 25);
            return true;
        }
        if (item.Id == CursedItem)
        {
            w.States[CursedState] = 1;
            item.Flags |= InventoryItem.Magical;
            seams.SetItemStats(member, slot, 0x69, 2, 9, 8, 4, 4, 25);
            return true;
        }
        return false;
    }

    // The key's fate and the polygons, while no key sits in the lock. False: the hit ends (a key to be used up, but no slot named).
    private bool Keys(EventSwitch sw, int member, int slot, int kind, int obj, int fromAfar)
    {
        if (sw.KeyItem != 0 && (sw.On != 0 || (sw.Flags & Relocks) != 0) && (sw.Flags & UsesKey) != 0)
        {
            if (slot == -1)
            {
                return false;
            }
            var held = party[member]!.Items[slot];
            if (held.Id == sw.KeyItem && KeepsMarks(sw))
            {
                Extras!.SocketMarks[sw.KeyItem] = held.Flags;
            }
            if (held.Id == sw.KeyItem)
            {
                // a stack loses one; anything else is used up
                held.Charges = (items[sw.KeyItem].Flags & ItemKind.Stacks) != 0 ? (held.Charges <= 0 ? 0 : held.Charges - 1) : 0;
                if (held.Charges == 0)
                {
                    seams.TellSlotEmptied(member, slot);
                }
            }
        }
        if (sw.On != 0)
        {
            if (sw.KeyItem != 0 && ((sw.Flags & UsesKey) != 0 || (fromAfar != 0 && (sw.Flags & FromAfarOk) != 0)) && (sw.Flags & KeyStays) != 0)
            {
                sw.Unlocked = unchecked((byte)sw.KeyItem);          // the key sits in the lock: no key needed next time
            }
        }
        else if (sw.KeyItem != 0 && (sw.Flags & GivesKey) != 0)
        {
            // switched off: the key comes back
            if (KeepsMarks(sw) && Extras!.SocketMarks.Remove(sw.KeyItem, out var flags))
            {
                seams.GiveItemMarked(member, sw.KeyItem, flags);
            }
            else
            {
                seams.GiveItem(member, sw.KeyItem);
            }
        }
        if (kind != 1 && (sw.Flags & HidesPolygons) != 0)
        {
            var hide = sw.On != 0 ? 1 : 0;
            w.Seams.HidePolygons(obj, 1, hide);
            seams.TellPolygons(obj, 1, hide);
        }
        return true;
    }

    // its own sound, else (a terrain object) its prop kind's sound
    private void Sound(EventSwitch sw, int kind, int bsp, int entity, int packed, int obj)
    {
        if (sw.Sound != 0)
        {
            if (kind == 1)
            {
                seams.Sound(sw.Sound, EntitySound, packed, seams.EntityPlace(bsp, entity));
            }
            else
            {
                seams.Sound(sw.Sound, ObjectSound, obj, new Vec3(0f, seams.ModelHeight(obj), SoundHeight));
            }
        }
        else if (kind == 0 && seams.Prop(obj).Sound > 0)
        {
            seams.Sound(seams.Prop(obj).Sound, ObjectSound, obj, new Vec3(0f, seams.ModelHeight(obj), SoundHeight));
        }
    }

    // on: the animation forward; off: back, when its animation set is loaded, else forward
    private void AnimateProp(EventSwitch sw, int obj) =>
        w.Seams.AnimateSwitchProp(obj, sw.On == 0 && w.Seams.SwitchPropAnimationLoaded(obj) ? 1 : 0);
}
