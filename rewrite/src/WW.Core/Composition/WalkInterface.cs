using WW.Core.Creatures;
using WW.Core.Characters;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Physics;
using WW.Core.Screens;
using WW.Core.Sound;

namespace WW.Core.Composition;

/// <summary>
/// The world screen's interface in the walk: <see cref="WorldInterface"/>'s rules over the walk's party, with <see cref="ModeBalls"/> for the mode balls
/// and the use and spell lists. It answers the interface's questions from the walk's creatures and records, and carries its commands to the walk's rules. A
/// screen the walk does not have (the save screen, the options, the map, the drag of a member) is a labelled stand-in that does nothing and is named in
/// <see cref="Asked"/>. The member's sheet goes to <see cref="SheetOpened"/>.
/// </summary>
// new: the composition of MovementLoop_'s interface (d6spoke.c) over the walk; replaces the walk's stand-in keys for the fight mode, the readied item and the answers
public sealed class WalkInterface : IWorldParty, IWorldInterfaceSeams, IModeFacts, IModeSeams, ITalkSeams, ITrapScreenSeams, Events.IRosterActionSeams
{
    // ProcessRosterAction_'s ProcessAction_ call passes the refusal flag 1.
    private const int RosterHow = 1;
    private const int QuitQuestionText = 5003;
    // the refusal of another player's member (no line; the original's refusals are 2 and 3)
    private const int NotOwned = 4;
    private readonly WalkWorld _world;
    private readonly StartingGame _start;
    private readonly ItemUse _use;

    /// <summary>The interface of a started walk, with a layout.</summary>
    public WalkInterface(WalkWorld world, StartingGame start, IWorldLayout layout)
    {
        _world = world;
        _start = start;
        _use = world.ItemUse;
        Modes = new ModeBalls(world.Controls, world.Motion.PanelDirty, this, this) { GameRules = world.GameRules };
        if (world.Clicks is { } clicks)
        {
            clicks.Chests.Modes = Modes;
        }
        Screen = new WorldInterface(this, world.Controls.Modes, start.Steered, this, layout, world.SoundCues)
        {
            Arrows = world.MoveArrows, Pitch = member => world.Motion.CameraRotation[member].X, ArrowPressed = arrow => world.Mouse.ArrowPressed(arrow),
            SafeModeOverride = () => world.Controls.SafeModeOverride, LookHolds = () => world.Mouse.Frozen,
        };
        // the talk's text request runs the world loop's turns while the steered member talks
        Screen.Talk = new TalkRequest(Screen, world.Lexicon, world.Controls, world.Motion.PanelDirty, this);
        // the trap screen runs them while the steered member stands in the inspect mode
        Screen.Trap = new TrapRequest(Screen, world.Controls, world.Motion.PanelDirty, world.Random, this);
    }

    /// <summary>The options bar's screens (the save screen, the yes/no question, the end of the game); null in a walk without them.</summary>
    public ISystemOptionSeams? Options { get; set; }

    /// <summary>What the host's last picture had under the cursor (<c>gTargetId</c>), which a click in the view acts on; set by the game each frame.</summary>
    public uint ViewTarget { get; set; }

    // Keep an explicitly chosen listener local to this player's talk screen.
    // A replacement in the same slot must never receive the next line.
    private (int Member, int Slot, WorldObject Body)? _listener;

    /// <summary>Address the next talk to a particular NPC, even if a different one is nearer.</summary>
    public void Address(int member, int slot) => _listener = (member, slot, _world.World.CreatureObjects[slot]);

    /// <summary>The interface's rules.</summary>
    public WorldInterface Screen { get; }

    /// <summary>The mode balls' rules and the members' spell lists.</summary>
    public ModeBalls Modes { get; }

    /// <summary>What the interface asked of screens the walk does not have, by name.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>A member's sheet is to be opened at a book, with what runs when it closes; null in a walk without the sheet (then it closes at once).</summary>
    public Action<int, int, Action?>? SheetOpened { get; set; }

