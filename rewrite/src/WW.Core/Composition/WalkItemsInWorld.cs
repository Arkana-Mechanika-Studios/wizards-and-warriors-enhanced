using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Sound;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>A trap or item deed's line as the walk shows it.</summary>
/// <param name="Member">The member it is about.</param>
/// <param name="What">What happened, named as the rules name it.</param>
/// <param name="Kind">The trap's kind, the item's kind or the tag, as the rules pass it.</param>
// new: the walk's record of the lines traps.c and the item deeds write (sprintf_, CombatMessage_ in combat.c)
public readonly record struct ItemLine(int Member, string What, int Kind);

/// <summary>
/// The items in the world: items part 2's rules composed over the walk, in one place as <see cref="WalkInventory"/> composes part 1's. The boxes' locks
/// and traps (<see cref="TrapRules"/>), their treasure (<see cref="BoxTreasure"/>), the items lying in the world and a dead creature's loot (<see cref="WorldItems"/>),
/// the item deeds (<see cref="ItemDeeds"/>) and the experience a box shares (<see cref="Experience"/>), over the walk's objects (<see cref="WalkItemObjects"/>), the save's
/// traps and the treasure files. The seams the rules call are answered here; the network's are single-play no-ops, presentation is a labelled stand-in.
/// </summary>
// new: the walk's composition of items part 2 (WW.Core.Items, Characters.Experience)
public sealed class WalkItemsInWorld : ITrapSeams, IItemDeedSeams, IExperienceSeams, IItemRequestSeams, IChestSoundSeams
{
    private readonly Party _party;
    private readonly CreatureTable _table;
    private readonly IReadOnlyList<ItemKind> _kinds;
    private readonly Fight.Fight _fight;
    private readonly FightDeeds _fightDeeds;
    private readonly WalkFightSeams _fightSeams;
    private readonly WalkItemObjects _objects;
    private readonly WalkInventory _inventory;
    private readonly IReadOnlyList<IReadOnlyList<TreasureEntry>?> _records;
    private readonly Action<int, uint, int, int> _hitSwitch;
    private readonly PartyControls _controls;
    /// <summary>The member the player steers (gPCaop), as the walk sets it (SetPCAOP_).</summary>
    public int Steered { get; set; }

    /// <summary>Composes the rules over the walk.</summary>
    /// <param name="start">The started game: the item kinds, the level's traps, the treasure tables, the steered member.</param>
    /// <param name="state">The game's globals: the creature table, the world's objects, the party's records, the random numbers.</param>
    /// <param name="sounds">The world's sounds: the traps', the boxes' and the props'.</param>
    /// <param name="fight">The fight (the kill book, the landing's practice, the action time).</param>
    /// <param name="deeds">The fight's deeds (the character sheet, the spells' rules).</param>
    /// <param name="fightSeams">The walk's fight seams (the animation set's stand-ins).</param>
    /// <param name="objects">The level's terrain objects.</param>
    /// <param name="inventory">The party's inventory (items part 1).</param>
    /// <param name="ids">The level's object ids (the events'), or empty ones where the save has no events.</param>
    /// <param name="switches">The level's switches (the events').</param>
    /// <param name="hitSwitch">A switch hit by a member with a key slot and a power (<c>HitTheSwitch_</c>, the events').</param>
    /// <param name="controls">The members' ready modes and the theft display they hold (<c>gPCStealSlot</c> and the rest).</param>
    public WalkItemsInWorld(StartingGame start, GameState state, WorldSounds sounds, Fight.Fight fight, FightDeeds deeds, WalkFightSeams fightSeams, WalkItemObjects objects,
        WalkInventory inventory, ObjectIds ids, IReadOnlyList<EventSwitch> switches, Action<int, uint, int, int> hitSwitch, PartyControls controls)
    {
        var (table, world, party, random) = (state.Creatures, state.World, state.Party, state.Random);
        Sounds = sounds;
        _party = party;
        _table = table;
        _kinds = start.ItemKinds;
        _fight = fight;
        _fightDeeds = deeds;
        _fightSeams = fightSeams;
        _objects = objects;
        ObjectExtensions = new WalkObjectExtensions(objects, table, world);
        _inventory = inventory;
        _records = start.TreasureRecords;
        _hitSwitch = hitSwitch;
        _controls = controls;
        Steered = start.Steered;
        Traps = [.. start.Traps];
        World = new WorldItems(start.ItemKinds, objects.Objects, table, party, world, TrigTables.Game, random, objects) { Spoke = start.Spoke, GameRules = start.GameRules };
        objects.LeftTheWorld = World.RemoveFromList;
        objects.KeptLeft = kept => inventory.Inventory.Release(kept, objects.Objects.Slots.Values.Select(o => o.KeptInstance));
        Experience = new Experience(table, party, fight.Book, this);
        var treasure = new TreasureRules(start.TreasureLists, inventory.Maker, random);
        Boxes = new BoxTreasure(start.ItemKinds, objects.Objects, party, deeds.Sheet, treasure, inventory.Maker, World, Experience, random, this);
        Deeds = new ItemDeeds(objects.Objects, table, party, inventory.Inventory, inventory, this);
        Rules = new TrapRules(Traps, ids, objects.Objects, table, party, deeds.Sheet, inventory.Keys, switches, fight.Landing, deeds.Spells, Boxes, Deeds, random, this) { GameRules = start.GameRules };
        _boxObjects = objects.Objects;
        _props = start.Props;
        _unknownNames = start.Texts?.KindUnknownNames;
        _chestSound = new ChestOpenSound(world, slot => start.Props.TryGetValue(slot, out var prop) ? prop.Sound : (short)0, this);
    }

