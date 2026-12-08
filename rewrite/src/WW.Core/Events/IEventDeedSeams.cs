using WW.Core.Physics;

namespace WW.Core.Events;

/// <summary>Which line an event writes in the message window.</summary>
// orig: ExecuteEventCode_, InPool_, InFire_ (events.c); their sprintf_ formats (the pointers)
public enum EventLine
{
    /// <summary>A shrine raised or lowered the member's most hit points by the value (a gain or a loss; 0: the last line again).</summary>
    BlessingHitPoints,
    /// <summary>A shrine raised an ability (the ability's name).</summary>
    BlessingAbility,
    /// <summary>A shrine gave a trait (the trait's name).</summary>
    BlessingTrait,
    /// <summary>The event hurt the member by the value.</summary>
    Damage,
    /// <summary>The line the damage, the poison or the fire itself wrote (the callee's own buffer).</summary>
    CalleeLine,
    /// <summary>The line the poison wrote itself (PoisonMonster_'s buffer).</summary>
    PoisonLine,
    /// <summary>A healing pool restored the member.</summary>
    PoolRestores,
    /// <summary>A poisoned pool.</summary>
    PoolPoisons,
    /// <summary>Fire burns the member.</summary>
    FireBurns,
    /// <summary>A healing fire.</summary>
    FireHeals,
    /// <summary>Lava burns the member.</summary>
    LavaBurns,
    /// <summary>The member is protected from fire, said once until the flag is cleared.</summary>
    FireProtected,
}

/// <summary>What damage did: whether the victim was hurt, and whether the damage wrote a line of its own.</summary>
// orig: DamageMonster_ (combat.c); its return value and its line buffer's first byte
public readonly record struct EventHurt(bool Hurt, bool MadeLine);

