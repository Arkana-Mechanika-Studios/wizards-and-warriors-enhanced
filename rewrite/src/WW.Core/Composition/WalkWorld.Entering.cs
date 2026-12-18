using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.World;

namespace WW.Core.Composition;

// new: a session's players entering and leaving the running world one by one: the
// controller's half of a player's entry (ProcMsgADDPC_, ProcMsgPENTRY_) and exit (ProcMsgPEXIT_), the world's frame while the host's own player is in its
// town (D2), and the session carried across a level change. Single play never comes here.
public sealed partial class WalkWorld
{
    /// <summary>
    /// A player enters the running world with one member from its town (D4): the member takes the first free party slot, its record laid in it and its body
    /// made, then comes into play around <paramref name="entry"/> (the level's entry), and the player gets its front (the one it had in this world, or a new
    /// one). Null, and the world as it was, when the party has no free slot or the member found no room at the entry (the original's refusal, string 5046).
    /// </summary>
    /// <param name="member">The member as it comes from the town (<see cref="StartingMember.FromTown"/>); its slot is chosen here.</param>
    /// <param name="player">The player's id.</param>
    /// <param name="entry">The level's entry the member is set around.</param>
    // orig: ProcMsgADDPC_ (network.c): the first free gPartyS slot, LoadNetPCToPC_ of the record, gPartyN + 1
    // orig: ProcMsgPENTRY_ (network.c): PCMonsterEntry_ for the player's members, PCEntry_QuestInit_, AssignPartyCamera_ of the player
    // orig: Deep6Spoke_ (d6spoke.c) on the player's machine: InitSpoke_'s ready mode 21; gPCaop, gCamMan and PCToCam_ on its member
    public PlayerFront? Join(StartingMember member, int player, Screens.EntryPlace entry)
    {
        StartSession();
        var slot = FreeSlot;
        var front = _fronts.FirstOrDefault(f => f.Player == player);
        if (slot < 0 || front is { LeftTheWorld: false } || (front is null && _fronts.Count >= Characters.Party.Size))
        {
            return null;
        }
        var m = member with { Slot = slot, Player = player, Record = StartCopy.Member(member.Record) };
        // the record's tables (ProcMsgADDPC_'s LoadNetPCToPC_), as the world's build fills them for a member of its start
        Party[slot] = m.Record;
        _targetFacts.Members[slot] = m.Record;
        _memberGroups[slot] = m.Group;
        _spellWorld.MemberHomeTown[slot] = m.Record.HomeTown;
        m.SpellMemory.Take(Controls.SpellMemory[slot].Length).ToArray().CopyTo(Controls.SpellMemory[slot], 0);
        Controls.SpecialOperations[slot] = m.SpecialOperation;
        _upkeep?.VampireBoon[slot] = m.VampireBoon;
        // InitSpoke_ starts in fight mode with no remembered spell.
        (Controls.Modes[slot], Controls.Data[slot], Controls.Targets[slot]) = (PartyControls.FightMode, 0, 1);
        // Closing a shop or conversation must never restore the previous occupant's ready spell.
        (Controls.KeptModes[slot], Controls.KeptData[slot], Controls.KeptTargets[slot]) = (PartyControls.FightMode, 0, 1);
        Controls.KeptSpell[slot] = PartyControls.NoData;
        // The previous occupant may have died or left in mid-action. A town record only supplies part of the creature.
        var c = _roster[slot];
        c.Clear();
        c.ShareMemberRecord(m.Record);
        // its body and model (LoadMonsterGFX_, InitPCToMonster_ through the load's member set-up) and its weapon's reach
        Forms.MemberModelLoaded(slot);
        Load.PlaceMember(m, _entry, fromOtherSegment: false);
        var weapon = c.Equipment[0];
        c.WeaponReach = weapon >= 0 && weapon < Inventory.Kinds.Count ? Inventory.Kinds[weapon].Reach : 0;
        World.Party.Add(slot);
        // v19a: the NPC talk's copy of the party's order (ReorderParty's) takes the member too, so its NPCs' farewells and lines reach it
        if (!Npcs.Npc.PartyOrder.Contains(slot))
        {
            Npcs.Npc.PartyOrder.Add(slot);
        }
        // ProcMsgPENTRY_: the player's member comes into play around the entry, in room the bodies already in play leave it: the room test compares the heights
        // they were drawn at, which in a running world are their places, a creature's its own (a level's load has drawn nothing yet: there the heights are 0,
        // EnterFromTown; a member set down at a build in this same frame has not been drawn either, but is drawn where it stands)
        // orig: AssignPartyCamera_ (d6spoke.c) on the controller; ObjectSpaceOK_ (genenc.c) reads each GRAPHOBJ's drawn height
        // (v18i: a load's heights were taken, so a player entering by the gate another had just come in by was set on its body, the two inside each other)
        MemberEntry(slot, World.Party);
        if (!PlaceAtEntry(slot, entry))
        {
            TakeOut([slot]);
            return null;
        }
        QuestStates();
        if (front is null)
        {
            front = AddPlayer(slot, player);
        }
        else
        {
            // a player back in this world: its front again, its machine started afresh on the new member (its dialog window and lexicon kept)
            Players!.Steered[_fronts.IndexOf(front)] = slot;
            Machinery(front, slot);
        }
        RestOnAPlayer();
        return front;
    }