    private readonly ChestOpenSound _chestSound;
    private readonly LevelObjects _boxObjects;
    private readonly IReadOnlyDictionary<int, StartingProp> _props;
    private readonly IReadOnlyList<string>? _unknownNames;

    /// <summary>The name of a trapped box by its tag: an item's unknown name, a prop's name, or empty.</summary>
    // orig: PryTheBox_ (traps.c): the tag's item (_Item[gTerrObjData[i]] +0x16) or prop (_Prop[gTerrObjData[i]]'s name)
    public string BoxName(int tag)
    {
        var at = ObjectRef.Of(tag);
        var data = _boxObjects.Data[at.Index];
        return at.IsItem ? (_unknownNames is not null && (uint)data < _unknownNames.Count ? _unknownNames[data] : string.Empty)
            : at.IsProp && _props.TryGetValue(at.Index, out var prop) ? prop.Name : string.Empty;     // the start's prop types are by object slot
    }

    /// <summary>The trap lines' texts (the game's strings), or null where the texts are not loaded.</summary>
    public Func<TrapLine, int, int, string>? TrapText { get; set; }

    /// <summary>The other lines' texts of the item rules (the game's strings), or null where the texts are not loaded.</summary>
    public Func<int, int, string>? RateText { get; set; }

    /// <inheritdoc cref="RateText"/>
    public Func<GiveLine, int, int, string, string>? GiveText { get; set; }

    /// <inheritdoc cref="RateText"/>
    public Func<Receipt, int, string, bool, int, string?>? ReceiptText { get; set; }

    /// <inheritdoc cref="RateText"/>
    public Func<int, int, string>? AwardText { get; set; }

    /// <summary>The trapped boxes' creatures' start (<see cref="TrapCreature"/>), once the walk's animation sets exist.</summary>
    public TrapCreature? TrapCreatures { get; set; }

    /// <summary>The level's traps (<c>gTrap</c>): the file's, with the save's run-time fields over them.</summary>
    public IReadOnlyList<Trap> Traps { get; }

    /// <summary>The boxes' locks and traps.</summary>
    public TrapRules Rules { get; }

    /// <summary>A box's treasure.</summary>
    public BoxTreasure Boxes { get; }

    /// <summary>The items lying in the world, a dead creature's loot.</summary>
    public WorldItems World { get; }

    /// <summary>Picking up, a thrown weapon coming back, giving.</summary>
    public ItemDeeds Deeds { get; }

    /// <summary>The experience a box shares.</summary>
    public Experience Experience { get; }

    /// <summary>The lines written, oldest first.</summary>
    public List<ItemLine> Lines { get; } = [];

