using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Scripts;

namespace WW.Core.Events;

/// <summary>
/// The 51 instructions of the event code that reach outside the event tables, as a table of named handlers by opcode: items put in the world and in the
/// level's occupied slots, a shrine's blessing, encounters, messages, effects, pools and fires, the item a member uses, moves and teleports, the level's
/// objects, the segment and town to load, the game's end. <see cref="EventMachine"/> keeps the flow, the queue, the states, the switches and the arming.
/// </summary>
// orig: ExecuteEventCode_ (events.c); its jump table (opcode 1 first)
// each handler as the original behaves, read with its pushes, pops and returns in
// tests: WW.FunctionTests Scripts2AdaptersE (function tests)
// C: an operand is the trigger data word the next code word names. Operands are read before the handler's tests, so a handler that does nothing still
// steps over them. D6Err_ is fatal in the game: here an InvalidOperationException with its text
public sealed partial class EventInstructions
{
    private const float ItemLift = 256f;                     // 0x43800000, PutItemInTheWorld_'s lift
    private const int ScatterRadius = 0x40, FlatDrop = 3, PlacedDrop = 1;
    private const byte FixedObject = 0x20;                    // object +0x74
    private const int BlessingSound = 0x3D, HealSound = 10;
    private const int UnknownClassValue = 100;
    private const int TraitA = 1, TraitB = 0xB, BlessedAbility = 5;
    private const int Heals = 0, RaisesHitPoints = 1, RaisesAbility = 2, GivesTrait = 3;
    private const int DamageSound = 4, DamageKind = -1, PoisonUnit = 0x1E;
    private const int ChimeProp = 0x2F, PropSoundKind = 10;
    private const float ChimeReach = 24576f;                  // 0x46C00000
    private const int MostPolygonGroups = 4;
    private const int FirstCreature = Party.Size, NotCounted = 0x02;
    private const int Towns = 3, EndingTown = 2;

    // the cures a healing shrine works, in the original's order
    private static ReadOnlySpan<int> Cures => [7, 1, 3, 6, 5, 4, 8, 9, 2];

    // orig: ExecuteEventCode_ (events.c); PCBLESSING's class table (15 classes)
    // C: for these classes a trait of 100 becomes a raise of ability 5; for the others trait 1 or 11
    private static ReadOnlySpan<bool> AbilityClasses => [false, true, true, true, false, true, false, false, false, false, false, true, false, false, false];

    private readonly EventWorld _w;
    private readonly EventDeedState _state;
    private readonly Party _party;
    private readonly LevelObjects _objects;
    private readonly IReadOnlyList<ItemKind> _kinds;
    private readonly GameRandom _random;
    private readonly Hazards _hazards;
    internal readonly EventMoves _moves;
    internal readonly EventEffects _effects;
    private readonly IEventDeedSeams _seams;
    private readonly Action<Step>?[] _table = new Action<Step>?[EventOp.Last + 1];

    /// <summary>The instructions over the level's event state, the party, the level's objects and item kinds.</summary>
    public EventInstructions(EventWorld world, EventDeedState state, Party party, LevelObjects objects, IReadOnlyList<ItemKind> kinds, GameRandom random,
        IEventDeedSeams seams, IBspTranslationSeams creatureMoves)
    {
        _w = world;
        _state = state;
        _party = party;
        _objects = objects;
        _kinds = kinds;
        _random = random;
        _seams = seams;
        _hazards = new Hazards(world, state, party, random, seams);
        _moves = new EventMoves(world, seams, creatureMoves);
        _effects = new EventEffects(world, state, seams);
        _table[0x12] = CreateItem;
        _table[EventOp.PcBlessing] = Blessing;
        _table[0x19] = SetWeather;
        _table[0x1B] = GenerateMonsters;
        _table[EventOp.TextMessage] = TextMessage;
        _table[EventOp.IfHasItem] = IfHasItem;
        _table[0x26] = EffectAtObject;
        _table[EventOp.MagicPool] = MagicPool;
        _table[EventOp.MagicFire] = MagicFire;
        _table[0x29] = TwiddleProp;
        _table[0x2A] = LoadSegment;
        _table[EventOp.IfUsingItem] = IfUsingItem;
        _table[EventOp.DamageMember] = DamageMember;
        _table[0x2E] = ShowText;
        _table[EventOp.UsedItemGone] = UsedItemGone;
        _table[EventOp.UsedItemCharge] = UsedItemCharge;
        _table[0x32] = IfSlotFree;
        _table[0x33] = IfSlotHolds;
        _table[0x34] = PutInSlot;
        _table[0x35] = ClearSlot;
        _table[0x36] = EffectFromPlace;
        _table[EventOp.MoveToNavTerrain] = s => MoveToNav(s, terrainToo: true, turn: true);
        _table[0x3A] = Combination;
        _table[EventOp.Teleport] = Teleport;
        _table[0x3C] = IfObjectInBound;
        _table[EventOp.RotateToNav] = RotateToNav;
        _table[0x3E] = SwitchFromState;
        _table[0x3F] = StateFromSwitch;
        _table[0x40] = AnimateObject;
        _table[0x41] = SwapObjects;
        _table[EventOp.EffectAtMember] = EffectAtMember;
        _table[0x43] = IfSwitchOn;
        _table[0x44] = PlaySound;
        _table[EventOp.MoveToNav] = s => MoveToNav(s, terrainToo: false, turn: false);
        _table[0x46] = HidePolygons;
        _table[0x47] = ChangeItems;
        _table[0x48] = PutInSlotLifted;
        _table[0x49] = TeleportObject;
        _table[EventOp.Ladder] = Ladder;
        _table[0x4B] = EffectFromPlace;
        _table[EventOp.SpawnMonster] = SpawnMonster;
        _table[0x4D] = SetNavFlag;
        _table[0x4E] = EffectBetween;
        _table[EventOp.EnterTown] = EnterTown;
        _table[EventOp.ItemToItem] = ItemToItem;
        _table[EventOp.IfEquipped] = IfEquipped;
        _table[0x52] = MoveProp;
        _table[EventOp.SetQuestFlagIf] = SetQuestFlagIf;
        _table[0x54] = EndGame;
        _table[0x55] = IfMonsterAlive;
        _table[0x56] = PropWalk;
    }

