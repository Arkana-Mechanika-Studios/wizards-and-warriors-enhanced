using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// What the deeds, weapon choice and kills leave to their seams, answered for the visible walk. A fade is the creature turn's own,
/// the animation choices go through the walk's animation-set stand-ins, the model's height is the body's, and every line goes to <see cref="ICombatLog"/>. The network, the item
/// objects, the NPCs' dialogue, riding, props, traps and the spells' visuals are stand-ins that do nothing; each is labelled.
/// </summary>
// new: the walk's answers to IFightDeedWorldSeams; the walk has no network, no riding and no prop records here
public sealed class WalkDeedSeams(CreatureTable table, ObjectWorld world, Func<CreatureTurn> creatureTurn, Func<TurnFrame> frame, IAnimationSets animations, WalkCreatureSeams lines, ICombatLog reports,
    CreatureAttachments attachments, WorldSounds sounds, IReadOnlyList<SpellFacts> spells, PartyMovement.RiderLanding landing)
    : IFightDeedWorldSeams, IRiderSwapSeams
{
    private const int NoReplacement = -1;

    /// <inheritdoc/>
    public IAnimationSets Animations => animations;

    /// <inheritdoc/>
    /// <remarks>The weapons in hand changed places: the new hand's item object hangs in the weapon hand. Single play: no other player to tell.</remarks>
    // orig: ResetWeaponAttach_ (combat.c); C# (CreatureAttachments.ResetWeapon); NetMsg_SWAPWEAPONEQUIP_
    // orig: NetMsg_MONSWAPWEAPONEQUIP_ (network.c): the network
    public void WeaponSwapped(int mon, int item) => attachments.ResetWeapon(mon, item);

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_EQUIPQUIVER_): the member's readied slots are told to the network: not done in the walk.</remarks>
    // orig: NetMsg_EQUIPQUIVER_ (network.c) seam
    public void QuiverTold(int member)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PCQFLAG_): a member's quest flag is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_PCQFLAG_ (network.c) seam
    public void QuestFlagTold(int member, int flag)
    {
    }

    /// <summary>The beast's final blast on its level (set by the walk once the effects are built).</summary>
    public Action<int>? FinalBlast { get; set; }

    /// <inheritdoc/>
    // orig: FinalCetDeath_ (combat.c); C# (SpellAccumulation.FinalBlast: its Random_ draw, the great explosion, the sound)
    public void SpiritDiesForGood(int mon) => FinalBlast?.Invoke(mon);

    /// <summary>The NPCs' talk, which a dying NPC's leaving reaches, or null.</summary>
    public WalkNpcTalk? Npcs { get; set; }

    /// <inheritdoc/>
    // orig: NetMsg_NPCKILLMSGQ_ (network.c); called with -1 (every member); single play: PurgeNpcMsgQueue_'s C# (NpcMessages.Purge)
    public void NpcMessagesDropped(int npc) => Npcs?.Messages.Purge(npc, -1);

    /// <inheritdoc/>
    // orig: NetMsg_NPCADIOS_ (network.c); single play: ProcMsgNPCADIOS_'s C# (NpcLocalMessages.Adios)
    public void NpcSaysGoodbye(int npc, int member) => Npcs?.Local.Adios(npc, member);

    /// <inheritdoc/>
    // orig: SetNpcAlone_ (npc.c); C# (NpcActs.Alone), for an NPC with its record
    public void NpcAlone(int npc)
    {
        if (Npcs is { } n && table[npc].Mind is not null)
        {
            n.Acts.Alone(npc);
        }
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(D6Debug_): the riding state is not as a dismount expects: a debug line: not done in the walk.</remarks>
    // orig: D6Debug_ (msgreq.c) seam: messages
    public void RidingInconsistent(RidingFault fault)
    {
    }

    /// <inheritdoc/>
    // orig: PCSplitLanding_ (combat.c); the dismount uses the level's collision and the live object grid
    public bool SplitLanding(int mount, int rider, int kind, float room, float rise) => landing.Blocked(mount, rider, kind, room, rise);

    /// <inheritdoc/>
    // orig: Audio__WavePlay_ (audioc.c); the refusal, sfxHandle[22]
    public void DismountRefusedSound() => sounds.Play(InterfaceSounds.Refuse);

    /// <summary>The mounts' seats (<c>gPCMount</c>); set as the walk is built.</summary>
    public MountTable Mounts { get; set; } = new();

    /// <summary>The rider's fitting to its mount and its party's flight; set as the walk is built.</summary>
    public IMountRiderSeams? Riding { get; set; }

    /// <inheritdoc/>
    // orig: RemovePCFromMount_ (pcmounts.c); C# (MountTable.Remove); a mount without a record is its D6Debug_ line (RidingInconsistent)
    public void RemoveFromMount(int rider, int mount)
    {
        if (!Mounts.Remove(table, rider, mount))
        {
            RidingInconsistent(RidingFault.MountHasNoIndex);
        }
    }

    /// <inheritdoc/>
    // orig: AddPCToMount_ (pcmounts.c); C# (MountTable.Add)
    public int AddToMount(int rider, int mount) => Mounts.Add(table, rider, mount);

    /// <inheritdoc/>
    // orig: MountRiderAdjust_ (combat.c); C# (MountRider.Adjust)
    public void AdjustRider(int rider, int mount)
    {
        if (Riding is { } riding)
        {
            MountRider.Adjust(table, riding, rider, mount);
        }
    }

    /// <inheritdoc/>
    // orig: EndWalk_ (monster.c); C# (AnimationSets.EndWalk)
    public void EndWalk(int creature) => animations.EndWalk(creature);

    /// <inheritdoc/>
    /// <remarks>The body's model height: the collision lift is half of it (LevelLoader).</remarks>
    // orig: CalcModelHeight_ (model.c) seam: the model; called with the creature's model and 0
    public float ModelHeight(int mon) => world.CreatureObjects[mon].ModelLift * 2f;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_DSTACK_): a mount's place is told to the network: not done in the walk.</remarks>
    // orig: NetMsg_DSTACK_ (network.c) seam
    public void MountStackTold(int mount)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_DOMOUNT_): a dismount is told to the network, with the mount's index as it was: not done in the walk.</remarks>
    // orig: NetMsg_DOMOUNT_ (network.c) seam
    public void DismountTold(int rider, int mount, int index)
    {
    }

    /// <inheritdoc/>
    public ICombatLog Log => reports;

    /// <summary>The party's inventory, set once it is built; until then an item's leaving is not done.</summary>
    public WalkInventory? Inventory { get; set; }

    /// <summary>What smashing a prop does besides the crash, set once the level and the events are built; null: nothing is smashable.</summary>
    public WalkCrates? Crates { get; set; }

    /// <summary>Items part 2's rules over the walk, set once they are built; until then a received item or a picked lock is not done.</summary>
    public WalkItemsInWorld? Items { get; set; }

    /// <inheritdoc/>
    /// <remarks>The item rules (as PortedDeedSeams would with the charges' parts).</remarks>
    // orig: NetMsg_ZEROINVITEM_ (network.c); C# (Inventory.Remove: ProcMsgZEROINVITEM_ applied here, single play)
    public void ItemGone(int member, int slot) => Inventory?.Inventory.Remove(member, slot);

    /// <inheritdoc/>
    /// <remarks>The member's side of receiving it (2 a theft; the record when it came from a member's pack, else null).</remarks>
    // orig: NetMsg_GIVEITEMTOPC_ (network.c); C# (ItemDeeds.Receive: ProcMsgGIVEITEMTOPC_ applied here, single play)
    public void GiveItem(int member, int kind, int how, InventoryItem? item) => Items?.Deeds.Receive(member, kind, (Receipt)how, item);

    /// <inheritdoc/>
    // orig: GetNPCItemPrice_ (npc.c); C# (NpcTrade.ItemPrice) over the NPC's record; a creature with none asks 0
    public int NpcPrice(int npc, int kind) => Npcs is { } n && table[npc].Mind is { } mind ? n.Trade.ItemPrice(mind, kind) : 0;

    /// <inheritdoc/>
    /// <remarks>The creature turn's own fade, with the frame the turn last ran in.</remarks>
    // orig: Monster_SetFade_ (monster.c) seam: the C# fade of the creature's turn (CreatureTurn.BeginFade) that the composition answers with
    public void Fade(int mon, int direction, int level, int target, int period) => creatureTurn().BeginFade(mon, table[mon], world.CreatureObjects[mon], direction, level, target, period, frame());

    /// <inheritdoc/>
    /// <remarks>STAND-IN(D6Err_): an item names a spell the table does not have: an error line: not done in the walk.</remarks>
    // orig: D6Err_ (winmain.c) seam: messages
    public void SpellNotFound(int id)
    {
    }

    /// <inheritdoc/>
    // orig: DropArrowAttachments_ (treasure.c); C# (WorldItems.DropArrows)
    public void ArrowsDropped(int mon) => Items?.World.DropArrows(mon);

    /// <inheritdoc/>
    // orig: FindSpellAnimSeq_ (combat.c)
    public int SpellAnimation(int mon, int sequence) => CastSequences.Find(table[mon], world.CreatureObjects[mon].Animations, sequence);

    /// <inheritdoc/>
    /// <remarks>The trap rules, carefully (OpUse_ passes 1).</remarks>
    // orig: PryTheBox_ (traps.c); C# (TrapRules.Pry)
    public void PickLock(int mon, int target, int power) => Items?.Rules.Pry(mon, target, power, true);

    /// <inheritdoc/>
    // orig: _gTerrObjData, _Prop (scenload.c); C# (WalkCrates.PropAt)
    public SmashProp PropAt(int slot) => Crates?.PropAt(slot) ?? new SmashProp(slot, false, NoReplacement, 0);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the crash at the place (type 4)
    public void SmashSound(int sound, int target, Vec3 at) => sounds.Point(sound, at);

    /// <inheritdoc/>
    // orig: EventSpell_ (events.c); C# (WalkCrates.Effect), the effect and sound of gCrateEfx's pair
    public void CrateEffect(int effect, Vec3 from, Vec3 at) => Crates?.Effect(effect, from, at);

    /// <inheritdoc/>
    // orig: NetMsg_DELTERROBJ_ (network.c); C# (WalkCrates.Remove)
    public void PropRemoved(int slot) => Crates?.Remove(slot);

    /// <inheritdoc/>
    // orig: LoadPropObject_ (scenload.c); C# (WalkCrates.Load)
    public int LoadProp(int slot, int replacement) => Crates?.Load(slot, replacement) ?? NoReplacement;

    /// <inheritdoc/>
    /// <remarks>Single play: no other player to tell.</remarks>
    // orig: NetMsg_NEWPROP_ (network.c)
    public void PropTold(int slot)
    {
    }

    /// <inheritdoc/>
    // orig: SetCrateTreasure_ (traps.c); C# (WalkCrates.Treasure, BoxTreasure.FillCrate)
    public void CrateTreasure(int attacker, int target, int spell) => Crates?.Treasure(attacker, target, spell);

    /// <inheritdoc/>
    // orig: SpellAnimSeq_ (combat.c)
    public int CastAnimation(int mon, int spell) => CastSequences.Requested(table[mon], world.CreatureObjects[mon].Animations, spell, spells);

    /// <inheritdoc/>
    // orig: AllySpellAIFindTarget_ (monster.c); C# (AllySpellTargets.Choose) with the spell's targeting
    public void FindAllyTarget(int mon, int range, int spellId) => Allies?.Choose(mon, range, spellId, spells[spellId].Targeting);

    /// <summary>The search for the neediest ally of a friendly spell, set by the walk's composition once the creatures' search is built.</summary>
    public AllySpellTargets? Allies { get; set; }

    /// <inheritdoc/>
    public int LineHit(int mon, Vec3 from, Vec3 to) => SpellSight.Trace(world.Grid, world.CreatureObjects[mon], from, ref to, lines.LevelLineStopping);
}