    /// <summary>The trap spells that went off, oldest first: the spell's row, the member it was aimed at and the power (<see cref="TrapSpell"/>).</summary>
    public List<(int Spell, int Member, int Power)> TrapSpells { get; } = [];

    /// <summary>The objects bound to boxes: a box's treasure (kind 0) and its monster (kind 3), with what moves them when a box is pushed.</summary>
    public WalkObjectExtensions ObjectExtensions { get; }

    /// <summary>The objects bound to a box (its treasure, kind 0) or to its monster (kind 3), as the extensions keep them.</summary>
    public IEnumerable<(int Box, int Other, int Kind)> Extensions => ObjectExtensions.Entries;

    /// <summary>Where a line goes as the walk's text (the dialog window); null: only noted in <see cref="Lines"/>.</summary>
    public Action<string>? Show { get; set; }

    /// <summary>A member's name for a line, or null where the names are not loaded.</summary>
    public Func<int, string>? Name { get; set; }

    /// <summary>An item kind's name for a line, or null where the names are not loaded.</summary>
    public Func<int, string>? KindName { get; set; }

    /// <summary>A dead creature's loot falls where it stood.</summary>
    // orig: AddMonTreasure_ (treasure.c); C# (WorldItems.CreatureTreasure), reached from the fight's DropTreasure seam (KillBookkeeping)
    public void DropLoot(int mon) => World.CreatureTreasure(mon);

    private void Note(int member, string what, int kind, string text)
    {
        Lines.Add(new ItemLine(member, what, kind));
        Show?.Invoke(text);
    }

    private string Who(int member) => Name?.Invoke(member) ?? $"member {member}";

    private string Thing(int kind) => KindName?.Invoke(kind) ?? $"item {kind}";

    // ---- ITrapSeams ----

    /// <inheritdoc/>
    // orig: sprintf_ of spokestr, CombatMessage_ (combat.c); the game's strings (GameLines.Trap)
    public void Line(TrapLine line, int member, int kind, bool toPlayer) => Note(member, line.ToString(), kind, TrapText?.Invoke(line, member, kind) ?? string.Empty);

    /// <summary>A member's own numbered line, with a text for its '$' (empty none), to the dialog window (<see cref="WalkWorld.MemberTalk"/>), set by the walk.</summary>
    public Action<int, int, string>? MemberTalk { get; set; }

    /// <inheritdoc/>
    /// <remarks>The cry is noted in <see cref="Lines"/> and said.</remarks>
    // orig: NetMsg_PCTALK_ (network.c); C# (WalkWorld.MemberTalk)
    public void Talk(int member, int cry)
    {
        Lines.Add(new ItemLine(member, "Cry", cry));
        MemberTalk?.Invoke(member, cry, "");
    }

    /// <inheritdoc/>
    /// <remarks>The effect is told: it flies from the box toward the member's chest and its spell lands where it arrives (the effects' own rules). The trap's power, negative, is
    /// the effect's owner.</remarks>
    // orig: NetMsg_EFX_ (network.c); C# (EffectMaking.Tell, single play); TrapSpell_ (traps.c)
    // as the original behaves: TrapSpell_ pushes power, member, spell row, 0, -1; NetMsg_EFX_ lays them at +0x44..+0x54 and ProcMsgEFX_ hands them to EFX_Init_,
    // which writes owner +0x70 = the power, target +0x74 = the member, spell +0x78 = the row (checked on a recorded trap: RecordedSessionsTests)
    public void TrapSpell(int effect, Vec3 from, Vec3 toward, int member, int power, int spellRow)
    {
        TrapSpells.Add((spellRow, member, power));
        Lines.Add(new ItemLine(member, "TrapSpell", spellRow));
        TrapEffect?.Invoke(effect, from, toward, power, member, spellRow);
    }

    /// <summary>Tells an effect (kind, from, to, owner, target, spell); set by the walk once its effects are built.</summary>
    public Action<int, Vec3, Vec3, int, int, int>? TrapEffect { get; set; }