    /// <summary>The pools and fires (MAGICPOOL, MAGICFIRE: their only callers), for a test or a host that wants them alone.</summary>
    public Hazards Hazards => _hazards;

    /// <summary>Whether the table holds an opcode.</summary>
    public bool Handles(int op) => op is >= 0 and <= EventOp.Last && _table[op] is not null;

    /// <summary>
    /// Runs instruction <paramref name="op"/> whose operands start at <paramref name="pc"/>, for <paramref name="who"/> on a trigger's data; answers where the
    /// routine goes on.
    /// </summary>
    // orig: ExecuteEventCode_ (events.c); the dispatch (the 51 cases this table holds)
    public int Run(EventMachine machine, int op, int pc, int who, int[] data)
    {
        var step = new Step(_w.Code, machine, op, who, data) { Pc = pc };
        (_table[op] ?? throw new InvalidOperationException($"DEEP6: EVENT CMD ERROR ({op})"))(step);
        return step.Pc;
    }

    // new: one instruction's run: whom it is for, the trigger's data, and where its operands are read
    private sealed class Step(EventCode code, EventMachine machine, int op, int who, int[] data)
    {
        public int Pc;

        public int Op => op;

        public int Who => who;

        public EventMachine Machine => machine;

        // an operand: the trigger's data word its index names
        public int Next()
        {
            var value = data[code.Signed(Pc)];
            Pc += 2;
            return value;
        }

        // three operands as a place: each an integer made a float (fild, fstp dword)
        public Vec3 NextPlace()
        {
            float x = Next();
            float y = Next();
            float z = Next();
            return new Vec3(x, y, z);
        }

        // a conditional instruction's end: the jump's target, or the word after it
        public void JumpIf(bool yes) => Pc = yes ? code.Long(Pc) : Pc + 4;
    }

    // ---- helpers ----

    private PartyMember Member(int who) => _party[who] ?? throw new InvalidOperationException($"no party record in slot {who}");

    private static bool InParty(int who) => who is >= 0 and < Party.Size;

    // orig: ExecuteEventCode_ (events.c); the tests `who < 0` / `who > 6` of IFHASITEM, the used item, ITEMTOITEM, IFEQUIPPED and SETQFLAGIF
    // BUG: slot 6 passes these tests and the record after the party's last is read (the party has slots 0 to 5); here a fault
    private static bool InPartyOrJustPast(int who) =>
        who is >= 0 and <= Party.Size && (who < Party.Size ? true : throw new InvalidOperationException("an event for member 6: the record after the party's last"));

    private int Slot(int objectId) => _w.Ids.Slot(objectId);

    private WorldObject? Object(int slot) => _w.Objects.TerrainObjects.GetValueOrDefault(slot);

    private WorldObject ObjectOrFault(int slot) => Object(slot) ?? throw new InvalidOperationException($"an event reads object {slot}, which does not exist");

    private ref int Occupied(int n) => ref _state.Occupied[_w.States.Spoke * EventDeedState.SlotsPerSpoke + n];

    // a place given in a BSP's own space (the slot after the place; -1: the world's): the BSP's origin is added; an unloaded BSP is fatal
    // orig: ExecuteEventCode_ (events.c); the sequence each place instruction repeats (bspListBSP, D6Err_, Vec3_AddVec3_)
    private Vec3 InBsp(Vec3 at, int bsp, string fault)
    {
        if (bsp == -1)
        {
            return at;
        }
        if (!_w.Seams.BspLoaded(bsp))
        {
            throw new InvalidOperationException(fault);
        }
        return Collision.VectorMath.Sum(at, _seams.BspOrigin(bsp));
    }

