using WW.Core.Encounters;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// Connects event instructions to the walk's items, combat, movement, encounters, effects and sounds. The remaining stand-ins cover teleport space checks,
/// item conversion, pushed objects and mounts, prop presentation, drawing matrices, message formatting and multiplayer notifications.
/// </summary>
// new: the composition of IEventDeedSeams over the walk
// orig: ExecuteEventCode_ (events.c) and its callees; where the walk answers them
public sealed class WalkEventDeedSeams : IEventDeedSeams
{
    private const int NoAttacker = -1;

    private readonly WalkLevel _level;
    private readonly NavTables _nav;
    private readonly ObjectWorld _world;
    private readonly CreatureTable _table;
    private readonly Party _party;
    private readonly TerrainRegistry _registry;
    private readonly WorldMover _mover;
    private readonly CreatureTurning _turning;
    private readonly WalkWorld _walk;
    private readonly Func<PhysicsFrame> _physics;
    private readonly WalkObjectSpaceSeams _space;

    /// <summary>The answers over the walk's level, nav tables, objects, creatures, party and terrain registry; the rest is read from the started walk.</summary>
    public WalkEventDeedSeams(WalkLevel level, NavTables nav, ObjectWorld world, CreatureTable table, Party party, TerrainRegistry registry, WorldMover mover,
        CreatureTurning turning, WalkWorld walk, Func<PhysicsFrame> physics, WorldSounds sounds)
    {
        _level = level;
        _space = new WalkObjectSpaceSeams(level, WalkObjectSpaceSeams.InPlay);
        Sounds = sounds;
        _nav = nav;
        _world = world;
        _table = table;
        _party = party;
        _registry = registry;
        _mover = mover;
        _turning = turning;
        _walk = walk;
        _physics = physics;
    }

    /// <summary>The event state the instructions run over (the walk's <see cref="WalkEvents.World"/>), for the frame's facts a turn reads.</summary>
    public EventWorld? Events { get; set; }

    // ---- places ----

    /// <inheritdoc/>
    // orig: _bspListBSP (terrain.c); the walk's level (BspArea.Offset)
    public Vec3 BspOrigin(int bsp) => _level.Area(bsp).Offset;

    /// <inheritdoc/>
    public ILevelAreas Areas => _level;

    /// <inheritdoc/>
    // orig: _TnavPnt (scenload.c) and BSPFILE +0x7C94; STAND-IN(-): return the origin beyond either nav table (WalkNavigation).
    public Vec3 NavPointPlace(int bsp, int index)
    {
        var table = bsp == -1 ? _nav.Terrain : _nav.Areas.GetValueOrDefault(bsp);
        return table is not null && index >= 0 && index < table.Count ? table.Nodes[index].Position : default;
    }

    /// <inheritdoc/>
    public IGround Ground => _mover;

    /// <inheritdoc/>
    // orig: ObjectSpaceOK_ (genenc.c); C# (ObjectSpace.IsFree), the drawn heights in play (WalkObjectSpaceSeams.InPlay)
    public bool ObjectSpaceOk(Vec3 at, float radius, int bsp) => ObjectSpace.IsFree(at, radius, bsp, _world.Grid, _table, _space);

    // ---- items and the party ----

    /// <inheritdoc/>
    // orig: PutItemInTheWorld_ (treasure.c); C# (WorldItems.Put, no instance)
    public int PutItem(int kind, Vec3 at, float lift, int radius, int mode) => _walk.Items.World.Put(kind, at, lift, radius, mode, null);

    /// <inheritdoc/>
    // orig: PCHaveEquipped_ (townsmit.c); C# (Inventory.FindWorn)
    public int MemberWears(int member, int kind) => _party[member] is { } m ? WW.Core.Items.Inventory.FindWorn(m, kind) : -1;