    /// <summary>
    /// The members this interface's player may steer (a seat's own); every member in single play. Another
    /// player's member is refused as a member who cannot be selected, without a line.
    /// </summary>
    // new: the original's owner test of a member (gPCInfo's player, PCPlayerID_) as the seat's; single play owns every member
    public Func<int, bool> Steerable { get; set; } = _ => true;

    /// <summary>
    /// A seat that does not lead the party steers its own member here instead of the world's (<see cref="WalkWorld.SetSteered"/> stays the leader's); null for
    /// the leader's interface and in single play.
    /// </summary>
    // new: a seat's own steered member (round R1); the world's half of SetPCAOP_ moves the party's leader and view, which only the leader's seat does
    public Action<int>? SeatSteer { get; set; }

    // ---- IWorldParty ----

    /// <inheritdoc/>
    public int Count => _world.World.Party.Count;

    /// <inheritdoc/>
    public int Member(int place) => _world.World.Party[place];

    /// <inheritdoc/>
    public bool InPlay(int member) => _world.Creatures[member].InUse != 0;

    /// <inheritdoc/>
    /// <remarks>Single play: every member is played on this machine.</remarks>
    public bool CanStepTo(int member)
    {
        var c = _world.Creatures[member];
        return Steerable(member) && c.InUse != 0 && c.DeathState == 0 && c.Afflictions[Affliction.Charmed] == 0 && c.Afflictions[Affliction.Insane] == 0 && c.Action <= CreatureAction.Walking;
    }

    /// <inheritdoc/>
    // orig: SelectNewPC_ (d6spoke.c): combatstr 150 (charmed) or 154 (insane) with the member's name, CombatMessage_
    public int SelectRefusal(int member)
    {
        if (!Steerable(member))
        {
            return NotOwned;
        }
        var c = _world.Creatures[member];
        var refusal = c.Afflictions[Affliction.Charmed] != 0 ? 2 : c.Afflictions[Affliction.Insane] != 0 ? 3 : 0;
        if (refusal != 0)
        {
            _world.Messages?.Send([_world.Messages.Say.Refusal(member, refusal == 2)]);
        }
        return refusal;
    }

    /// <inheritdoc/>
    public bool Transformed(int member) => _world.Creatures[member].Kind != 0;

    /// <inheritdoc/>
    public bool HasSorcery(int member) => _world.Inventory.Members[member] is { } m && m.MaxMana.Any(mana => mana > 0);

    /// <inheritdoc/>
    /// <remarks>The original reply buttons supply the waiting question's answers (SetReplyButts_); the trade has no list of lines (the shop mode's parchment).</remarks>
    public IReadOnlyList<string>? Answers(int member) => _world.Npcs.Replies is { } r && r.Member == member ? r.Answers : null;

    // ---- IWorldInterfaceSeams ----

    /// <inheritdoc/>
    public void Mode(int member, int mode) => Modes.Press(member, mode);

    /// <inheritdoc/>
    // orig: MovementLoop_ (d6spoke.c); the scroll group's switch by the ready mode
    public void ScrollList(int member, int step)
    {
        if (_world.Npcs.Replies is { } r && r.Member == member)
        {
            // orig: MovementLoop_ (d6spoke.c): with a reply waiting the scroll buttons advance the lexicon's list (AdvancePCLexicon_); the
            // reply list itself has no paging (SetReplyButts_ lists at most eight from PCReply +8, which only ProcMsgRLOCK_ and ShopMsgStartDialog_ write: 0)
            _world.Lexicon.Advance(member, step > 0 ? 1 : -1);
            return;
        }
        switch (_world.Controls.Modes[member])
        {
            case ModeBalls.FightMode:
                // the scroll buttons in the fight mode swap the weapons in the two hands
                _world.Deeds.Weapons.RequestSwap(member);
                break;
            case ModeBalls.SpellMode:
                Modes.AdvanceSpellMemory(member, step);
                break;
            case ModeBalls.UseMode:
            case ModeBalls.UseAllMode:
                Modes.ScrollUse(member, step);
                break;
            case ModeBalls.ShopMode:
                // orig: ScrollShopOption_ (d6spoke.c); gLexiClear and gPartyU set (the panel is cleared and redrawn)
                _world.Npcs.TradeList.Scroll(member, step);
                _world.Controls.PanelClear = 1;
                break;
        }
    }