/// <summary>
/// What the events' instructions and their own helpers (pools, fires, teleports, walks to nav points, ladders, effects) reach outside the event state: other
/// parts' rules (items, the fight, the creatures' moves), the objects, sound, lines and the network. A callee with C# of its own names it: the game's
/// composition binds the two.
/// </summary>
// new: the outside calls of ExecuteEventCode_'s 51 instructions and of the events.c functions they call
public interface IEventDeedSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    // ---- places ----

    /// <summary>Where a loaded BSP slot's origin lies in the world (BSPFILE +0x118EC).</summary>
    // orig: _bspListBSP (terrain.c); the vector Vec3_AddVec3_ adds to an instruction's place
    Vec3 BspOrigin(int bsp);

    /// <summary>Where a nav point lies: of a BSP slot's table (BSPFILE +0x7C94), or of the terrain's with <paramref name="bsp"/> -1 (<c>TnavPnt</c>).</summary>
    // orig: _TnavPnt (scenload.c); and BSPFILE +0x7C94: the 44-byte nav points' first three floats
    Vec3 NavPointPlace(int bsp, int index);

    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>Whether an object of a radius has room at a place, in a BSP slot's own space or (-1) on the terrain.</summary>
    // orig: ObjectSpaceOK_ (genenc.c) seam: not ported
    bool ObjectSpaceOk(Vec3 at, float radius, int bsp);

    // ---- items and the party ----

    /// <summary>Puts an item of a kind in the world near a place; its object slot, 0 none.</summary>
    // orig: PutItemInTheWorld_ (treasure.c); C# (WorldItems.Put, no instance)
    int PutItem(int kind, Vec3 at, float lift, int radius, int mode);

    /// <summary>The worn slot in which a member wears an item of a kind, -1 none.</summary>
    // orig: PCHaveEquipped_ (townsmit.c); C# (Inventory.FindWorn)
    int MemberWears(int member, int kind);

    /// <summary>A member's item in a slot goes.</summary>
    // orig: NetMsg_ZEROINVITEM_ (network.c); single player: ProcMsgZEROINVITEM_, C# (Inventory)
    void RemoveItem(int member, int slot);

    /// <summary>A member's item in a slot becomes an item of another kind.</summary>
    // orig: NetMsg_I2ITEM_ (network.c) seam (called with a count of 1)
    void ChangeItem(int member, int slot, int kind);

    /// <summary>The character sheet's trait tests (<c>HasTrait_</c>, <c>OKHasTrait_</c>).</summary>
    // new: the one service in place of the per-caller HasTrait_ and OKHasTrait_ seams
    Characters.ITraitQueries Traits { get; }

    /// <summary>A member gains a trait.</summary>
    // orig: GivePCTrait_ (pcskill.c); C# (Training)
    void GiveTrait(int member, int trait);

    // ---- the fight ----

    /// <summary>A creature takes damage from nobody, with the hit's sound and its kind.</summary>
    // orig: DamageMonster_ (combat.c); C# (Damage.Hurt and its MadeLine)
    EventHurt Hurt(int victim, int amount, int sound, int kind);

    /// <summary>A creature is poisoned (by itself, as the original passes it); true when the poison wrote its line.</summary>
    // orig: PoisonMonster_ (combat.c); C# (SpecialAttacks.Poison)
    bool Poison(int victim, int power, int unit);

    /// <summary>One of a creature's afflictions is cured (1 to 9).</summary>
    // orig: CureMonster_ (combat.c); C# (SpellEffects.Cure)
    void Cure(int creature, int cure);

    /// <summary>A creature's mana is restored (the amount 0: all of it).</summary>
    // orig: ManaFood_ (combat.c); C# (SpellEffects.ManaFood)
    void RestoreMana(int creature);

    /// <summary>A roll of dice: count, sides and bonus as the original's three stack words.</summary>
    // orig: DiceRoll_ (deep6.c); C# (Damage.Roll)
    int DiceRoll(int a, int b, int c);

    /// <summary>The spell table's row of an item's spell (<c>ItemSpell_</c>).</summary>
    // new: the one service in place of the per-caller ItemSpell_ seam
    Items.IItemSpellIndex ItemSpells { get; }

    /// <summary>An encounter group appears at a place, heading for a target; what the maker answers.</summary>
    // orig: GenerateEncounter_ (genenc.c) seam: not ported (eax target, edx place, ebx 1, ecx group, two stack words)
    int GenerateEncounter(int target, Vec3 at, int group, int a, int b);

    /// <summary>The new encounter's creatures start tracking.</summary>
    // orig: TrackTheMonsters_ (genenc.c) seam: not ported (eax: GenerateEncounter_'s answer)
    void TrackTheMonsters(int encounter);

    /// <summary>One creature of a type appears at a place, turned, heading for a target.</summary>
    // orig: SpawnMonster_ (genenc.c) seam: not ported (eax target, edx place, ebx angles, ecx type, a float and a word on the stack)
    void SpawnMonster(int target, Vec3 at, Vec3 angles, int type, float a, int b);

    // ---- creatures that are moved ----

    /// <summary>Turns a creature towards a heading at once.</summary>
    // orig: MonsterRotate_ (monster.c); C# (CreatureTurning)
    void Rotate(int creature, int heading);

    /// <summary>The move: the creature's object goes from where it was to the creature's place, walking, with a step-up reach.</summary>
    // orig: world_move_ (wcoll.c); C# (WorldMover.Move); the request: old place, the object, 768.0, mode 1
    void WorldMove(int creature, Vec3 from, float reach, byte mode);

    /// <summary>After a move: the pushed objects are told to the network (a controlling machine in a network game only) and their outside effects run.</summary>
    // orig: NetMsg_PUSHPACK_ (network.c), CheckPushyExtObjects_ (objext.c) seams; both on g_pushlist
    void AfterPush(bool tell);

    /// <summary>A mount is marked as moved by its rider.</summary>
    // orig: MoveToNavPoint_ (events.c); its store before SetMonsterMount_: the byte + 18 * mount
    void MarkMount(int mount);

    /// <summary>A cart's rolling sound starts for a creature (<c>gCartMON</c>, <c>gNewCartSFX</c> 0x2BA).</summary>
    // orig: _gCartMON, _gNewCartSFX (monster.c)
    void CartSound(int creature, int sound);

    // ---- the level's objects ----

    /// <summary>How many polygon groups an object's model has (the byte at +0x88 of the model's first part, model +0x68C).</summary>
    // orig: ExecuteEventCode_ (events.c): HIDEPOLYS' limit
    int PolygonGroups(int objectSlot);

    /// <summary>The network is told a group of an object's polygons is hidden or shown.</summary>
    // orig: NetMsg_XPOLYS_ (network.c) seam
    void TellPolygons(int objectSlot, int group, int hide);

    /// <summary>An object leaves the object grid at its place.</summary>
    // orig: RemOList_ (olist.c); C# (ObjectGrid.Remove)
    void ObjectLeavesGrid(int objectSlot);

    /// <summary>An object enters the object grid at its place.</summary>
    // orig: AddOList_ (olist.c); C# (ObjectGrid.Add)
    void ObjectEntersGrid(int objectSlot);

    /// <summary>An object's collision base is put at its place.</summary>
    // orig: GraphObj_CalcCollBase_ (graphobj.c); C# (WorldObject.SetCollisionBase)
    void PlaceCollisionBase(int objectSlot);

    /// <summary>An object is registered on the terrain tile or in the leaf of its place.</summary>
    // orig: Terrain_MoveObject_ (terrain.c); C# (TerrainRegistry)
    void RegisterOnTerrain(int objectSlot);

    /// <summary>An object's drawing matrix follows its angles.</summary>
    // orig: GraphObj_UpdateMatrix_ (graphobj.c) seam: drawing
    void UpdateMatrix(int objectSlot);

    /// <summary>The network is told that objects were moved: the push list holds them, in order.</summary>
    // orig: NetMsg_PUSHPACK_ (network.c) seam; g_pushlist and the objects' links (+0x8C)
    void TellMoved(IReadOnlyList<int> objectSlots);

    /// <summary>A terrain object is removed.</summary>
    // orig: NetMsg_DELTERROBJ_ (network.c) seam
    void RemoveObject(int objectSlot);

    /// <summary>A prop is twiddled (meaning UNCERTAIN: the network message's two words).</summary>
    // orig: NetMsg_OBJTWID_ (network.c) seam
    void TwiddleProp(int objectSlot, int a, int b);

    /// <summary>The sound a prop type makes when its object is animated (<c>Prop[n]</c> +0x30), 0 or less none.</summary>
    // orig: _Prop (scenload.c); read by ANIMOBJ
    int PropSound(int prop);

    // ---- sound, effects, lines, the network ----

    /// <summary>A sound for everyone.</summary>
    // orig: NetMsg_SFX_ (network.c) seam
    void Sound(int sound);

    /// <summary>A sound of a kind for a creature or object, at a place when one is given.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam (eax sound, edx kind, ebx who, ecx the place or 0)
    void SoundAt(int sound, int kind, int who, Vec3? at);

    /// <summary>An effect starts: from a place towards another, with the matrix that looks along it, for a creature (-1 none), with a spell row and a flag.</summary>
    // orig: NetMsg_EFX_ (network.c) seam (eax effect, edx from, ebx matrix, ecx to; stack: -1, who, the spell row, the flag, -1)
    void StartEffect(int effect, Vec3 from, Mat3 facing, Vec3 to, int who, int spellRow, int flag);

    /// <summary>A line in the message window about a member, with the value the line names.</summary>
    // orig: sprintf_, MyName_, CombatMessage_ (combat.c) seam: messages
    void Line(EventLine line, int member, int value);

    /// <summary>A text of the level's message file is written in the message window.</summary>
    // orig: CopyTextMsg_ (textmsg.c), CombatMessage_ (combat.c) seam: messages
    void ShowText(int message);

    /// <summary>A text message for a player (0: everyone) in a colour.</summary>
    // orig: NetMsg_TEXTMSG_ (network.c); C# (DialogQueue, the walk's)
    void TextMessage(int player, int message, int colour);

    /// <summary>The other players are told a member's state (0: its panel, 1: its sheet).</summary>
    // orig: NetMsg_PMAN_ (network.c), NetMsg_PCDATA_ (network.c) seams
    void TellMember(int member, int what);

    /// <summary>The other players are told a member's quest flag.</summary>
    // orig: NetMsg_PCQFLAG_ (network.c) seam
    void TellQuestFlag(int member, int flag);
}
