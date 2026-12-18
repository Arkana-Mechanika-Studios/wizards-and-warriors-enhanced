using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// What the C# fight leaves outside it, answered for the visible walk: the creatures' and the party's sounds, the blow's
/// message, the blood and the hit's visuals, the broken item leaving its slot, the dead creature's loot and its thrown item growing back, and the effects a fired
/// attack-queue entry starts (the items in the hands, the missile's release, the charges, the queued effects). The network's calls are stand-ins that do nothing;
/// every answer is labelled, and the fight's own lines go to the walk's <see cref="CombatLog"/>. The rest of the fight's calls (the weapon choice, the character
/// sheet's derived values, a kill's bookkeeping, the spells on a victim) are the C#'s: <see cref="PortedFightSeams"/> and <see cref="PortedQueueDeeds"/> answer them
/// in front of this class.
/// </summary>
// new: the walk's answers to IFightWorldSeams and IAttackQueueEffectSeams, the parts PortedFightSeams and PortedQueueDeeds pass on
public sealed class WalkFightSeams(CreatureTable table, ObjectWorld world, IAnimationSets animations, IGround ground, ICombatLog log, GameRandom random,
    WorldSounds sounds, Party party) : IFightWorldSeams, IAttackQueueEffectSeams
{
    /// <summary>The animation sets every rule asks (asets.c, the queue of monster.c).</summary>
    public IAnimationSets Animations => animations;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_OBJANIM_): no animation is told to other players.</remarks>
    public void SceneAnimationTold(WorldObject o, short sequence)
    {
    }

    // ---- what the fight reports ----

    /// <summary>What shows a blow's message (<see cref="WalkMessages.BlowShown"/>), or null.</summary>
    public Action? BlowShown { get; set; }

    /// <inheritdoc/>
    public ICombatLog Log => log;

    // ---- sound, the broken item, the blood and the hit ----

    /// <inheritdoc/>
    // orig: GetMonSound_ (combat.c); C# (CreatureSounds.Pick)
    public int CreatureSound(int mon, int kind) => CreatureSounds.Pick(table[mon], kind, random);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the sound at the creature (type 1)
    public void Sound(int sound, int mon) => sounds.Creature(sound, mon);

    /// <inheritdoc/>
    /// <remarks>Single play: the message's local handler runs here, the broken item leaves its slot; its kind is noted first for the blow's message.</remarks>
    // orig: NetMsg_ZEROINVITEM_ (network.c); C# (Inventory.Remove: ProcMsgZEROINVITEM_ applied here)
    public void BreakItem(int member, int slot)
    {
        LastBroken = (member, party[member]?.Items[slot].Id ?? 0);
        Pack?.Remove(member, slot);
    }

    /// <summary>The last item that wore out: who held it and its kind (the blow's message names a broken armour piece).</summary>
    public (int Member, int Kind) LastBroken { get; set; } = (-1, 0);

    /// <summary>The kind of armour <paramref name="defender"/> lost to the last blow, 0 none; the note is taken.</summary>
    public int TakeBrokenArmor(int defender)
    {
        var (member, kind) = LastBroken;
        LastBroken = (-1, 0);
        return member == defender ? kind : 0;
    }

    /// <summary>The party's pack rules, set by the walk once the items are composed; until then a broken item stays.</summary>
    public Items.Inventory? Pack { get; set; }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PMAN_): no network.</remarks>
    public void StateTold(int mon)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_TALENT_): no network.</remarks>
    public void SkillTold(int member, int skill)
    {
    }

    /// <inheritdoc/>
    // orig: AddSplatter_ (d6pc.c)
    public void Splatter(int member, int amount) => Splatters.Add(member, amount);

    /// <summary>The damage numbers waiting to be shown over the members' pictures.</summary>
    public SplatterQueue Splatters { get; } = new();

    /// <summary>The hits' visuals (a blow's blood is an effect of the level's list); null: none made.</summary>
    public CombatEffectStart? HitEffects { get; set; }

    /// <inheritdoc/>
    // orig: CombatEffect_ (combat.c); C# (CombatEffectStart.Start)
    public void CombatEffect(int attacker, int victim, int effect, int argument) => HitEffects?.Start(attacker, victim, effect, argument);

    /// <inheritdoc/>
    // orig: NetMsg_PCLATCH_ (network.c); C# (PropLatch.LetGo, through LatchLetGo)
    public void LatchTold(int member) => LatchLetGo?.Invoke(member);

    /// <summary>A member lets go of what it drags (PropLatch.LetGo, set by the world); null: nothing is let go.</summary>
    public Action<int>? LatchLetGo { get; set; }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_PCGAMEREG_): no network.</remarks>
    public void ScoreTold(int member)
    {
    }

    /// <summary>Where a dead creature's loot goes (items part 2's <c>WorldItems.CreatureTreasure</c>); null: none falls.</summary>
    public Action<int>? Loot { get; set; }

    /// <summary>The item rules' spending of charges (<see cref="WalkInventory.Charges"/>); null: none is spent.</summary>
    public Items.ChargeRules? Charges { get; set; }

    /// <inheritdoc/>
    // orig: AddMonTreasure_ (treasure.c); C# (WorldItems.CreatureTreasure, through Loot); its first argument is not read
    public void DropTreasure(int treasure, int mon) => Loot?.Invoke(mon);

    /// <inheritdoc/>
    public IGround Ground => ground;

    /// <inheritdoc/>
    /// <remarks>The cry is chosen as the original chooses it (its draws are the game's) and played at the member.</remarks>
    // orig: PlayPCWoundSFX_ (combat.c); C# (CreatureSounds.MemberWound)
    public void MemberWoundSound(int member, int hurt)
    {
        if (member is >= 0 and < CreatureTable.PartySlots && table[member].InUse != 0 && party[member] is { } pc)
        {
            sounds.Creature(CreatureSounds.MemberWound(pc, hurt != 0, random), member);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Single play: the only player is the first; a session: the player's place (<see cref="SessionPlayers"/>).</remarks>
    public int PlayerIndex(int player) => Players?.IndexOf(player) ?? 0;

    /// <summary>A multiplayer session's players, set when the session starts; null in single play.</summary>
    public SessionPlayers? Players { get; set; }

    /// <inheritdoc/>
    /// <remarks>The thrown kind (+0xFC) is cleared, then the kind hangs in the empty hand again (<see cref="Regrow"/>: the items' rule over the hand objects).</remarks>
    // orig: RegrowAttachItem_ (monster.c) as CheckModeAnim_ calls it with the creature's +0xFC; C# (AttachmentRegrowth)
    // C: single play: the follower's early return never happens, so +0xFC is always cleared first
    public void RegrowItem(int mon)
    {
        var kind = table[mon].ThrownWord;
        table[mon].ThrownWord = 0;
        Regrow?.Invoke(mon, kind);
    }

    /// <summary>A thrown kind's object hangs in the creature's empty hand again (the items' <c>RegrowAttachItem_</c>), set by the walk; null: nothing hangs.</summary>
    public Func<int, int, bool>? Regrow { get; set; }

    // ---- IAttackQueueDeeds: the effects a fired entry starts (the blow itself is the fight's) ----

    /// <inheritdoc/>
    public bool LandBlow(int attacker, int defender, int mode) => throw new InvalidOperationException("the blow is the fight's own (Fight.LandBlow)");

    /// <summary>The level's item objects, which hang an object in a hand and which an object let go joins; null: none is made.</summary>
    public WalkItemObjects? HandObjects { get; set; }

    /// <inheritdoc/>
    /// <remarks>A loose object of the kind's model hangs on the attach place; while it hangs, the scene draws it at the place. Nothing where the model lacks it.</remarks>
    // orig: ATQCheck_ (atqlist.c); its LoadAttachItemObject_ (scenload.c) call: C# (CreatureAttachments.Hang)
    public void AttachItem(int mon, int item, int part) => HandObjects?.Attachments.Hang(mon, part, item);

    // the hand's object leaves the hand where and as the attach place holds it and becomes a terrain item there, seen again; null where nothing hangs
    // orig: ATQCheck_ (atqlist.c); GraphObj_UnAttachObject_ (graphobj.c) and AttachToItemObject_ (scenload.c), then the
    // object filed in the world; a missile keeps its flag of an object that hangs or flies (+0x74 bit 0), a dropped one loses it
    private MadeItem? LetGo(int mon, int part, bool missile)
    {
        var body = world.CreatureObjects[mon];
        if (HandObjects is null || part < 0 || part >= body.Parts.Length || body.Parts[part] is not { } held || body.Attachments is not { } points)
        {
            return null;
        }
        points.TakeOff(body, part);
        return HandObjects.Adopt(held, flies: true, carried: missile);
    }

    /// <inheritdoc/>
    /// <remarks>The blow's message goes to the dialog window (<see cref="BlowShown"/>).</remarks>
    // orig: CombatMessage_ (combat.c): NetMsg_COMBMSG_ of the blow's last line
    public void ShowMessage() => BlowShown?.Invoke();

    /// <inheritdoc/>
    /// <remarks>The object leaves the hand where the hand holds it, and is listed for the world's purge.</remarks>
    // orig: ATQCheck_ (atqlist.c); GraphObj_UnAttachObject_, AddWorldItemList_; C# (WorldItems.AddToList)
    public void DropFromHand(int mon, int part)
    {
        if (LetGo(mon, part, missile: false) is { } dropped)
        {
            ItemList?.Invoke().AddToList(dropped.Slot);
        }
    }

    /// <summary>The world's item list (the purge list), which a dropped object joins; set by the walk.</summary>
    public Func<WW.Core.Items.WorldItems>? ItemList { get; set; }

    /// <inheritdoc/>
    /// <remarks>The object leaves the hand where the hand is, to become the missile's (the flight starts from it).</remarks>
    // orig: GraphObj_UnAttachObject_ (graphobj.c); new: the walk's object let go
    public void ReleaseMissile(int mon, int part, in MissileEvent missile) => LetGo(mon, part, missile: true);

    /// <inheritdoc/>
    /// <remarks>STAND-IN(NetMsg_DETACHITEM_): the missile's flight is not in the walk.</remarks>
    public void MissileReleased(int mon)
    {
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The item rules (<see cref="Charges"/>). The fight's deeds are not given the charges' parts (their inventory needs the deeds' weapon choice and spell rules,
    /// which are built inside them), so <see cref="PortedQueueDeeds"/> passes the call here, to the same C#.
    /// </remarks>
    // orig: DepletePCCharges_ (atqlist.c); C# (ChargeRules.SpendMember); ebx (the weapon) is not read by the callee
    public void DepleteMemberCharges(int member, int slot, int weapon, int item) => Charges?.SpendMember(member, slot, item);

    /// <inheritdoc/>
    /// <remarks>The item rules, as <see cref="DepleteMemberCharges"/>.</remarks>
    // orig: DepleteMONCharges_ (atqlist.c); C# (ChargeRules.SpendCreature)
    public void DepleteCreatureCharges(int mon, int item) => Charges?.SpendCreature(mon, item);

    /// <inheritdoc/>
    /// <remarks>Never reached; the fight's deeds have the missiles' parts, so <see cref="PortedQueueDeeds"/> launches it (MissileLauncher).</remarks>
    public void LaunchMissile(int mon, in MissileEvent missile, WorldObject? held) => throw new InvalidOperationException("the fight's own (MissileLauncher)");

    /// <inheritdoc/>
    /// <remarks>The body model's attach points (the ported C#); false for a body without them.</remarks>
    // orig: GraphObj_ValidAttach_ (graphobj.c); C# (ModelAttachments.Has)
    public bool HasAttach(int mon, int attach) => world.CreatureObjects[mon].Attachments?.Has(attach) ?? false;

    /// <summary>A queued effect's start: ATQCheck_'s effect half, made by the effects; null: none starts.</summary>
    public QueuedEffectStart? QueuedEffects { get; set; }

    /// <inheritdoc/>
    /// <remarks>The effect's ends are found and it is made (<see cref="QueuedEffectStart"/>).</remarks>
    // orig: ATQCheck_ (atqlist.c), NetMsg_EFX_ (network.c); C# (QueuedEffectStart.Start)
    public void StartEffect(in EffectEvent effect, int attach) => QueuedEffects?.Start(in effect, attach);
}
