using WW.Core.Composition;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Walk;

// new: the town per seat: in a session each seat's player has its own town (its roster, its
// shops' files, its inn of one member), enters the world from it and goes back to it on its own; the world runs while any player is in it (the host's player
// too may be in its town, D2), is written and set aside when the last leaves, and is built again by the next to enter. No original counterpart as one
// object: the original ran each player's town on that player's machine (deep6.c's PlayDeep6_ loop) and the world on the controller's.
public sealed partial class WalkGame
{
    // the place the level was last entered by from a town (gSpokeEntryNum's place on the controller): a player entering later is set around it; null after a
    // load or a level change, where the first member's place stands in for it
    private EntryPlace? _worldEntry;

    // the world was written and set aside: every player left it (its next entry builds it again from the written segment)
    private bool _worldSetAside;

    // A brand new session has an unused host front until the first gate entry.
    // The working folder is authoritative before that entry and after the last exit.
    /// <summary>No expedition is active. The stored world can be used for a town checkpoint.</summary>
    public bool WorldSetAside => _worldSetAside;

    // the strings of the entry's refusals: "%s Is Dead~Play A Healthy Character", "Network Error~%s Unable To Join"
    private const int DeadText = 5045, RefusedText = 5046;

    // the game state ReturnToTown_ is given when a player leaves the world by its quit (gGameState 14 in a network game)
    private const int QuitState = 14;

    /// <summary>
    /// A seat for another player in its own town (D3 of the note): the town's screens over the player's own roster and shops' files, its inn taking one
    /// member (D4); its gate takes the member into the world (<see cref="Frames"/>). The first seat starts the session.
    /// </summary>
    /// <param name="town">The player's town (its roster, its shops' files and generator).</param>
    public WalkSeat AddSeat(TownGame town)
    {
        StartSession();
        var seat = new WalkSeat(_seats.Count, []) { Town = town, InTown = true };
        (town.MultiPlayer, town.LocalPlayer) = (true, seat.Player);
        town.LegacySessionRules = _legacySessionRules;
        if (!_legacySessionItems)
        {
            town.JoinPouches(Folder.Extras.Pouches);
        }
        // a new adventure's guide greets the player at its own inn's door, as the host's (v18i: only the host's town had it)
        town.GarethGreeting |= NewAdventure;
        ShareTheRules(town);                                    // one world, one rule set (D14): the player's town plays the session's
        if (town.Hub is null && town.Inn is null)
        {
            town.OpenHub(town.Town);
        }
        _seats.Add(seat);
        Reseat();
        return seat;
    }

    // each seat's members as the world's creatures name their players (in a session); the interfaces made again with the seats' owners
    private void Reseat()
    {
        if (_world.InSession)
        {
            _seats.ForEach(s => s.Members = [.. _world.World.Party.Where(m => _world.Creatures[m].Player == s.Player)]);
        }
        _seats.ForEach(s => s.Interface = null);
    }

    // a frame of the seat in play while its player is in its own town: its town's screens, its own; a gate it left by takes its member into the world. The
    // leader's frame steps the world first while another player is in it (the host's world runs on, D2)
    // orig: PlayDeep6_ (deep6.c) on the player's machine: its town's states (2, 3, the buildings); case 4 with gMultiPlayer: Deep6PreSpoke_
    private FrameOutput TownSeatFrame(TownGame town, FrameInput input)
    {
        if (_seat.Leads && !_worldSetAside && _world.AnyoneInTheWorld)
        {
            if (!_loadWaits)
            {
                _clockMs += input.ElapsedMilliseconds;
                _world.ControllerTurn((int)input.ElapsedMilliseconds);
            }
            // Guests outside can change levels while the host keeps using its town screen.
            ChangeSegmentIfAsked();
        }
        // the column shows every player's member (v18i): the pointer read as the town's screens lay out the player's own, the frame with every row
        var (x, y) = _seat.Column.ToTown(input.MouseX, input.MouseY);
        var screen = town.Turn(x, y, input.Pointer, input.ElapsedMilliseconds, Typed(input));
        var (party, names) = ColumnOf(_seat);
        screen = _seat.Column.Frame(screen, names);
        var output = new FrameOutput(input.FrameNumber, 0, WalkCursor, default) { Screen = screen, Party = party, Ended = town.Quit };
        if (town.Gate is { } gate)
        {
            EnterFromItsTown(_seat, town, gate.Spoke, gate.Entry);
        }
        return output;
    }