    /// <inheritdoc/>
    // orig: NetMsg_ZEROINVITEM_ (network.c); single play: ProcMsgZEROINVITEM_, C# (Inventory.Remove)
    public void RemoveItem(int member, int slot) => _walk.Inventory.Inventory.Remove(member, slot);

    /// <inheritdoc/>
    /// <remarks>The item stays where it lies, made whole as the new kind with one charge; a readied item is readied again.</remarks>
    // orig: NetMsg_I2ITEM_, ProcMsgI2ITEM_ (network.c); C# (ItemChanges.Change); ExecuteEventCode_ passes 1 charge
    public void ChangeItem(int member, int slot, int kind)
    {
        if (_party[member] is { } m && slot != -1)
        {
            // a session: the member's owner's machine takes the message and readies the item again (ProcMsgI2ITEM_ there)
            _walk.AtOwner(member, () => _walk.ItemChanges.Change(member, slot, m.Items[slot].Id, kind, ChargesGiven));
        }
    }

    private const int ChargesGiven = 1;

    /// <inheritdoc/>
    public ITraitQueries Traits => _walk.Deeds.Sheet;

    /// <inheritdoc/>
    // orig: GivePCTrait_ (pcskill.c); C# (PartyTraits.Give)
    public void GiveTrait(int member, int trait)
    {
        if (_party[member] is { } m)
        {
            PartyTraits.Give(m, trait);
        }
    }

    // ---- the fight ----

    /// <inheritdoc/>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt and its MadeLine); its return value is the amount asked, the victim hurt when not 0
    public EventHurt Hurt(int victim, int amount, int sound, int kind)
    {
        var damage = _walk.Fight.Damage;
        var hurt = damage.Hurt(victim, amount, NoAttacker, sound, kind) != 0;
        return new EventHurt(hurt, damage.MadeLine);
    }

    /// <inheritdoc/>
    // orig: PoisonMonster_ (combat.c); C# (SpecialAttacks.Poison), the victim as its own poisoner, as the original passes it
    public bool Poison(int victim, int power, int unit) => _walk.Fight.Specials.Poison(victim, victim, power, unit);

    /// <inheritdoc/>
    // orig: CureMonster_ (combat.c); C# (SpellEffects.Cure)
    public void Cure(int creature, int cure) => Helpers.Cure(creature, cure);

    /// <inheritdoc/>
    // orig: ManaFood_ (combat.c); C# (SpellEffects.ManaFood), amount 0: all of it
    public void RestoreMana(int creature) => Helpers.ManaFood(creature, 0);

    /// <summary>The walk's spells' effects (the obelisks' beams start there).</summary>
    internal WalkEffects WalkEffects => _walk.Effects;

    private SpellEffects Helpers => _walk.Deeds.Effects;

    /// <inheritdoc/>
    // orig: DiceRoll_ (deep6.c); C# (Damage.Roll)
    public int DiceRoll(int a, int b, int c) => _walk.Fight.Damage.Roll(new Dice(a, b, c));

    /// <inheritdoc/>
    public IItemSpellIndex ItemSpells => _walk.Deeds.Spells;

    /// <inheritdoc/>
    /// <remarks>The encounter at the place (preset), of the group's type, as RandomEncounters makes it.</remarks>
    // orig: GenerateEncounter_ (genenc.c); C# (RandomEncounters.Generate); it returns nothing (eax as it was: 0 here)
    public int GenerateEncounter(int target, Vec3 at, int group, int a, int b)
    {
        _walk.Encounters.Generate(target, ref at, preset: true, group, a, b, _walk.EncounterFacts());
        return 0;
    }

    /// <inheritdoc/>
    // orig: TrackTheMonsters_ (genenc.c); C# (RandomEncounters.Track)
    public void TrackTheMonsters(int encounter) => _walk.Encounters.Track();

