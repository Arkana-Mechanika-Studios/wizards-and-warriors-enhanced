using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Fight;

/// <summary>The part of <see cref="IFightDeedSeams"/> the composition answers outside the ported C# (the item objects, the network, messages, the animation sets, the props and the spells' helpers); <see cref="PortedDeedSeams"/> passes these calls on.</summary>
// new: the deeds' seams the fight's C# does not answer (fight.md)
public interface IFightDeedWorldSeams
{
    /// <summary>The animation sets: a theft's and a use's sequences, a walk's end.</summary>
    // new: the one service in place of the per-caller asets.c seams
    IAnimationSets Animations { get; }

    /// <summary>The weapons in hand changed places: the new hand's item object is attached and the network told.</summary>
    // orig: ResetWeaponAttach_ (combat.c), NetMsg_SWAPWEAPONEQUIP_
    // orig: NetMsg_MONSWAPWEAPONEQUIP_ (network.c) seam: the item's object and the network
    void WeaponSwapped(int mon, int item);

    /// <summary>The member's readied slots are told to the network.</summary>
    // orig: NetMsg_EQUIPQUIVER_ (network.c) seam
    void QuiverTold(int member);

    /// <summary>A member's quest flag is told to the network.</summary>
    // orig: NetMsg_PCQFLAG_ (network.c) seam
    void QuestFlagTold(int member, int flag);

    /// <summary>A spirit dies for good: its explosion and sound.</summary>
    // orig: FinalCetDeath_ (combat.c) seam: the spell's visual and sound (SpellEff_CreateExplosion_, NetMsg_SFX_Ex_, a Random_ draw of its own)
    void SpiritDiesForGood(int mon);

    /// <summary>The NPC's queued messages to the members are dropped.</summary>
    // orig: NetMsg_NPCKILLMSGQ_ (network.c) seam: messages; called with -1, every member
    void NpcMessagesDropped(int npc);

    /// <summary>The NPC says goodbye to a member.</summary>
    // orig: NetMsg_NPCADIOS_ (network.c) seam: the dialogue
    void NpcSaysGoodbye(int npc, int member);

    /// <summary>The NPC is alone again: its dialogue state is reset.</summary>
    // orig: SetNpcAlone_ (npc.c) seam: the NPC's dialogue and its script mode
    void NpcAlone(int npc);

    /// <summary>The riding state is not as a dismount expects: a debug line.</summary>
    // orig: D6Debug_ (msgreq.c) seam: messages
    void RidingInconsistent(RidingFault fault);

    /// <summary>Whether all allowed landing places beside the mount were blocked.</summary>
    // orig: PCSplitLanding_ (combat.c) seam: the landing's collision (the walk's object physics)
    bool SplitLanding(int mount, int rider, int kind, float room, float rise);

    /// <summary>The sound of a dismount that did not happen.</summary>
    // orig: Audio__WavePlay_ (audioc.c) seam: sound (the sample)
    void DismountRefusedSound();

    /// <summary>The rider is taken off its mount's seats.</summary>
    // orig: RemovePCFromMount_ (pcmounts.c) seam: riding
    void RemoveFromMount(int rider, int mount);

    /// <summary>The height of the creature's model, standing.</summary>
    // orig: CalcModelHeight_ (model.c) seam: the model; called with the creature's model and 0
    float ModelHeight(int mon);

    /// <summary>A mount's place is told to the network.</summary>
    // orig: NetMsg_DSTACK_ (network.c) seam
    void MountStackTold(int mount);

    /// <summary>A dismount is told to the network, with the mount's index as it was.</summary>
    // orig: NetMsg_DOMOUNT_ (network.c) seam
    void DismountTold(int rider, int mount, int index);

    /// <summary>The fight's log (<c>NetMsg_COMBMSG_</c>): where the lines go.</summary>
    // new: the one service in place of the per-caller NetMsg_COMBMSG_ seams
    ICombatLog Log { get; }

    /// <summary>A member's item is gone from its pack.</summary>
    // orig: NetMsg_ZEROINVITEM_ (network.c) seam: the inventory
    void ItemGone(int member, int slot);

    /// <summary>A member is given an item: <paramref name="how"/> 2 a theft; <paramref name="item"/>'s record when it came from a member's pack, else null.</summary>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c) seam: the inventory
    void GiveItem(int member, int kind, int how, InventoryItem? item);