    // the seat's player leaves its town by a gate: its first member (the inn's one) goes into the world, refused while it is not alive or the party has no
    // room; the world built again from its written level when no player is in it
    // orig: Deep6PreSpoke_ (deep6.c): gLocalI[0]; its life word (+412) not 0 gives spokestr[45] and the hub; NetMsg_ADDPC_ refused gives spokestr[46]
    // DIVERGENCE (D2 of the note, decided): no wait under 5033 for the controller: the host's world takes the player whatever the host's own player does
    private void EnterFromItsTown(WalkSeat seat, TownGame town, int spoke, int entryNumber)
    {
        if (town.Party.Count == 0 || town.Party.Records[town.Party.Order[0]] is not { } member)
        {
            // Deep6Spoke_ finds no member of this player (gPCidx -1): ReturnParty_(14), the hub again
            town.OpenHub(town.Town);
            return;
        }
        if (member.Petrified != 0)
        {
            Refuse(town, DeadText, member.NameText);
            return;
        }
        if (_worldSetAside || !_world.AnyoneInTheWorld)
        {
            EnterTheWorldAgain(seat, town, spoke, TownGates.Place(spoke, entryNumber, default));
            return;
        }
        var slot = _world.FreeSlot;
        var entry = _worldEntry ?? (spoke == _start.Spoke ? TownGates.Place(spoke, entryNumber, FirstMemberPlace()) : FirstMemberPlace());
        if (slot < 0 || _walkStart.MemberFromTown is not { } fromTown)
        {
            Refuse(town, RefusedText, member.NameText);
            return;
        }
        var (fresh, model) = fromTown(town.Roster.RecordOf(member), slot);
        if (_world.Join(fresh, seat.Player, entry) is not { } front)
        {
            Refuse(town, RefusedText, member.NameText);
            return;
        }
        town.Leave();
        _walkStart = _walkStart with { MemberModels = [.. _walkStart.MemberModels.Select((name, s) => s == slot ? model : name)] };
        NameTheSlot(slot, member.NameText);
        SaveFollowsTheParty(Content.Saves.SaveGameReader.MemberOf(town.Roster.RecordOf(member), slot));
        Entered(seat, front);
        // the scenes made again for the member's model, in the names the frames were sent with (a model keeps its id: v19c), every seat's too
        _scene = SceneForLevel(_walkStart, _scene.Names);
        _seats.ForEach(s => s.Scene = null);
    }

    // the joining member's name in its slot of the names the world's texts read (its portrait's name, its lines' speaker, the messages that name it): the
    // start's names are the save's party's; the one array the world shares is written, as the original's pc +8 is the member's own record
    // new: v17b's two-copy check found a joined member named "member 1" on every screen
    private void NameTheSlot(int slot, string name)
    {
        if (_start.Texts?.MemberNames is string[] names && slot < names.Length)
        {
            names[slot] = name;
        }
    }

    // the entry refused: the warning over the player's hub
    private void Refuse(TownGame town, int text, string name)
    {
        town.OpenHub(town.Town);
        town.Ask(TownHubTexts.With(_start.Texts?.Strings.Text(text) ?? $"string {text}", name), false, _ => { });
    }

    // the place of the first member in the world, where a level entered by no town gate (a load, a level change) has no entry of its own
    // new: stands in for GetEntryPosition_'s entry, which the original's controller always had from its own way in
    private EntryPlace FirstMemberPlace()
    {
        var p = _world.Creatures[_world.World.Party[0]].Position;
        return new EntryPlace((int)p.X, (int)p.Y, (int)p.Z, 0);
    }

    // the seat's player is in the world with its front
    private void Entered(WalkSeat seat, PlayerFront front)
    {
        (seat.Front, seat.Steered, seat.InTown, seat.Graves) = (front, front.Steered, false, null);
        seat.WorldChanged();
        Reseat();
    }

    // Both entry paths restore the same world data. Only a session needs a new player front before UseWorld.
    private WalkWorld BuildTownEntry(WalkStart placed, EntryPlace entry)
    {
        var before = _world;
        _walkStart = placed;
        _start = placed.Game with { GameRules = before.GameRules };
        _levelSegment = placed.Save?.Segment;
        var world = Built(NewWorld(_start with { FollowsAnotherWorld = true }, placed.Level), placed);
        if (!world.EnterFromTown(entry))
        {
            TownAsked.Add("no room for the party at the entry");
        }
        KeepAndStart(world, before);
        return world;
    }