    /// <inheritdoc/>
    // orig: SpawnMonster_ (genenc.c); C# (RandomEncounters.Spawn)
    public void SpawnMonster(int target, Vec3 at, Vec3 angles, int type, float a, int b)
    {
        _walk.Encounters.Spawn(target, at, angles, type, a, b);
    }

    // ---- creatures that are moved ----

    /// <inheritdoc/>
    // orig: MonsterRotate_ (monster.c); C# (CreatureTurning.Rotate) with the event state's frame facts
    public void Rotate(int creature, int heading)
    {
        var w = Events ?? throw new InvalidOperationException("the event state is not bound");
        _turning.Rotate(creature, heading, w.FrameMs, w.UpdateRate, w.Steered);
    }

    /// <inheritdoc/>
    // orig: world_move_ (wcoll.c); C# (WorldMover.Move) with the frame's physics; the creature's place is its record's during the move
    public void WorldMove(int creature, Vec3 from, float reach, byte mode) =>
        _mover.Move(new MoveRequest { Object = _world.CreatureObjects[creature], OldPosition = from, Radius = reach, Mode = mode }, _physics());

    /// <inheritdoc/>
    /// <remarks>Single play tells nobody (NetMsg_PUSHPACK_).</remarks>
    // orig: CheckPushyExtObjects_ (objext.c); C# (WalkObjectExtensions.Pushed) over the mover's push list
    public void AfterPush(bool tell) => Extensions?.Pushed(_mover.PushList);

    /// <summary>The objects bound to boxes (set by the world); null: a pushed prop carries nothing.</summary>
    public WalkObjectExtensions? Extensions { get; set; }

    /// <inheritdoc/>
    // orig: MoveToNavPoint_ (events.c); its store of 1 in the mount record's byte +4 (+ 18 * mount) before SetMonsterMount_
    public void MarkMount(int mount) => _walk.Mounts.Records[mount].FollowTurns = 1;

    /// <inheritdoc/>
    // C: the creature-move step of the events (events.c) asks for the cart's sound: MovementSounds.Cart
    public void CartSound(int creature, int sound) => _walk.MoveSound.Cart(creature, sound);

    // ---- the level's objects ----