    /// <summary>The world's sounds (null: silent).</summary>
    public WorldSounds Sounds { get; }

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the sound at the place (type 4)
    public void Sound(int sound, Vec3 at) => Sounds.Point(sound, at);

    /// <inheritdoc/>
    public void OpenAnimation(int slot) => PlayPropAnimation(slot, 0);

    /// <summary>Queues the chest or switch prop's animation in the existing fight queue.</summary>
    // orig: ATQAnimSet_ (atqlist.c); called from OpenTheBox_ and SetLinkSwitch_
    public void PlayPropAnimation(int slot, short sequence)
    {
        if (_objects.Body(slot) is { } body && sequence >= 0 && sequence < body.Sequences.Count)
        {
            _fight.Queue.PlaySceneAnimation(body, sequence, false, _fightSeams);
        }
    }

    /// <inheritdoc/>
    // orig: OpenChestSFX_ (traps.c); C# (ChestOpenSound.Open)
    public void OpenSound(int slot) => _chestSound.Open(slot);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the sound that follows a prop (type 10)
    public void PropSound(int sound, int slot, Vec3 offset) => Sounds.Play(sound, WW.Core.Sound.SoundPlace.Prop, slot, offset);

    /// <inheritdoc/>
    // orig: GraphObj_HidePolys_ (graphobj.c), OpenTheBox_ clears polygon group one
    public void HideLid(int slot) => _objects.Body(slot)?.SetPolygonGroup(1, 0);

    /// <summary>The trapped boxes' creatures (<see cref="Encounters.RandomEncounters.ChestCreature"/>), once the encounters exist.</summary>
    public Func<int, Vec3, Vec3, int, int>? ChestCreatures { get; set; }

    /// <inheritdoc/>
    // orig: ChestMonster_ (genenc.c); C# (RandomEncounters.ChestCreature, through ChestCreatures)
    public int ChestMonster(int member, Vec3 place, Vec3 turn, int type) => ChestCreatures?.Invoke(member, place, turn, type) ?? 0;

    /// <inheritdoc/>
    // orig: InitTrapMonster_ (traps.c); C# (TrapCreature.Ready)
    public void ReadyChestMonster(int mon, int sequence) => TrapCreatures?.Ready(mon, sequence);

    /// <inheritdoc/>
    // orig: NetMsg_ADDOEXT_ (network.c); C# (WalkObjectExtensions.Add)
    public void AddExtension(int slot, int other, int kind) => ObjectExtensions.Add(slot, other, kind);

    /// <inheritdoc/>
    // orig: UpdateChestMonster_ (objext.c); C# (WalkObjectExtensions.Follow)
    public void UpdateChestMonster(int slot) => ObjectExtensions.Follow(slot);

    /// <inheritdoc/>
    // orig: HitTheSwitch_ (events.c); C# (SwitchHits.Hit, through the events)
    void ITrapSeams.HitSwitch(int member, int tag, int power) => _hitSwitch(member, (uint)tag, -1, power);

    /// <inheritdoc/>
    // orig: RateTrap_ (traps.c): spokestr 82 (GameLines.Rate)
    public void RateLine(int member, int tag) => Note(member, "Rate", tag, RateText?.Invoke(member, tag) ?? string.Empty);

    /// <inheritdoc/>
    /// <remarks>The action and its argument 16, the gait 0, the action's animation 171, and sequence 171 played with 172 after it.</remarks>
    // orig: SetTrapDisarm_ (traps.c); as the original behaves; IntrMonsterAnimSet_ with 171, then 172 three times (C# AnimationSets.PlayAnimation)
    public void StartDisarming(int member)
    {
        const short DisarmSequence = 171, DisarmHold = 172;
        var c = _table[member];
        c.Action = CreatureAction.Disarming;
        c.ActionArg = CreatureAction.Disarming;
        c.ActionAnimation = DisarmSequence;
        c.Gait = 0;
        _fightSeams.Animations.PlayAnimation(member, DisarmSequence, DisarmHold, DisarmHold, DisarmHold);
    }

    /// <inheritdoc/>
    public IReadOnlyList<TreasureEntry> TreasureRecord(int record) => record > 0 && record < _records.Count && _records[record] is { } r ? r : [];

    // ---- IItemDeedSeams ----