    /// <inheritdoc/>
    public void PickList(int member, int list)
    {
        if (_world.Controls.Modes[member] == ModeBalls.ShopMode)
        {
            // orig: MovementLoop_ (d6spoke.c): the repeat buttons of the shop mode set the list byte (+0x2761), gShopItemIDX 0, ScrollShopOption_ 0
            _world.Npcs.TradeList.Choose(member, list);
            _world.Controls.PanelClear = 1;
            return;
        }
        Modes.PickList(member, list);
    }

    /// <inheritdoc/>
    /// <remarks>The options (52) are the host's own settings; without the game's screens (<see cref="Options"/>) the option is only named.</remarks>
    // orig: ExecSystemOption_ (d6spoke.c); C# (SystemOptions.Run)
    public void Option(int member, int value)
    {
        if (Options is { } options)
        {
            SystemOptions.Run(value, _start.Texts?.Strings.Text(QuitQuestionText) ?? "", options, _world.InSession);
            return;
        }
        Asked.Add($"option {value}");
    }

    /// <inheritdoc/>
    // orig: SetPCAOP_ (d6spoke.c); its world half: C# (WalkWorld.SetSteered)
    public void Steer(int member)
    {
        if (SeatSteer is { } seat)
        {
            seat(member);
            return;
        }
        _world.SetSteered(member);
        // the lexicon's rules read the steered member too
        _world.LexiconWorld.Steered = member;
    }

    /// <summary>The pass key was pressed (<c>gPCPassFlag</c>): the next end of the world screen's turn passes the steered member's turn.</summary>
    // orig: Cmd_Pass_ (cmd.c), _gPCPassFlag (d6glob.c); set in the world screen while no text is typed
    public bool PassAsked { get; set; }

    /// <summary>No hot key's mode is asked.</summary>
    public const int NoHotKeyMode = -1;

    /// <summary>
    /// The mode ball a hot key asked for (<c>hotkeyMODE</c>), taken at the end of the world screen's turn; <see cref="NoHotKeyMode"/> none. The talk keeps its own
    /// (<see cref="TalkRequest.HotMode"/>): the original's one variable, set and taken within one turn of either loop.
    /// </summary>
    // orig: _hotkeyMODE (d6spoke.c); set by the hot keys' commands (cmd.c)
    public int HotKeyMode { get; set; } = NoHotKeyMode;

    // the screen steers a member (SetPCAOP_, both halves); the member steered after it
    private int SteerAndTell(int member)
    {
        Screen.SteerTo(member);
        return _world.Steered;
    }