    // the pack slot of the item a member is using, when it is of a kind: the ready mode "use item" (0x11) and the readied slot; -1 otherwise
    // orig: ExecuteEventCode_ (events.c)
    // the test IFUSINGITEM, the used item's two instructions and ITEMTOITEM share (gPCReadyMode, gPCReadyData, pc +0x298)
    private int UsedSlot(int who, int kind)
    {
        if (_state.ReadyMode[who] != EventDeedState.UseItemMode)
        {
            return -1;
        }
        var slot = _state.ReadyData[who];
        return slot != -1 && Member(who).Items[slot].Id == kind ? slot : -1;
    }

    // ---- items in the world and in the occupied slots ----

    // orig: ExecuteEventCode_ (events.c); CREATEITEM item, x, y, z, bsp: the item is scattered within 64 of the place
    private void CreateItem(Step s)
    {
        var item = s.Next();
        var at = s.NextPlace();
        at = InBsp(at, s.Next(), "DEEP6: SETOBJECT BSP IS NULL");
        _seams.PutItem(item, at, ItemLift, ScatterRadius, FlatDrop);
    }

    // orig: ExecuteEventCode_ (events.c); IFSLOTFREE n: jumps when occupied slot n is free; a slot whose object is gone is freed
    private void IfSlotFree(Step s)
    {
        ref var slot = ref Occupied(s.Next());
        if (slot != 0 && Object(slot) is null)
        {
            slot = 0;
        }
        s.JumpIf(slot == 0);
    }

    // orig: ExecuteEventCode_ (events.c); IFSLOTHOLDS n, kind: jumps when slot n holds an object of the kind (-1: any)
    private void IfSlotHolds(Step s)
    {
        var slot = Occupied(s.Next());
        var kind = s.Next();
        s.JumpIf(slot != 0 && Object(slot) is not null && (kind == -1 || kind == _objects.Data[slot]));
    }

    // orig: ExecuteEventCode_ (events.c); CLEARSLOT n: the slot's object is removed and the slot freed
    private void ClearSlot(Step s)
    {
        ref var slot = ref Occupied(s.Next());
        if (slot == 0)
        {
            return;
        }
        if (Object(slot) is not null)
        {
            _seams.RemoveObject(slot);
        }
        slot = 0;
    }

    // orig: ExecuteEventCode_ (events.c); PUTINSLOT item, x, y, z, bsp, n, turn, fixed: an item exactly at a place, kept in slot n
    // C: an occupied slot is only reported (D6Debug_ "SETOCCUPIED ALREADY OCCUPIED!!!"); the slot keeps the new object's number even when no object was made
    private void PutInSlot(Step s)
    {
        var item = s.Next();
        var at = s.NextPlace();
        at = InBsp(at, s.Next(), "DEEP6: SETOBJECT BSP IS NULL");
        ref var slot = ref Occupied(s.Next());
        var turn = s.Next();
        var isFixed = s.Next();
        if (slot != 0)
        {
            return;
        }
        slot = _seams.PutItem(item, at, ItemLift, 0, FlatDrop);
        if (Object(slot) is { } o)
        {
            Settle(slot, o, turn, isFixed);
        }
    }

    // orig: ExecuteEventCode_ (events.c); PUTINSLOT2 item, x, y, z, bsp, n, turn, fixed, lift: the same, the object then raised by lift
    // C: the drop's mode is 1, not 3; the raised object is registered on the terrain and its collision base placed before it is turned
    private void PutInSlotLifted(Step s)
    {
        var item = s.Next();
        var at = s.NextPlace();
        at = InBsp(at, s.Next(), "DEEP6: SETOBJECT BSP IS NULL");
        ref var slot = ref Occupied(s.Next());
        var turn = s.Next();
        var isFixed = s.Next();
        var lift = s.Next();
        if (slot != 0)
        {
            return;
        }
        slot = _seams.PutItem(item, at, ItemLift, 0, PlacedDrop);
        if (Object(slot) is { } o)
        {
            o.Position = o.Position with { Y = (float)((double)lift + o.Position.Y) };
            _seams.RegisterOnTerrain(slot);
            _seams.PlaceCollisionBase(slot);
            Settle(slot, o, turn, isFixed);
        }
    }

    // a placed item's heading (object +0x18), its matrix, and the bit that fixes it in place (object +0x74, 0x20)
    private void Settle(int slot, WorldObject o, int turn, int isFixed)
    {
        o.Heading = turn;
        _seams.UpdateMatrix(slot);
        if (isFixed != 0)
        {
            o.ObjectFlags |= FixedObject;
        }
    }

