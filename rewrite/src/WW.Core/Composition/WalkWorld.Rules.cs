using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.PartyMovement;

namespace WW.Core.Composition;

// new: WalkWorld's wiring of the loose objects' physics, the encounters' other creatures (an event's, a trapped box's), the spells' banishing and shapes,
// and the held objects' pulls
public sealed partial class WalkWorld
{
    /// <summary>The rules the game plays with (<see cref="StartingGame.GameRules"/>): the rules code asks their switches; a save of the world records them.</summary>
    public RuleSets.GameRules GameRules { get; private set; } = RuleSets.GameRules.Classic;

    // what the walk's seams are given once the items, the events and the NPC talk exist: the pushed props' extensions, the jump clock, the NPC scripts' spells, lines and search
    private void WireLateSeams(FrameSteps frameSeams, WalkNpcSeams npcSeams, Walking.TargetSearch targets, Walking.NavTables nav)
    {
        var extensions = Items.ObjectExtensions;
        extensions.SyncCreature = frameSeams.SyncCreatureObject;
        (_partySeams.Extensions, _creatureSeams.Extensions) = (extensions, extensions);
        if (EventDeeds is not null)
        {
            EventDeeds.Extensions = extensions;
        }
        _creatureSeams.JumpClock = member => _steering.MaxMoveJumpClock(member, member == Steered, _partyFrame with { Ramping = Simulation.Ramping });
        npcSeams.NavPoints = (bsp, id) => NavPointOf(nav, bsp, id);
        npcSeams.Targets = targets;
        npcSeams.ChangeShown = (kind, who, value) => Messages?.Say.NpcChange(kind, who, value);
        npcSeams.Casting = () => Deeds!.Casting;
        npcSeams.PoisonShown = who => Messages?.Send(Messages.Say.Event(WW.Core.Events.EventLine.PoisonLine, who, 0));
        // the kill book's player is this machine's: single play's one player, so an award is told here (Experience.Tell's line); a session's front sets its own
        // orig: InitPlayers_ (deep6.c): gLocalPlayer = 1
        Fight.Book.LocalPlayer = LocalPlayer;
    }

    // the frame's steps (SetMonsterGraphObject_ among them), kept for the change of form's body
    private readonly FrameSteps _frameSteps;

    /// <summary>Whom a creature's friendly spell is for (<c>AllySpellAIFindTarget_</c>).</summary>
    public AllySpellTargets Allies { get; }

    /// <summary>The creatures' moves and walks in the level (<c>MonsterUpdateMON_</c>'s seams).</summary>
    public WalkCreatureSeams CreatureSeams => _creatureSeams;

    /// <summary>The members' changes of body: of form (the spells) and of robes (the sheet).</summary>
    public WalkPolymorphSeams Forms { get; private set; } = null!;

    // the trapped boxes' creatures and their start; the banishing spell's place and the group's teleport (by the
    // events' creature moves: a level without events moves nobody); the shapes' sheets and bodies (a member's change of form: its body of its form's model,
    // read for its slot). The object moves' seams, which the pulls share
    private WalkObjectMoveSeams WireTheRulesParts(WalkSpellLineSeams lineSeams, Party party)
    {
        var moves = new WalkObjectMoveSeams(_clip, _mover, () => _partySeams.Physics);
        moves.Extensions = Items.ObjectExtensions;
        SeedFromTheSave(_start);
        Items.ChestCreatures = Encounters.ChestCreature;
        Items.TrapCreatures = new TrapCreature(_roster, Animations);
        lineSeams.Encounters = Encounters;
        lineSeams.Members = party;
        lineSeams.Forms = Forms = new WalkPolymorphSeams(_roster, World, _clearSeams, m => Inventory.Members[m], _start.ItemKinds, _start.MemberModelOf)
        {
            Dismount = (rider, mount) => Deeds.Bookkeeping.Dismount(rider, mount, endWalk: false, forced: true), Redress = Dress, Follow = _frameSteps.SyncCreatureObject, EndEnchantments = m => Deeds.Enchantments.RemoveAll(m),
            GameRules = _start.GameRules,
        };
        lineSeams.Teleports = Events is { } events
            ? new GroupTeleport(_roster, slot => party[slot], Motion.BannerLeader, new WalkGroupTeleportSeams(events.Instructions._moves))
            : null;
        return moves;
    }