    private bool PlaceAtEntry(int member, Screens.EntryPlace entry, int companion = -1)
    {
        var seams = new WalkPartyEntrySeams(_level, World, _roster, _mover,
            o => o.Creature is { } body ? body.Position.Y : WalkObjectSpaceSeams.InPlay(o))
        {
            InSight = companion < 0 ? null : at => !PartySightBlocked(at, World.CreatureObjects[companion].CollisionBase),
        };
        return PartyEntry.PlaceAroundEntry(_roster[member].Player, entry, [member], _roster, Motion.CameraRotation, TrigTables.Game, seams);
    }

    /// <summary>
    /// A player leaves the world (its quit or its party's end: the way back to its town): a creature after one of its members lets it go, and each member is
    /// taken out of play and out of the party; the player's front stays, out of the world. Returns the members taken out. The world rests on the first player
    /// still in it.
    /// </summary>
    // orig: ProcMsgPEXIT_ (network.c) on the controller: gMonster's +0xF0 (target) -1 and +0xEC 0 where they name one of the player's members
    // orig: PCMonsterRemove_ (monster.c) for its members in play
    // orig: ProcMsgDELPC_ (network.c) frees a member's party slot (the message is written and never sent)
    // DIVERGENCE (D21 of the design note): the slots are freed on the leave; the original keeps them, so a player who leaves and comes back fills the party
    public IReadOnlyList<int> Leave(PlayerFront front)
    {
        var members = World.Party.Where(m => _roster[m].Player == front.Player).ToArray();
        foreach (var member in members)
        {
            _roster.Shield.Members[member] = false;
            ForgetScripts(member);
            ForgetActions(member);
            ForgetAssistCredit(member);
        }
        TakeOut(members);
        front.LeftTheWorld = true;
        Players!.Steered[_fronts.IndexOf(front)] = -1;
        RestOnAPlayer();
        return members;
    }

    /// <summary>Finish pending gifts and detach the party before archiving a multiplayer level.</summary>
    public void PrepareForLevelChange()
    {
        Npcs.FinishGifts(World.Party);
        _eligibleHelpers[Spoke] = 0;
        foreach (var member in World.Party)
        {
            ForgetScripts(member);
            ForgetActions(member);
            _eligibleHelpers[Spoke] |= 1 << member;
            if (Controls.Modes[member] is Screens.ModeBalls.ShopMode or PartyControls.TalkMode or PartyControls.InspectMode)
            {
                Controls.GiveBackKeptMode(member);
            }
        }
    }

    // An archived monster remembers hits by party slot. Its contributors keep their credit
    // across trips together, but a slot released on any map can never pass it to a new owner.
    private readonly int[] _eligibleHelpers = new int[SpokeCount];

    private void ForgetAssistCredit(int member)
    {
        var keep = ~(1 << member);
        for (var level = 0; level < _eligibleHelpers.Length; level++)
            _eligibleHelpers[level] &= keep;
        for (var slot = 0; slot < _roster.Count; slot++)
            _roster[slot].Damagers &= (byte)keep;
    }

    private void RestoreAssistCredit()
    {
        var keep = (byte)_eligibleHelpers[Spoke];
        for (var slot = CreatureTable.PartySlots; slot < _roster.Count; slot++)
            _roster[slot].Damagers &= keep;
    }

    private void ForgetScripts(int member)
    {
        OnEachMachine(() => Npcs.Messages.ForgetMember(member));
        Npcs.ForgetMember(member);
        Events?.World.ForgetMember(member);
    }