    // orig: ExecuteEventCode_ (events.c); CHANGEITEMS from, to: every object whose data word is `from` gets `to`; an instance it keeps
    // takes the new kind and its name
    // C: the walk starts at slot 0, not at the level's first object, and tests no item bit: a prop whose number equals `from` is renumbered too
    private void ChangeItems(Step s)
    {
        var from = s.Next();
        var to = s.Next();
        for (var slot = 0; slot < _objects.End; slot++)
        {
            if (_objects[slot] is not { } o || _objects.Data[slot] != from)
            {
                continue;
            }
            _objects.Data[slot] = to;
            if (o.KeptInstance is { } kept)
            {
                kept.Id = unchecked((short)to);
                CopyName(_kinds[to].Name, kept.Name);
            }
        }
    }

    // a string copy: the bytes up to and with the first 0; what lay after it in the target stays
    private static void CopyName(byte[] from, byte[] to)
    {
        for (var i = 0; i < from.Length && i < to.Length; i++)
        {
            to[i] = from[i];
            if (from[i] == 0)
            {
                break;
            }
        }
    }

    // ---- the party ----

    // orig: ExecuteEventCode_ (events.c); PCBLESSING kind, value, quest flag: a living member's gift, once (the quest flag); a member
    // that has had it is only healed. Kinds: 0 heals and cures, 1 changes the most hit points, 2 raises an ability, 3 gives a trait
    // orig: ExecuteEventCode_ (events.c); the kinds' jump table, the classes'
    // C: a trait of 100 is chosen by class; half of all traits become ability 5 instead; a trait the member has becomes the healing
    private void Blessing(Step s)
    {
        var kind = s.Next();
        var value = s.Next();
        var flag = s.Next();
        if (!InParty(s.Who))
        {
            return;
        }
        var who = s.Who;
        var c = _w.Creatures[who];
        if (c.InUse == 0 || c.DeathState != 0)
        {
            return;
        }
        var m = Member(who);
        if (m.QuestFlags[flag] != 0)
        {
            kind = Heals;
        }
        if (kind == GivesTrait)
        {
            if (value == UnknownClassValue)
            {
                value = 0;
                var memberClass = unchecked((ushort)m.ClassCode);
                if (memberClass < AbilityClasses.Length)
                {
                    if (AbilityClasses[memberClass])
                    {
                        value = BlessedAbility;
                        kind = RaisesAbility;
                    }
                    else
                    {
                        value = _random.Next(2) == 0 ? TraitA : TraitB;
                    }
                }
            }
            if (kind == GivesTrait && _random.Next(2) != 0)
            {
                value = BlessedAbility;
                kind = RaisesAbility;
            }
            if (kind == GivesTrait && _seams.Traits.HasTrait(who, value))
            {
                kind = Heals;
            }
        }
        switch (kind)
        {
            case Heals:
                _seams.Sound(HealSound);
                c.HitPoints = c.MaxHitPoints;
                _seams.RestoreMana(who);
                foreach (var cure in Cures)
                {
                    _seams.Cure(who, cure);
                }
                _seams.TellMember(who, 0);
                break;
            case RaisesHitPoints:
                _seams.Sound(BlessingSound);
                _seams.Line(EventLine.BlessingHitPoints, who, value);
                c.MaxHitPoints = unchecked((short)(c.MaxHitPoints + value));
                if (c.MaxHitPoints < 1)
                {
                    c.MaxHitPoints = 1;
                }
                if (c.MaxHitPoints < c.HitPoints)
                {
                    c.HitPoints = c.MaxHitPoints;
                }
                m.MaxHitPoints = c.MaxHitPoints;
                m.HitPoints = c.HitPoints;
                _seams.TellMember(who, 0);
                break;
            case RaisesAbility:
                if (value is < 0 or >= PartyMember.AbilityCount)
                {
                    value = _random.Next(PartyMember.AbilityCount);
                }
                _seams.Sound(BlessingSound);
                _seams.Line(EventLine.BlessingAbility, who, value);
                m.Abilities[value]++;
                NpcMachine.Mirror(c, value) = m.Abilities[value];
                _seams.TellMember(who, 1);
                break;
            case GivesTrait:
                _seams.Sound(BlessingSound);
                _seams.Line(EventLine.BlessingTrait, who, value);
                _seams.GiveTrait(who, value);
                _seams.TellMember(who, 1);
                break;
        }
        if (m.QuestFlags[flag] == 0)
        {
            m.QuestFlags[flag] = 1;
            if (_w.MultiPlayer && _w.Controller)
            {
                _seams.TellQuestFlag(who, flag);
            }
        }
    }