    /// <inheritdoc/>
    public int PolygonGroups(int objectSlot) => _world.TerrainObjects.GetValueOrDefault(objectSlot)?.PolygonGroups.Length ?? 0;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_XPOLYS_): no network.</remarks>
    public void TellPolygons(int objectSlot, int group, int hide)
    {
    }

    /// <inheritdoc/>
    // orig: RemOList_ (olist.c); C# (ObjectGrid.Remove) at the object's place
    public void ObjectLeavesGrid(int objectSlot)
    {
        if (_world.TerrainObjects.GetValueOrDefault(objectSlot) is { } o)
        {
            _world.Grid.Remove(o, o.Position);
        }
    }

    /// <inheritdoc/>
    // orig: AddOList_ (olist.c); C# (ObjectGrid.Add) at the object's place
    public void ObjectEntersGrid(int objectSlot)
    {
        if (_world.TerrainObjects.GetValueOrDefault(objectSlot) is { } o)
        {
            _world.Grid.Add(o, o.Position);
        }
    }

    /// <inheritdoc/>
    // orig: GraphObj_CalcCollBase_ (graphobj.c); C# (WorldObject.SetCollisionBase)
    public void PlaceCollisionBase(int objectSlot) => _world.TerrainObjects.GetValueOrDefault(objectSlot)?.SetCollisionBase(_world.TerrainObjects[objectSlot].Position);

    /// <inheritdoc/>
    // orig: Terrain_MoveObject_ (terrain.c); C# (TerrainRegistry.Move)
    public void RegisterOnTerrain(int objectSlot)
    {
        if (_world.TerrainObjects.GetValueOrDefault(objectSlot) is { } o)
        {
            _registry.Move(o, o.Position);
        }
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(GraphObj_UpdateMatrix_): drawing; the scene builds each object's matrix from its heading when it draws.</remarks>
    public void UpdateMatrix(int objectSlot)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PUSHPACK_): no network.</remarks>
    public void TellMoved(IReadOnlyList<int> objectSlots)
    {
    }

    /// <inheritdoc/>
    // orig: NetMsg_DELTERROBJ_ (network.c); single play: the object's removal (WalkItemObjects.Remove)
    public void RemoveObject(int objectSlot) => _walk.ItemObjects.Remove(objectSlot);

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_OBJTWID_): the twiddle (meaning UNCERTAIN) goes only to the props' fires (Twiddled).</remarks>
    public void TwiddleProp(int objectSlot, int a, int b)
    {
        Twiddled?.Invoke(objectSlot, a, b);
    }

    /// <summary>The props' fires a twiddle may switch (set once the effects are built).</summary>
    // orig: ProcMsgOBJTWID_ (network.c); its PropEFX_ActivateEmitter_ call, C# (WalkPropEmitters.Twiddle)
    public Action<int, int, int>? Twiddled { get; set; }

    /// <inheritdoc/>
    // orig: ExecuteEventCode_ (events.c): the sound word (+0x30) of the prop's record in the props' table (_Prop)
    // C: the level's props carry their records' fields; the first of the type has them
    public int PropSound(int prop) => _walk.PropKinds.Values.FirstOrDefault(p => p.Record == prop)?.Sound ?? 0;

    // ---- sound, effects, lines, the network ----

    /// <summary>The world's sounds (null: silent).</summary>
    public WorldSounds Sounds { get; }

    /// <inheritdoc/>
    // orig: NetMsg_SFX_ (network.c); no place (type 0)
    public void Sound(int sound) => Sounds.Play(sound);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the kind is the sound's type, who its object, at its offset or point
    public void SoundAt(int sound, int kind, int who, Vec3? at) => Sounds.Play(sound, (SoundPlace)kind, who, at ?? default);

    /// <inheritdoc/>
    // orig: NetMsg_EFX_ (network.c)
    // single play: ProcMsgEFX_'s C# (EffectMaking.Tell): owner -1 (its fifth argument), the target the creature, the facing a trail takes
    public void StartEffect(int effect, Vec3 from, Mat3 facing, Vec3 to, int who, int spellRow, int flag)
    {
        _walk.Effects.Making.Tell(effect, from, facing, to, NoAttacker, who, spellRow, (short)flag);
    }

    /// <inheritdoc/>
    // orig: ExecuteEventCode_, InPool_, InFire_ (events.c): sprintf_ of the game's string, CombatMessage_ (WalkMessages)
    public void Line(EventLine line, int member, int value)
    {
        if (_walk.Messages is { } messages)
        {
            messages.Send(messages.Say.Event(line, member, value));
        }
    }

    /// <inheritdoc/>
    // orig: CopyTextMsg_ (textmsg.c), CombatMessage_ (combat.c); the walk's dialog window, the message's text as a line
    public void ShowText(int message) => _walk.Messages?.TextLine(message);

    /// <inheritdoc/>
    // orig: NetMsg_TEXTMSG_ (network.c)
    // single play queues the message (WalkMessages.TextMessage); QueueDialogMsgText_ takes the number only: the colour is not read
    public void TextMessage(int player, int message, int colour)
    {
        if (!_walk.InSession)
        {
            _walk.Messages?.TextMessage(message);
        }
        else
        {
            foreach (var front in _walk.Fronts)
            {
                if (!front.LeftTheWorld && (player == 0 || player == front.Player))
                {
                    _walk.AtFront(front, () => _walk.Messages?.TextMessage(message));
                }
            }
        }
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PMAN_, NetMsg_PCDATA_): no network; the panels are drawn from the records each frame.</remarks>
    public void TellMember(int member, int what)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PCQFLAG_): no network.</remarks>
    public void TellQuestFlag(int member, int flag)
    {
    }
}