    /// <summary>What an NPC asks for an item.</summary>
    // orig: GetNPCItemPrice_ (npc.c) seam: the NPC's trade
    int NpcPrice(int npc, int kind);

    /// <summary>A fade begins: its direction, the level now, the last level and the milliseconds per step.</summary>
    // orig: Monster_SetFade_ (monster.c) seam: the C# fade of the creature's turn (CreatureTurn.BeginFade) that the composition answers with
    void Fade(int mon, int direction, int level, int target, int period);

    /// <summary>An item names a spell the table does not have: an error line.</summary>
    // orig: D6Err_ (winmain.c) seam: messages
    void SpellNotFound(int id);

    /// <summary>The arrows stuck in a creature that healed drop off.</summary>
    // orig: DropArrowAttachments_ (treasure.c) seam: the item objects
    void ArrowsDropped(int mon);

    /// <summary>A spell's sequence for the caster.</summary>
    // orig: FindSpellAnimSeq_ (combat.c) seam: the animation set (ASetLoaded_, Anim_Spell_, Anim_Ready_)
    int SpellAnimation(int mon, int sequence);

    /// <summary>A lock is picked with a power.</summary>
    // orig: PryTheBox_ (traps.c) seam: traps and locks (called with 1)
    void PickLock(int mon, int target, int power);

    /// <summary>The prop in a terrain object's slot.</summary>
    // orig: _gTerrObjData, _Prop seam: the level's props (presentation-side records)
    SmashProp PropAt(int slot);

    /// <summary>A smash's crash sounds at a place.</summary>
    // orig: NetMsg_SFX_Ex_ (network.c) seam: sound (called with 4)
    void SmashSound(int sound, int target, Vec3 at);

    /// <summary>A crate's effect plays from the prop at the raised place.</summary>
    // orig: EventSpell_ (events.c) seam: the effect (gCrateEfx's pair of the effect)
    void CrateEffect(int effect, Vec3 from, Vec3 at);

    /// <summary>The smashed prop goes.</summary>
    // orig: NetMsg_DELTERROBJ_ (network.c) seam: the level's objects
    void PropRemoved(int slot);

    /// <summary>Its replacement is loaded in the slot; -1 none.</summary>
    // orig: LoadPropObject_ (scenload.c) seam: loading a prop
    int LoadProp(int slot, int replacement);

    /// <summary>The new prop is told to the network.</summary>
    // orig: NetMsg_NEWPROP_ (network.c) seam
    void PropTold(int slot);

    /// <summary>The crate's treasure, by the spell that sets it.</summary>
    // orig: SetCrateTreasure_ (traps.c) seam: treasure
    void CrateTreasure(int attacker, int target, int spell);

    /// <summary>The casting sequence for a spell.</summary>
    // orig: SpellAnimSeq_ (combat.c) seam: the animation set (Anim_Breath_)
    int CastAnimation(int mon, int spell);

    /// <summary>A friend's spell looks for its target among the allies within a range: it sets the caster's target fields.</summary>
    // orig: AllySpellAIFindTarget_ (monster.c) seam: the target search for allies (BSP sight tests)
    void FindAllyTarget(int mon, int range, int spellId);

    /// <summary>What a straight line between two places hits first, as the original's hit word (0x20000000 and a slot: a creature).</summary>
    // orig: AI_SM_Line_Collide_ (smcoll.c) seam: the line's collision (CameraHit_, the models)
    int LineHit(int mon, Vec3 from, Vec3 to);
}

/// <summary>
/// What the fight's deeds, spells, weapon choice and a kill's bookkeeping call and do not own: the item objects in the hands, the network, messages,
/// the animation set's choices, the spells' helpers and visuals, the world's items. Each call stands where the original makes it (fight.md).
/// </summary>
// new: the boundary of the deeds' functions; IFightSeams keeps its boundary unchanged
public interface IFightDeedSeams : IFightDeedWorldSeams
{
    /// <summary>An enchantment ends; the list moves up.</summary>
    // orig: RemoveEnchant_ (enchants.c) seam: enchantments
    void RemoveEnchant(int mon, int index);

    /// <summary>The spell is cast: its visual and its deed are queued for the caster's animation.</summary>
    // orig: CastSpell_ (combat.c) seam: the spell's visuals (it queues ATQAnimEfx_, ATQAnimEvent_, ATQAnimSfx_ entries by the spell)
    void CastSpell(int spell, int caster, int target);
}