    // orig: ExecuteEventCode_ (events.c); DAMAGEPC amount, poison: 4/3 of the amount less a draw below its half, then the poison
    // C: only "no one" (-1) is left out: any creature slot is hurt; the damage's lines are written when it hurt
    private void DamageMember(Step s)
    {
        var amount = s.Next();
        var poison = s.Next();
        if (s.Who == EventMachine.World)
        {
            return;
        }
        var damage = unchecked(amount * 4) / 3 - _random.Next(amount / 2);
        var hurt = _seams.Hurt(s.Who, damage, DamageSound, DamageKind);
        if (hurt.Hurt)
        {
            _seams.Line(EventLine.Damage, s.Who, damage);
            if (hurt.MadeLine)
            {
                _seams.Line(EventLine.CalleeLine, s.Who, damage);
            }
        }
        if (poison != 0 && _w.Creatures[s.Who].DeathState == 0 && _seams.Poison(s.Who, poison, PoisonUnit))
        {
            _seams.Line(EventLine.PoisonLine, s.Who, poison);
        }
    }

    // orig: ExecuteEventCode_ (events.c); IFHASITEM item: jumps when the member carries one
    private void IfHasItem(Step s)
    {
        var item = s.Next();
        s.JumpIf(InPartyOrJustPast(s.Who) && _w.Seams.MemberHasItem(s.Who, item) != -1);
    }

    // orig: ExecuteEventCode_ (events.c); IFEQUIPPED item: jumps when the member wears one
    private void IfEquipped(Step s)
    {
        var item = s.Next();
        s.JumpIf(InPartyOrJustPast(s.Who) && _seams.MemberWears(s.Who, item) != -1);
    }

    // orig: ExecuteEventCode_ (events.c); IFUSINGITEM item: jumps when the member is using an item of the kind
    private void IfUsingItem(Step s)
    {
        var item = s.Next();
        s.JumpIf(InParty(s.Who) && UsedSlot(s.Who, item) != -1);
    }

    // orig: ExecuteEventCode_ (events.c); the used item, when of the kind, goes
    private void UsedItemGone(Step s)
    {
        var item = s.Next();
        if (InPartyOrJustPast(s.Who) && UsedSlot(s.Who, item) is var slot and not -1)
        {
            _seams.RemoveItem(s.Who, slot);
        }
    }

    // orig: ExecuteEventCode_ (events.c); the used item, when of the kind, loses a charge; it goes when it has none left or had none
    private void UsedItemCharge(Step s)
    {
        var item = s.Next();
        if (!InParty(s.Who) || UsedSlot(s.Who, item) is not (var slot and not -1))
        {
            return;
        }
        var used = Member(s.Who).Items[slot];
        if (used.Charges > 0 && --used.Charges > 0)
        {
            return;
        }
        _seams.RemoveItem(s.Who, slot);
    }

    // orig: ExecuteEventCode_ (events.c); ITEMTOITEM from, to: the used item, when of the kind, becomes another
    private void ItemToItem(Step s)
    {
        var from = s.Next();
        var to = s.Next();
        if (InPartyOrJustPast(s.Who) && UsedSlot(s.Who, from) is var slot and not -1)
        {
            _seams.ChangeItem(s.Who, slot, to);
        }
    }

    // orig: ExecuteEventCode_ (events.c); SETQFLAGIF flag, is, becomes: the member's quest flag changes when it has the value
    private void SetQuestFlagIf(Step s)
    {
        var flag = s.Next();
        var isNow = s.Next();
        var becomes = s.Next();
        if (!InPartyOrJustPast(s.Who))
        {
            return;
        }
        var m = Member(s.Who);
        if (m.QuestFlags[flag] != isNow)
        {
            return;
        }
        m.QuestFlags[flag] = unchecked((byte)becomes);
        if (_w.MultiPlayer && _w.Controller)
        {
            _seams.TellQuestFlag(s.Who, flag);
        }
    }

    // orig: ExecuteEventCode_ (events.c); MAGICPOOL n: the member stands in pool n (InPool_)
    private void MagicPool(Step s)
    {
        var pool = s.Next();
        if (s.Who != EventMachine.World)
        {
            _hazards.InPool(pool, s.Who);
        }
    }

    // orig: ExecuteEventCode_ (events.c); MAGICFIRE n: the member stands in fire n (InFire_)
    private void MagicFire(Step s)
    {
        var fire = s.Next();
        if (s.Who != EventMachine.World)
        {
            _hazards.InFire(fire, s.Who);
        }
    }

    // ---- creatures ----

    // orig: ExecuteEventCode_ (events.c); GENMONSTER group, x, y, z, bsp, a, b: an encounter at a place, for a member of the party
    private void GenerateMonsters(Step s)
    {
        var group = s.Next();
        var at = s.NextPlace();
        at = InBsp(at, s.Next(), "DEEP6: GENMONSTER BSP IS NULL");
        var a = s.Next();
        var b = s.Next();
        var target = _w.Seams.FindATarget(_w.Steered);
        _seams.TrackTheMonsters(_seams.GenerateEncounter(target, at, group, a, b));
    }