    /// <summary>
    /// The end of the world screen's turn: in the fight's ramp, once the steered member waits for its turn (its order given), or when it is dying, the steering
    /// passes to the next member of the turn order (<see cref="PartyMovement.TurnOrder.NextToSteer"/>), as a selection would (<c>SetPCAOP_</c>, both halves).
    /// </summary>
    // orig: MovementLoop_ (d6spoke.c); as the original behaves, single play's path; NextPCAOPNextOrder_ and its SetPCAOP_
    // orig: PassPCTurn_ (d6spoke.c); before it, on the pass key's flag: C# (TurnOrder.Pass)
    // orig: CheckHOTMODE_ (d6spoke.c); after it, the hot key's mode
    // orig: Deep6Spoke_ (d6spoke.c); its loop's test of gPCReadyMode 0x24 before DisarmTrapLoop_
    public void EndTurn()
    {
        AutomaticTurnFrom = -1;
        if (PassAsked)
        {
            PassAsked = false;
            // a session's seat passes only among its own members (v17b: a player's pass key steered the host's member)
            _world.TurnOrder.Pass(_world.Steered, _world.World.Party, _world.Creatures, _world.Simulation.Ramping, _world.Motion, SteerAndTell, Steerable);
        }
        var steered = _world.Steered;
        var c = _world.Creatures[steered];
        if ((_world.Simulation.Ramping && c.Action == CreatureAction.Waiting) || c.DeathState != 0)
        {
            var next = _world.TurnOrder.NextToSteer(steered, Count, _world.Creatures, Steerable);
            if (next >= 0)
            {
                Screen.SteerTo(next);
                if (c.DeathState == 0 && _world.Steered == next) AutomaticTurnFrom = steered;
            }
        }
        TakeHotKeyMode();
        if (_listener is { } listener && (listener.Member != _world.Steered || _world.Controls.Modes[listener.Member] != WorldInterface.TalkMode))
            _listener = null;
        // Deep6Spoke_'s next pass calls DisarmTrapLoop_ when the steered member's mode is the inspect mode (set by a click's examination this turn): the
        // screen's entry, before the next world frame
        if (Screen.Trap is { Open: false } trap && _world.Controls.Modes[_world.Steered] == PartyControls.InspectMode)
        {
            trap.Enter(_world.Steered);
        }
    }

    /// <summary>The living member whose recovery passed control to the next member this turn.</summary>
    public int AutomaticTurnFrom { get; private set; } = -1;

    // a hot key's mode is taken as the mode ball's, when the steered member is in use and alive
    // orig: CheckHOTMODE_ (d6spoke.c); as the original behaves (+8 and +0x20A); MovementLoop_ calls it after the steering's step
    // (SB_FreeTag_ before it is the tooltip's)
    private void TakeHotKeyMode()
    {
        if (HotKeyMode == NoHotKeyMode)
        {
            return;
        }
        var mode = HotKeyMode;
        HotKeyMode = NoHotKeyMode;
        if (CanTakeMode(_world.Steered))
        {
            Modes.Press(_world.Steered, mode);
        }
    }

    /// <inheritdoc/>
    /// <remarks>The world's (<see cref="WalkWorld.ClearActions"/>).</remarks>
    // orig: ClearActionQ_ (d6spoke.c); C# (WalkWorld.ClearActions)
    public void ClearActions(int member) => _world.ClearActions(member);

    /// <inheritdoc/>
    public void Sheet(int member, int book) => Sheet(member, book, null);

    /// <inheritdoc/>
    // orig: DragPC_ (d6spoke.c): gPartyI shifted between the places; the world's other copies of the order follow
    public void MoveMember(int from, int to) => _world.ReorderParty(from, to);

    /// <inheritdoc/>
    // orig: ProcessLexicon_ (d6spoke.c) -> NPCOpReply_ (npc.c) for an answer; in the talk mode MarkLexiWord_ (the keyword said)
    public void Answer(int member, int answer) => _world.Npcs.Pick(answer);

    /// <inheritdoc/>
    // orig: ScrollCamUD_ (d6spoke.c); its entry: a held look lets go of the cursor (SetActionCursor_'s picture is the host's), the grab is taken
    public void TiltCamera(int member)
    {
        _world.Mouse.LetGoForSlider();
        Screen.Arrows.Take(member, Screen.LastPointer.Y);
    }

    /// <inheritdoc/>
    // orig: ClearTarget_ (d6spoke.c); C# (Simulation.ClearTarget)
    public void ClearTarget() => _world.Simulation.ClearTarget();

    /// <summary>The walk's state as the pointer rules read it (the game sets it; the roster's action reads the readied spell and item through it).</summary>
    public Interface.IPointerFacts? PointerFacts { get; set; }