    /// <inheritdoc/>
    // orig: MonsterRampTime_ (monster.c); C# (FightRules.ActionTimeOf)
    public int RampTime(int mon) => _fight.Rules.ActionTimeOf(mon);

    /// <inheritdoc/>
    /// <remarks>Single play: every member's player is this machine's, so the steered member's is.</remarks>
    public int LocalPlayer => _party[Steered]?.Player ?? 0;

    /// <inheritdoc/>
    /// <remarks>Single play: never reached; a session: the receiver's owner's machine takes it (ProcMsgGIVEITEMTOPC_ there).</remarks>
    public void SendGift(int member, int kind, Receipt how, InventoryItem? instance) => ToOwner?.Invoke(member, () => Deeds.Receive(member, kind, how, instance));

    /// <inheritdoc/>
    public float PhaseMultiplier => _fight.Rules.PhaseMultiplier;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(-): the byte's reader is not known; not kept.</remarks>
    public void NoteTaken()
    {
    }

    /// <inheritdoc/>
    // orig: OpGetItem_ (combat.c); the sixteen entries of the current spoke's WOccupied that name the object are cleared
    public void FreeOccupied(int slot)
    {
        if (Occupied is not var (slots, first))
        {
            return;
        }
        for (var i = first; i < first + EventDeedState.SlotsPerSpoke; i++)
        {
            if (slots[i] == slot)
            {
                slots[i] = 0;
            }
        }
    }

    /// <summary>The events' occupied slots of every spoke and the first of the current spoke's sixteen (<c>WOccupied</c>), set by the walk; null where the level has no events.</summary>
    public (int[] Slots, int First)? Occupied { get; set; }

    /// <inheritdoc/>
    // orig: FindObjExtItem_ (objext.c), NetMsg_DELOEXT_ (network.c); C# (WalkObjectExtensions.Remove)
    public void RemoveItemExtension(int slot) => ObjectExtensions.Remove(slot);

    /// <inheritdoc/>
    public void RemoveObject(int slot) => _objects.Remove(slot);

    /// <inheritdoc/>
    /// <remarks>A creature takes its thrown weapon back in an empty hand (the walk is a single-player game: its own controller).</remarks>
    // orig: RegrowAttachItem_ (monster.c); C# (AttachmentRegrowth)
    public bool Regrow(int mon, int kind) => new AttachmentRegrowth(_kinds, new WalkRegrowSeams(_objects.Attachments)).Regrow(mon, kind, multiPlayer: false, controller: true);

    /// <inheritdoc/>
    public IAnimationSets Animations => _fightSeams.Animations;

    /// <summary>A living NPC takes a member's gift from a pack slot (<c>NPCGiveItem_</c>'s C#, <see cref="NpcTrade.Give"/>), set by the walk; null refuses.</summary>
    public Func<int, int, int, bool>? NpcGift { get; set; }

    /// <inheritdoc/>
    public bool OfferToNpc(int npc, int giver, int slot) => NpcGift?.Invoke(npc, giver, slot) ?? false;

    /// <inheritdoc/>
    public void GiveLine(int giver, int receiver, int kind, GiveLine line) => Note(giver, line.ToString(), kind, GiveText?.Invoke(line, giver, receiver, Thing(kind)) ?? string.Empty);

    /// <inheritdoc/>
    public void ReceiptLine(int member, Receipt receipt, int kind, int slot, int gold) =>
        Note(member, receipt.ToString(), kind, ReceiptText?.Invoke(receipt, member, Thing(kind), slot >= 0, gold) ?? string.Empty);

    /// <inheritdoc/>
    // orig: ProcMsgGIVEITEMTOPC_ (network.c); the steal mode's panel draws it (DrawReadyData_)
    public void ShowStolen(int member, int slot, int what) => _controls.ShowStolen(member, slot, what, Steered);

    /// <inheritdoc/>
    // orig: ProcMsgEQITEM_ (network.c); C# (ReturnedWeapon.Wear); NetMsg_EQITEM_ is its network sender
    public void WearAgain(int member, int kind, int slot)
    {
        if (_party[member] is { } record)
        {
            ReturnedWeapon.Wear(record, member, kind, slot, _kinds, _objects.Attachments);
        }
    }