    // orig: ExecuteEventCode_ (events.c); SPAWNMONSTER type, x, y, z, bsp, turn, a, b: one creature at a place, for the one the
    // routine runs for, or for a member of the party when it runs for the world
    private void SpawnMonster(Step s)
    {
        var type = s.Next();
        var at = s.NextPlace();
        at = InBsp(at, s.Next(), "DEEP6: GENMONSTER BSP IS NULL");
        var angles = new Vec3(0f, s.Next(), 0f);
        float a = s.Next();
        var b = s.Next();
        var target = s.Who == EventMachine.World ? _w.Seams.FindATarget(_w.Steered) : s.Who;
        _seams.SpawnMonster(target, at, angles, type, a, b);
    }

    // orig: ExecuteEventCode_ (events.c); IFMONALIVE type: jumps when a creature of the kind (+0xA) beyond the party is in play, not
    // dead (death state below 3) and not marked uncounted (+0xC bit 2)
    private void IfMonsterAlive(Step s)
    {
        var type = s.Next();
        var found = false;
        for (var slot = FirstCreature; slot < _w.Creatures.Count && !found; slot++)
        {
            var c = _w.Creatures[slot];
            found = c.InUse != 0 && c.Kind == type && c.DeathState < DeathStates.Dead && (c.AiFlags & CreatureFlags.Gone) == 0;
        }
        s.JumpIf(found);
    }

    // orig: ExecuteEventCode_ (events.c) (MOVETONAV) and (its second form); bsp, nav, speed: a step towards a nav point
    // C: the first form takes a terrain nav point by its index when the BSP is -1, and turns the creature; the second does neither
    private void MoveToNav(Step s, bool terrainToo, bool turn)
    {
        var bsp = s.Next();
        var nav = s.Next();
        float speed = s.Next();
        if (bsp != -1)
        {
            nav = _w.Seams.NavPointIndex(bsp, nav);
            if (nav <= 0)
            {
                return;
            }
        }
        else if (!terrainToo)
        {
            return;
        }
        _moves.MoveToNavPoint(s.Who, _seams.NavPointPlace(bsp, nav), speed, turn);
    }

    // orig: ExecuteEventCode_ (events.c); ROTATETONAV bsp, nav: the creature turns to a BSP's nav point
    private void RotateToNav(Step s)
    {
        var bsp = s.Next();
        var nav = s.Next();
        if (bsp == -1)
        {
            return;
        }
        nav = _w.Seams.NavPointIndex(bsp, nav);
        if (nav > 0)
        {
            _moves.RotateToNavPoint(s.Who, _seams.NavPointPlace(bsp, nav));
        }
    }

    // orig: ExecuteEventCode_ (events.c); TELEPORT x, y, z, bsp: the one the routine runs for goes to a place of the BSP it is in
    private void Teleport(Step s)
    {
        var at = s.NextPlace();
        var bsp = s.Next();
        _moves.Teleport(s.Who, bsp, InBsp(at, bsp, "DEEP6: TELEPORT BSP IS NULL"));
    }

    // orig: ExecuteEventCode_ (events.c); TELEPORTOBJ x, y, z, bsp, object: the creature an object id names goes there
    private void TeleportObject(Step s)
    {
        var at = s.NextPlace();
        var bsp = s.Next();
        at = InBsp(at, bsp, "DEEP6: TELEPORT BSP IS NULL");
        _moves.Teleport(Slot(s.Next()), bsp, at);
    }

    // orig: ExecuteEventCode_ (events.c); LADDER a, b, c, d
    // orig: LadderClimb_
    // the member takes hold of one of up to four ladder objects (see LadderClimb_)
    private void Ladder(Step s)
    {
        int[] ladders = [Slot(s.Next()), Slot(s.Next()), Slot(s.Next()), Slot(s.Next())];
        _effects.LadderClimb(s.Who, ladders);
    }

    // orig: ExecuteEventCode_ (events.c); IFOBJINBOUND object, area: jumps when the creature an object id names is in play and in the box
    private void IfObjectInBound(Step s)
    {
        var c = _w.Creatures[Slot(s.Next())];
        var area = s.Next();
        s.JumpIf(c.InUse != 0 && _w.BoundAreas[area].Contains(c.Position));
    }

    // ---- effects, sound, messages ----

    // orig: ExecuteEventCode_ (events.c); EFXATOBJ effect, sound, spell, object, lift: from an object's place to the place lift above it
    private void EffectAtObject(Step s)
    {
        var effect = s.Next();
        var sound = s.Next();
        var spell = s.Next();
        var o = ObjectOrFault(Slot(s.Next()));
        var lift = s.Next();
        _effects.Spell(effect, sound, spell, o.Position, EventEffects.Nobody, Lifted(o, lift), true);
    }

    // orig: ExecuteEventCode_ (events.c) (opcodes 0x36 and 0x4B); EFX effect, sound, spell, object, lift, x, y, z, bsp: from a place to
    // the place lift above an object; the effect's flag is set for opcode 0x36 only
    private void EffectFromPlace(Step s)
    {
        var effect = s.Next();
        var sound = s.Next();
        var spell = s.Next();
        var o = ObjectOrFault(Slot(s.Next()));
        var lift = s.Next();
        var from = s.NextPlace();
        from = InBsp(from, s.Next(), "DEEP6: SETOBJECT BSP IS NULL");
        _effects.Spell(effect, sound, spell, from, EventEffects.Nobody, Lifted(o, lift), s.Op == 0x36);
    }