    // what a save or the world data holds that the rules read, put where they read it: the level's occupied slots (the events' and a pickup's), the portals, the
    // calls home and the members' home towns (Call of Home), the NPCs' status, the members' remembered spells and special operations, the spells' lights and
    // spirit eyes, the members' fight targets, dragged props and inspected traps, the dropped objects' list, an item changed in place
    // orig: LoadWorldGameData_, RestoreCurrentGame_ (segwrite.c); the globals they read
    private void SeedFromTheSave(StartingGame start)
    {
        GameRules = start.GameRules;
        Inventory.Inventory.GameRules = start.GameRules;
        Deeds.Weapons.GameRules = start.GameRules;
        ItemUse.GameRules = start.GameRules;
        Fight.Damage.GameRules = start.GameRules;
        Fight.Damage.ShowText = n => Messages?.TextLine(n);
        start.Portals?.ApplyTo(_spellWorld);
        start.NpcStatus.Take(Fight.Book.NpcStatus.Length).ToArray().CopyTo(Fight.Book.NpcStatus, 0);
        foreach (var m in start.Members)
        {
            _spellWorld.MemberHomeTown[m.Slot] = m.Record.HomeTown;
            m.SpellMemory.Take(Controls.SpellMemory[m.Slot].Length).ToArray().CopyTo(Controls.SpellMemory[m.Slot], 0);
            Controls.SpecialOperations[m.Slot] = m.SpecialOperation;
        }
        start.SpellLights.Radius.CopyTo(Motion.SpellLight, 0);
        start.SpellLights.Brightness.CopyTo(Motion.SpellBrite, 0);
        start.SpiritEye.ToArray().CopyTo(Motion.SpiritEye, 0);
        start.Held.CombatIds.ToArray().CopyTo(Motion.CombatId, 0);
        start.Held.Latched.ToArray().CopyTo(Motion.LatchedProp, 0);
        start.Held.InspectLevels.ToArray().CopyTo(Controls.InspectLevel, 0);
        start.Held.InspectTraps.ToArray().CopyTo(Controls.InspectTrap, 0);
        FightSeams.ItemList = () => Items!.World;
        ItemChanges = new ItemChanges(Inventory.Kinds, start.SpellPlaces, _roster, Party, Inventory.Maker, Deeds.Spells, Fight.Book, new WalkItemChangeSeams(Controls, () => Steered, () => LocalPlayerInPlace));
        if (Events is { } events)
        {
            events.DeedState.SeedOccupied(start.Spoke, start.Events!.Occupied);
            Items.Occupied = (events.DeedState.Occupied, start.Spoke * WW.Core.Events.EventDeedState.SlotsPerSpoke);
        }
    }

    /// <summary>The portals and calls home as the spells hold them now (what the world data keeps).</summary>
    public WW.Core.Fight.PortalState Portals => WW.Core.Fight.PortalState.Of(_spellWorld);

    /// <summary>
    /// Call of Home asked the level change home (<c>gGameState</c> 14): the town (<c>gTownNumber</c>) and where the party was called from (the level, the
    /// called member's <c>gPortalHome</c> and facing), the ask taken; null when none was made. The spell keeps the two globals apart from the events' ENTERTOWN,
    /// which sets the same pair: the walk routes both into one level change.
    /// </summary>
    // orig: PlayDeep6_ (deep6.c): the world's loop ends on gGameState 14 and ReturnToTown_ (d6spoke.c) takes the party to gTownNumber
    public (int Town, RuleSets.HomeReturn From)? TakeCallOfHome()
    {
        const int GoHome = 14, AngleMask = 0x3FF;
        if (_spellWorld.GameState != GoHome)
        {
            return null;
        }
        _spellWorld.GameState = 0;
        var member = _spellWorld.CalledHome is >= 0 and < CreatureTable.PartySlots ? _spellWorld.CalledHome : World.Party[0];
        var at = _spellWorld.PortalHome[member];
        var place = new Screens.EntryPlace((int)at.X, (int)at.Y, (int)at.Z, (int)_roster[member].Angles.Y & AngleMask);
        return (_spellWorld.TownNumber, new RuleSets.HomeReturn(_spellWorld.Spoke, place));
    }

    /// <summary>The calls home are used up (Fixed 76: the return trip was made): no member may return (<c>gPortalHRet</c> 0).</summary>
    // new: not in the original, whose gPortalHRet nothing reads
    public void UseUpCallsHome()
    {
        Array.Clear(_spellWorld.PortalHomeReturn);
        _spellWorld.CalledHome = -1;
    }

    /// <summary>An item changing kind where it lies (an event's item conversion).</summary>
    // orig: ProcMsgI2ITEM_ (network.c)
    public ItemChanges ItemChanges { get; private set; } = null!;

    // where a dropped item's sweep ends: the world's clip with the start lifted by 256, not sliding, the end put on the ground (WorldItems.Put)
    // orig: PutItemInTheWorld_ (treasure.c); its collide_seg2world_ call passes ecx 0 and 1 and 256.0 on the stack
    private Vec3 ItemSweep(Vec3 from, Vec3 to) => _clip.Clip(from, to, slides: false, stepUp: ItemSweepLift, _mover.ClipOptionsNow, forceGround: true).End;

    private const float ItemSweepLift = 256f;

    // a held body's or prop's pull, over the walk's push list, the steered member and the props' type bytes +0x22
    private LatchPulls Pulls(StartingGame start, WalkObjectMoveSeams moves) =>
        new(_roster, World, _mover.PushList, () => Steered, moves) { PropKind3 = slot => start.Props.TryGetValue(slot, out var prop) ? prop.Kind3 : (byte)0 };
}