    // ---- IExperienceSeams ----

    /// <inheritdoc/>
    /// <remarks>Single play: one player; a session: the player's place (<see cref="SessionPlayers"/>).</remarks>
    public int PlayerIndex(int player) => Players?.IndexOf(player) ?? 0;

    /// <summary>A multiplayer session's players, set when the session starts; null in single play.</summary>
    public SessionPlayers? Players { get; set; }

    /// <inheritdoc/>
    /// <remarks>Single play: the one player is in the world.</remarks>
    public bool LocalPlayerInWorld() => true;

    /// <inheritdoc/>
    /// <remarks>Single play: never reached (every member is the one player's); a session: the owner's machine takes it (WalkWorld.AtOwner).</remarks>
    public void SendAward(int member, int amount) => ToOwner?.Invoke(member, () => Experience.Tell(member, amount));

    /// <summary>A multiplayer session runs a message at a member's owner's machine (WalkWorld.AtOwner); null in single play.</summary>
    public Action<int, Action>? ToOwner { get; set; }

    /// <inheritdoc/>
    // C: the line is the member's owner's machine's own (a session: that player's window only)
    public void AwardLine(int member, int amount) => (ToOwner ?? ((_, act) => act()))(member, () => Note(member, "Award", amount, AwardText?.Invoke(member, amount) ?? string.Empty));

    // ---- IItemRequestSeams ----

    /// <inheritdoc/>
    public bool ObjectExists(int tag) => _objects.Exists(ObjectRef.Of(tag).Index);

    /// <inheritdoc/>
    public int Examine(int member, int tag, int key, out int level) => Rules.Examine(member, tag, key, out level);

    /// <inheritdoc/>
    public void GetItem(int member, int slot, int how) => Deeds.GetItem(member, slot, how);

    /// <inheritdoc/>
    void IItemRequestSeams.HitSwitch(int member, int tag, int slot, int power) => _hitSwitch(member, (uint)tag, slot, power);

    /// <inheritdoc/>
    // orig: SmashTheCrate_ (combat.c); C# (UseDeeds.StartSmash)
    public void SmashTheCrate(int member, int tag) => _fightDeeds.Use.StartSmash(member, tag);

    /// <inheritdoc/>
    public int Disarm(int member, int tag, int practice) => Rules.Disarm(member, tag, practice);

    /// <inheritdoc/>
    public int SetOff(int member, int tag, int practice, int flags) => Rules.SetOff(member, tag, flags);

    /// <inheritdoc/>
    public int Load(int member) => _party[member] is { } p ? _inventory.Inventory.Load(p) : 0;

    /// <inheritdoc/>
    public int ItemIn(int member, int slot) => slot >= 0 && _party[member] is { } p && slot < p.Items.Length ? p.Items[slot].Id : 0;

    /// <inheritdoc/>
    public void StoreLoad(int member, int load)
    {
        if (_party[member] is { } p)
        {
            p.Carried = (short)load;
        }
    }

    /// <inheritdoc/>
    public int ItemType(int kind) => kind > 0 && kind < _kinds.Count ? _kinds[kind].Category : 0;

    /// <inheritdoc/>
    // orig: DropItemInTheWorld_ (treasure.c); C# (WorldItems.Drop)
    public void Drop(int kind, Vec3 at, int radius, InventoryItem? instance) => World.Drop(kind, at, radius, instance);

    /// <inheritdoc/>
    /// <remarks>Presentation: the interface draws the ball's glow from the ready mode (WorldInterface.SelectedBall, ModeBalls.cs).</remarks>
    public void BallGlow(int member)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Presentation: the host draws the cursor (WorldInterface, WalkPointerFacts).</remarks>
    public void ActionCursor(int member)
    {
    }

    /// <summary>The trap on a tag, or null: the first whose object's tag it is.</summary>
    public Trap? TrapOn(int tag, ObjectIds ids)
    {
        foreach (var t in Traps)
        {
            if (ids.Tag(t.ObjectId) == tag)
            {
                return t;
            }
        }
        return null;
    }
}