    // the level written when the last player left is built again for the player entering it (its gate's level), its town's party the level's party, the
    // session started over it with that player's front
    // orig: PlayDeep6_ (deep6.c) case 4, Deep6Spoke_ (d6spoke.c): the level's segment as the controller wrote it (D6SEGnn.GAM)
    private void EnterTheWorldAgain(WalkSeat seat, TownGame town, int spoke, EntryPlace entry)
    {
        var before = _world;
        var placed = NewGameWorld.FromTown(town, spoke, Folder, before.RandomSeed);
        town.Leave();
        var world = BuildTownEntry(placed, entry);
        var front = world.ResumeSession(before, seat.Player);
        UseWorld(world, placed);
        LevelTargetsChanged();
        _seats.ForEach(s => s.Front = null);
        (_worldEntry, _worldSetAside) = (entry, false);
        Entered(seat, front);
        WorldEntered?.Invoke(_world);
    }

    // the seat's player leaves the world for its town (its quit, state 14; its party's end, 18): its members' records to its roster and its town's hub (or
    // the graveyard), the members out of the world; the world written and set aside when no player is left in it
    // orig: ReturnToTown_ (d6spoke.c) on the player's machine: NewPLoc_(3), NetMsg_PEXIT_, ReturnParty_
    // the controller's ProcMsgPEXIT_ is WalkWorld.Leave
    private void SeatLeaves(WalkSeat seat, int state, int? townNumber = null)
    {
        _world.Events?.DeedState.TakeTown(seat.Player, out _);
        seat.ReturnHeldItem();
        var front = seat.Front!;
        var members = _world.World.Party.Where(m => _world.Creatures[m].Player == front.Player).ToArray();
        _world.Npcs.FinishGifts(members);
        Array.ForEach(members, _world.Items.Experience.Award);
        EndEnchantments(members);
        var records = RecordsFor(front.Player, PartyRecords());
        _world.Leave(front);
        SaveFollowsTheParty();
        if (seat.Town is { } town)
        {
            town.Return(records, townNumber ?? town.Town, state, town.Random.Seed);
        }
        (seat.InTown, seat.Sheet, seat.Question) = (true, null, null);
        seat.WorldChanged();
        Reseat();
        if (!_world.AnyoneInTheWorld)
        {
            SetTheWorldAside();
        }
    }

    // Gate scripts can run in the world update or during another player's input.
    // Only change the roster after the temporary player front has been restored.
    private void ReturnGateUsers()
    {
        if (!_world.InSession || _world.Events?.DeedState is not { } deed)
        {
            return;
        }
        foreach (var seat in _seats)
        {
            if (deed.TakeTown(seat.Player, out var town) && seat.Front is { LeftTheWorld: false })
            {
                SeatLeaves(seat, TownReturn.EnterTownState, town);
            }
        }
    }

    // A single player's town return or a level-wide request.
    private void LeaveForTown(Core.Events.EventDeedState deed)
    {
        if (_world.InSession)
        {
            LeaveAskedInSession(deed);
        }
        else if (_home is not null)
        {
            ReturnHome(deed.TownNumber, TownReturn.EnterTownState);
            deed.GameState = (int)GameStage.TownHub;
        }
        else if (_walkStart.Town is { } content)
        {
            PutMapAway();
            EnterTown(content, deed);
        }
    }

    // A level-wide request without a member still belongs to the controller.
    // orig: PlayDeep6_ (deep6.c): gGameState 14 on the controller runs its own ReturnToTown_ (d6spoke.c)
    private void LeaveAskedInSession(Core.Events.EventDeedState deed)
    {
        if (_seats[0].Front is { LeftTheWorld: false })
        {
            SeatLeaves(_seats[0], TownReturn.EnterTownState, deed.TownNumber);
        }
        deed.GameState = (int)GameStage.TownHub;
    }

    // the save the walk holds (what a level change and the records read the members from) follows the party: a member who entered is added, one who left goes
    private void SaveFollowsTheParty(Content.Saves.SavedMember? entered = null)
    {
        if (_walkStart.Save is not { } save)
        {
            return;
        }
        var party = _world.World.Party;
        var members = save.Members.Where(m => party.Contains(m.Slot) && m.Slot != entered?.Slot).ToList();
        if (entered is not null)
        {
            members.Add(entered);
        }
        _walkStart = _walkStart with { Save = save with { Members = members, PartySlots = [.. party] } };
    }

    // every player left the world: the level and the world's data written into the host's working files, as single play writes them on going to town
    // orig: ReturnToTown_ (d6spoke.c) on the controller: SegWrite_Segment_ and SaveWorldGameData_ (the controller leaves last)
    private void SetTheWorldAside()
    {
        WriteLevel(_start.Spoke);
        _worldSetAside = true;
    }
}