    /// <inheritdoc/>
    // orig: ProcessRosterAction_ (d6spoke.c); C# (RosterAction.Act)
    public void RosterAction(int member, int target)
    {
        if (PointerFacts is { } facts)
        {
            Events.RosterAction.Act(facts, this, member, target);
        }
    }

    /// <inheritdoc/>
    public int Group(int member) => _world.Creatures[member].Group;

    /// <inheritdoc/>
    // orig: DeltaVec_ (deep6.c); CameraHit_ (collide.c)
    // ProcessRosterAction_ measures distance between the creatures, but traces sight between their collision bases (GRAPHOBJ +0x50).
    public (float Distance, bool Blocked) Apart(int from, int to)
    {
        var d = Collision.VectorMath.Delta(_world.Creatures[from].Position, _world.Creatures[to].Position);
        var bodies = _world.World.CreatureObjects;
        var blocked = _world.PartySightBlocked(bodies[from].CollisionBase, bodies[to].CollisionBase);
        return ((float)X87.Sqrt(Collision.VectorMath.Dot(d, d)), blocked);
    }

    /// <inheritdoc/>
    public void Click(int member, uint target) => _world.Clicks?.Click(member, target, RosterHow);

    /// <summary>
    /// One pass of the tilt slider's loop in place of the world loop's turn: the world's frame without steering, the target let go, the thumb follows the pointer
    /// while the button is held and sets the member's pitch, the fields registered again. The pass with the button up is the last; the target is let go again.
    /// </summary>
    /// <param name="pointer">The pointer of the frame.</param>
    /// <param name="frameMs">The frame's whole milliseconds.</param>
    // orig: ScrollCamUD_ (d6spoke.c); its loop, as the original behaves (the drawing calls, DrawCompass_ and D6UpdateWorldView_, are the host's)
    public void TiltTurn(ScreenPointer pointer, int frameMs)
    {
        var member = Screen.Arrows.Tilting ?? Screen.Steered;
        _world.LoopTurn(frameMs);
        _world.Simulation.ClearTarget();
        var pitch = Screen.Arrows.Drag(pointer.Y, (pointer.Buttons & ScreenButtons.LeftHeld) != 0);
        if (_world.GameRules.IsOn(RuleSets.RuleSwitches.ViewStopsShortOfVertical))
        {
            // new: switch V-pitch (Fixed): the slider's tilt stops where the look's does
            pitch = PartyMovement.PartySteering.WithinFixedLimit(pitch);
        }
        _world.Motion.CameraRotation[member] = _world.Motion.CameraRotation[member] with { X = pitch };
        Screen.Register();
        if (Screen.Arrows.Tilting is null)
        {
            _world.Simulation.ClearTarget();
        }
    }

    /// <inheritdoc/>
    // orig: Audio__WavePlay_ (audioc.c); sfxHandle[22]
    public void Refuse() => _world.SoundCues.Play(InterfaceSounds.Refuse);

    // ---- ITalkSeams ----

    /// <inheritdoc/>
    // orig: SendTalk_ (d6spoke.c); C# (WalkNpcTalk.SendTalk)
    public void Say(int member)
    {
        if (_listener is not { } npc)
        {
            _world.Npcs.SendTalk(member, _world.Lexicon);
            return;
        }
        if (member != npc.Member || _world.World.CreatureObjects.GetValueOrDefault(npc.Slot) != npc.Body ||
            npc.Body.Creature is not { DeathState: 0 } || Apart(member, npc.Slot) is { Blocked: true } or { Distance: > WalkNpcTalk.NearRange })
        {
            Refuse();
            return;
        }
        _world.Npcs.SendTalk(member, _world.Lexicon, npc.Slot);
    }