    // orig: ExecuteEventCode_ (events.c); EFXATPC effect, sound, spell, object, lift: from the place lift above an object to the living
    // creature the routine runs for
    // BUG: the goal handed to EventSpell_ is the creature's own position, which EventSpell_ raises by three quarters of the creature's height: every run lifts it
    private void EffectAtMember(Step s)
    {
        var effect = s.Next();
        var sound = s.Next();
        var spell = s.Next();
        var slot = Slot(s.Next());
        var lift = s.Next();
        if (s.Who < 0)
        {
            return;
        }
        var c = _w.Creatures[s.Who];
        if (c.InUse == 0 || c.DeathState != 0)
        {
            return;
        }
        EffectAtCreature(effect, sound, spell, Lifted(ObjectOrFault(slot), lift), s.Who);
    }

    // orig: ExecuteEventCode_ (events.c); EFX2 effect, sound, spell, x1, y1, z1, x2, y2, z2, bsp: between two places of a BSP; the
    // flag is set when there is no spell (-1)
    private void EffectBetween(Step s)
    {
        var effect = s.Next();
        var sound = s.Next();
        var spell = s.Next();
        var from = s.NextPlace();
        var to = s.NextPlace();
        var bsp = s.Next();
        from = InBsp(from, bsp, "DEEP6: SETOBJECT BSP IS NULL");
        to = InBsp(to, bsp, "DEEP6: SETOBJECT BSP IS NULL");
        _effects.Spell(effect, sound, spell, from, EventEffects.Nobody, to, spell == -1);
    }

    // an object's place raised by an integer (fild, fadd the float, fstp dword)
    private static Vec3 Lifted(WorldObject o, int lift) => o.Position with { Y = (float)((double)lift + o.Position.Y) };

    // orig: ExecuteEventCode_ (events.c); PLAYSFX n
    private void PlaySound(Step s) => _seams.Sound(s.Next());

    // orig: ExecuteEventCode_ (events.c); TEXTMSG n, colour: for the member's player, or everyone when the routine runs for no member
    private void TextMessage(Step s)
    {
        var message = s.Next();
        var colour = s.Next();
        _seams.TextMessage(InParty(s.Who) ? Member(s.Who).Player : 0, message, colour);
    }

    // orig: ExecuteEventCode_ (events.c); SHOWTEXT n: text n in the message window (0: none)
    private void ShowText(Step s)
    {
        var message = s.Next();
        if (message != 0)
        {
            _seams.ShowText(message);
        }
    }

    // ---- the level's objects ----

    // orig: ExecuteEventCode_ (events.c); TWIDDLEPROP object, a, b
    private void TwiddleProp(Step s)
    {
        var slot = Slot(s.Next());
        var a = s.Next();
        _seams.TwiddleProp(slot, a, s.Next());
    }

    // orig: ExecuteEventCode_ (events.c)
    // ANIMOBJ object, sequence: the object plays a sequence; prop 47 also sounds, when its type has a sound
    private void AnimateObject(Step s)
    {
        var slot = Slot(s.Next());
        var sequence = s.Next();
        if (Object(slot) is not { } o)
        {
            return;
        }
        _w.Seams.AnimateSwitchProp(slot, sequence);
        if (_objects.Data[slot] == ChimeProp && _seams.PropSound(ChimeProp) is var sound and > 0)
        {
            _seams.SoundAt(sound, PropSoundKind, slot, new Vec3(0f, o.ModelLift, ChimeReach));
        }
    }

    // orig: ExecuteEventCode_ (events.c); HIDEPOLYS object, group, hide: a polygon group, at most the model's count and at most 4
    private void HidePolygons(Step s)
    {
        var slot = Slot(s.Next());
        var group = s.Next();
        var hide = s.Next();
        if (Object(slot) is null)
        {
            return;
        }
        var most = _seams.PolygonGroups(slot);
        if (most < group)
        {
            group = most;
        }
        if (group > MostPolygonGroups)
        {
            group = MostPolygonGroups;
        }
        _w.Seams.HidePolygons(slot, unchecked((byte)group), unchecked((byte)hide));
        _seams.TellPolygons(slot, group, hide);
    }