    // No action or facing lock can follow a slot into another level or another player's hands.
    private void ForgetActions(int member)
    {
        _roster[member].LockedTarget = CreatureTable.NoTarget;
        Fight.Queue.ForgetMember(member, FightSeams);
        Deeds.Launcher?.ForgetMember(member);
        Effects.ForgetMember(member);
        var tag = ObjectRef.Creature(member);
        foreach (var other in World.Party)
        {
            var deed = Motion.ActionQueue[other];
            if (other == member || (deed.Action >= 0 && deed.Target == member))
            {
                Motion.ClearActions(other, World.Party, _roster);
            }
            else if (Motion.OrderTarget[other] == tag.Value)
            {
                Motion.ClearOrder(other);
            }
            if (other == member || Motion.CombatId[other] == tag.Word)
            {
                Motion.CombatId[other] = 0;
            }
        }
        for (var slot = 0; slot < _roster.Count; slot++)
        {
            var c = _roster[slot];
            if (c.Target == member)
            {
                (c.Target, c.TargetFlag) = (CreatureTable.NoTarget, 0);
            }
            if (c.LockedTarget == member)
            {
                c.LockedTarget = CreatureTable.NoTarget;
            }
        }
    }

    // members out of play (PCMonsterRemove_, a corpse too: its slot goes) and out of the party's tables
    private void TakeOut(IReadOnlyList<int> members)
    {
        foreach (var m in members)
        {
            Forms.RemoveMember(m);
            World.Party.Remove(m);
            Npcs.Npc.PartyOrder.Remove(m);      // v19a: else an NPC that greeted it measured its farewell to a body no longer in play (the host stopped)
            Party[m] = null;
            _targetFacts.Members[m] = null;
        }
    }

    /// <summary>The party slot a player entering takes: the first no member holds (<c>gPartyS</c> 0), -1 when the party is full.</summary>
    // orig: ProcMsgADDPC_ (network.c); its search of gPartyS
    public int FreeSlot => Enumerable.Range(0, CreatureTable.PartySlots).Where(s => !World.Party.Contains(s)).DefaultIfEmpty(-1).First();

    /// <summary>The safeguard of the session (<c>gSafeMode</c>), or of single play's options.</summary>
    public int SafeMode => _spellWorld.SafeMode;

    /// <summary>A player of the session has a member in the world.</summary>
    public bool AnyoneInTheWorld => _fronts.Any(f => !f.LeftTheWorld);

    // The host runs its turn directly. A guest who opened the gate first only leads while the host is away.
    private void RestOnAPlayer()
    {
        var host = _fronts.FirstOrDefault(f => f.Player == HostPlayer && !f.LeftTheWorld);
        UseFront(host ?? _fronts.FirstOrDefault(f => !f.LeftTheWorld) ?? _fronts[0]);
    }

    /// <summary>Resume the same adventure after changing maps or returning from town.</summary>
    public PlayerFront ResumeSession(WalkWorld before, int player)
    {
        // Ordinary loads also inherit some game globals, but a pending reward belongs to one session.
        Npcs.Machine.KeepGiftProgress(before.Npcs.Machine);
        return StartSession(before.InSession ? before.SafeMode : PcGuard, player);
    }

    /// <summary>
    /// A level change in a session: the session goes on over this world (built for the new level), the safeguard kept, the front in place before (the world's
    /// own) first, then every other player still in the world with its member: each player's machine moved with the controller (string 5031); the players in
    /// their towns are not touched and come in later.
    /// </summary>
    // orig: NewSpokeSegment_ (d6spoke.c) on the controller and on each player's machine in the world (SegHoldStatus: the players wait, load, go on)
    public void KeepTheSession(WalkWorld before)
    {
        if (before._front is not { } resting)
        {
            return;
        }
        // The warning belongs to the player. Keep its timer with the question that survived the load.
        Wipe = resting.Wipe;
        before._eligibleHelpers.CopyTo(_eligibleHelpers, 0);
        ResumeSession(before, resting.Player);
        before.Fight.Book.ExperienceOwed.CopyTo(Fight.Book.ExperienceOwed, 0);
        foreach (var f in before._fronts.Where(f => f != resting && !f.LeftTheWorld && World.Party.Contains(f.Steered)))
        {
            AddPlayer(f.Steered, f.Player).Wipe = f.Wipe;
        }
    }
}