    /// <inheritdoc/>
    // orig: ProcessAction_ (d6spoke.c) with gTargetId: the walk's click rules
    public void ClickView(int member)
    {
        if (ViewTarget != 0)
        {
            _listener = null;
            _world.Clicks?.Click(ViewTarget);
        }
    }

    /// <inheritdoc/>
    public bool CanAct(int member) => _world.Creatures[member].DeathState == 0;

    /// <inheritdoc/>
    public bool CanTakeMode(int member) => _world.Creatures[member].InUse != 0 && _world.Creatures[member].DeathState == 0;

    /// <inheritdoc/>
    // orig: SetMonsterWait_ (d6spoke.c); C# (FightRules.SetDisarmWait)
    public void EndDisarming(int member, int sequence) => _world.Fight.Rules.SetDisarmWait(member, sequence);

    // ---- ITrapScreenSeams ----

    /// <inheritdoc/>
    public bool AlreadyOpened(int tag) => _world.InSession && !_world.Items.Rules.IsActive(tag);

    /// <inheritdoc/>
    // orig: DisarmSkill_ (traps.c); C# (TrapRules.DisarmChance)
    public int DisarmChance(int member, int level) => _world.Items.Rules.DisarmChance(member, level);

    /// <inheritdoc/>
    // orig: ClassExpLevel_ (pccreate.c); C# (CharacterSheet.ClassLevel) with kind 8
    public (int Strength, int ClassCode, int MageLevel) Basher(int member) =>
        _world.Inventory.Members[member] is { } pc ? (pc.Score(Ability.Strength), pc.ClassCode, CharacterSheet.ClassLevel(pc, MageLine)) : (0, 0, 0);

    private const int MageLine = 8;

    /// <inheritdoc/>
    // orig: NetMsg_DISARMTRAP_ (network.c); C# (ItemRequests.Disarm)
    public void Send(int member, int tag, int practice, int flags) => _world.Requests.Disarm(member, tag, practice, flags);

    /// <inheritdoc/>
    // orig: NetMsg_SFX_Ex_ (network.c); the sound at the creature (type 1)
    public void Sound(int sound, int member) => _world.Sounds.Creature(sound, member);

    // ---- IModeFacts ----

    /// <inheritdoc/>
    public PartyMember Record(int member) => _world.Inventory.Members[member] ?? throw new InvalidOperationException($"member {member} has no record");

    /// <inheritdoc/>
    public Creature Creature(int member) => _world.Creatures[member];

    /// <inheritdoc/>
    public IReadOnlyList<int> UseList(PartyMember record, int list) => _use.UseList(record, list);

    /// <inheritdoc/>
    public int ItemSpell(int id) => _world.Deeds.Spells.ItemSpell(id);

    /// <inheritdoc/>
    public int Targeting(int spell) => spell >= 0 && spell < _start.Spells.Count ? _start.Spells[spell].NeedsTarget : 0;

    /// <inheritdoc/>
    public int School(int spell) => _start.Spells[spell].School;

    /// <inheritdoc/>
    public bool HasTrait(int member, int trait) => _world.Deeds.Sheet.HasTrait(member, trait);

    // ---- IModeSeams ----

    /// <inheritdoc/>
    public void Sheet(int member, int book, Action? closed)
    {
        if (SheetOpened is { } open)
        {
            open(member, book, closed);
            return;
        }
        // STAND-IN(-): without the sheet: it is closed at once
        Asked.Add($"sheet {member} book {book}");
        closed?.Invoke();
    }

    /// <inheritdoc/>
    /// <remarks>Presentation: the balls' glow and the pointer are the host's, from the ready mode.</remarks>
    public void ShowMode(int member)
    {
    }

    /// <inheritdoc/>
    /// <remarks>The map is loaded in the world (g_pJHPMap). STAND-IN(-): the sheet's map book supplies the screen.</remarks>
    public bool MapLoaded => true;

    /// <inheritdoc/>
    public void LetGoTarget(int member) => _world.LetGoTarget(member);
}