    // orig: ExecuteEventCode_ (events.c); SWAPOBJPOS a, b: two objects change places
    private void SwapObjects(Step s)
    {
        var a = Slot(s.Next());
        var b = Slot(s.Next());
        if (Object(a) is not { } first || Object(b) is not { } second)
        {
            return;
        }
        var was = first.Position;
        _seams.ObjectLeavesGrid(a);
        _seams.ObjectLeavesGrid(b);
        first.Position = second.Position with { X = X87.LoadStore(second.Position.X) };
        second.Position = was;
        _seams.PlaceCollisionBase(a);
        _seams.PlaceCollisionBase(b);
        _seams.RegisterOnTerrain(a);
        _seams.ObjectEntersGrid(a);
        _seams.RegisterOnTerrain(b);
        _seams.ObjectEntersGrid(b);
        if (_w.MultiPlayer && _w.Controller)
        {
            _seams.TellMoved([a, b]);
        }
    }

    // orig: ExecuteEventCode_ (events.c); MOVEPROP object, x, y, z, bsp: an object is put at a place
    private void MoveProp(Step s)
    {
        var slot = Slot(s.Next());
        var at = s.NextPlace();
        at = InBsp(at, s.Next(), "DEEP6: MOVEPROP BSP IS NULL");
        if (Object(slot) is not { } o)
        {
            return;
        }
        _seams.ObjectLeavesGrid(slot);
        o.Position = at;
        _seams.PlaceCollisionBase(slot);
        _seams.RegisterOnTerrain(slot);
        _seams.ObjectEntersGrid(slot);
        if (_w.MultiPlayer && _w.Controller)
        {
            _seams.TellMoved([slot]);
        }
    }

    // orig: ExecuteEventCode_ (events.c); PROPWALK object, x, y, z, bsp, speed: a prop is set walking to a place (SetPropMove_)
    private void PropWalk(Step s)
    {
        var slot = Slot(s.Next());
        var at = s.NextPlace();
        at = InBsp(at, s.Next(), "DEEP6: PROPWALK BSP IS NULL");
        _effects.SetPropMove(slot, s.Next(), at);
    }

    // orig: ExecuteEventCode_ (events.c); SETNAVFLAG nav, bsp, on: a BSP nav point is blocked or opened
    private void SetNavFlag(Step s)
    {
        var nav = s.Next();
        var bsp = s.Next();
        var on = s.Next();
        if (nav > 0)
        {
            nav = _w.Seams.NavPointIndex(bsp, nav);
        }
        if (nav > 0)
        {
            _w.Seams.MarkNavPoint(bsp, nav, on != 0);
        }
    }

    // ---- states and switches ----

    // orig: ExecuteEventCode_ (events.c); COMBO4 s1, s2, s3, s4, code, state, value: four states read as the digits of a number; when
    // it is the code, a state is set
    private void Combination(Step s)
    {
        var number = _w.States[s.Next()] * 1000;
        number += _w.States[s.Next()] * 100;
        number += _w.States[s.Next()] * 10;
        number += _w.States[s.Next()];
        var code = s.Next();
        var state = s.Next();
        var value = s.Next();
        if (number == code)
        {
            _w.States[state] = unchecked((byte)value);
        }
    }

    // orig: ExecuteEventCode_ (events.c); SWITCHFROMSTATE switch, state: the switch and its ring take a state's truth
    private void SwitchFromState(Step s)
    {
        var sw = s.Next();
        s.Machine.HitLinkSwitch(-1, sw, _w.States[s.Next()] != 0 ? 1 : 0);
    }

    // orig: ExecuteEventCode_ (events.c); STATEFROMSWITCH state, switch: a state takes the switch's
    private void StateFromSwitch(Step s)
    {
        var state = s.Next();
        _w.States[state] = _w.Switches[s.Next()].On;
    }

    // orig: ExecuteEventCode_ (events.c); IFSWITCHON switch
    private void IfSwitchOn(Step s) => s.JumpIf(_w.Switches[s.Next()].On != 0);

    // ---- the game ----

    // orig: ExecuteEventCode_ (events.c); SETWEATHER n
    private void SetWeather(Step s) => _state.Weather.Kind = s.Next();

    // orig: ExecuteEventCode_ (events.c); LOADSEGMENT segment, bsp, switch, status, bounds: the five words the segment loader reads
    private void LoadSegment(Step s)
    {
        var segment = s.Next();
        var bsp = s.Next();
        var sw = s.Next();
        var status = s.Next();
        _state.Segment = new SegmentRequest(segment, bsp, sw, status, s.Next());
    }

    // orig: ExecuteEventCode_ (events.c); ENTERTOWN town: towns 0 to 2 only
    private void EnterTown(Step s)
    {
        var town = s.Next();
        if (town is >= 0 and < Towns)
        {
            _state.RequestTown(town, _w.MultiPlayer && InParty(s.Who) ? Member(s.Who).Player : 0);
        }
    }

    // orig: ExecuteEventCode_ (events.c); ENDGAME movie: the last town, with the ending's movie 1 to 3 (outside 0 to 2: the first)
    private void EndGame(Step s)
    {
        var movie = s.Next();
        _state.TownNumber = EndingTown;
        _state.GameState = EventDeedState.LeaveLevelState;
        _state.EndingMovie = (movie is >= 0 and < Towns ? movie : 0) + 1;
    }
}
