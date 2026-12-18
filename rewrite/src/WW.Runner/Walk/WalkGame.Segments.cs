using WW.Content.Saves;
using WW.Core;
using WW.Core.Creatures;
using WW.Core.Events;
using WW.Core.PartyMovement;

using WW.HostApi;

namespace WW.Runner.Walk;

// new: WalkGame's segment change: an event's LOADSEGMENT carried out at the frame's end (SegmentTransfer over the walk's levels)
public sealed partial class WalkGame
{
    // A town return takes priority over a loading screen for the departing player.
    private FrameOutput FinishWorldFrame(FrameOutput output)
    {
        if (LeaveAsked() is { } deed)
        {
            LeaveForTown(deed);
        }
        if (_seat.InTown)
        {
            return output;
        }
        ChangeSegmentIfAsked();
        return _loadWaits ? output with { Screen = LoadingScreen() } : output;
    }

    // the world loop ends when the segment asked for is not the level's; Deep6Spoke_ then moves the party into it and starts the loop again
    // orig: CheckTerminateGameLoop_ (d6spoke.c), Deep6Spoke_ (d6spoke.c): NewSpokeSegment_ when gSegLoadSeg is not gSpokeNumber
    private void ChangeSegmentIfAsked()
    {
        ReturnGateUsers();
        if (_worldSetAside)
        {
            return;
        }
        if (!_atHome && _town is null && _world.Events?.DeedState is { } deed && deed.Segment.Segment != _start.Spoke && _walkStart.Reload is not null)
        {
            if (_world.InSession)
            {
                var ready = QuietTravellers();
                if (!_loadWaits) _crossingPlayers = ready;
                else if (ready != _crossingPlayers) _crossingPlayers = 0;
            }
            // NewSpokeSegment_ shows the loading message (MessageWindow_) and presents it before the load starts: the frame that asks shows it, the next one loads
            if (ShowsLoading && !_loadWaits)
            {
                _loadWaits = true;
                return;
            }
            _loadWaits = false;
            if (_world.InSession)
            {
                _seats.ForEach(s => s.ReturnHeldItem());
                _world.PrepareForLevelChange();
            }
            var transfer = new SegmentSeams(this, deed.Segment.Bsp);
            var after = SegmentTransfer.Run(transfer, _start.Spoke, _world.Steered, deed.Segment, _world.GameRules);
            _world.RegroupAtArrival(transfer.Separated);
            if (_world.Events?.DeedState is { } arrived)
            {
                arrived.Segment = after;
            }
            ChangedLevel = _world.InSession;
            WorldEntered?.Invoke(_world);
        }
    }

    /// <summary>A segment asked for as an event's LOADSEGMENT asks it (the screens' tour: the loading message), carried out at the next frame's end.</summary>
    // orig: ExecuteEventCode_ (events.c); LOADSEGMENT's request (gSegLoadSeg and its words); C# (EventDeedState.Segment)
    public void AskSegment(int segment, int bsp, int link, int status)
    {
        if (_world.Events?.DeedState is { } deed)
        {
            deed.Segment = new Core.Events.SegmentRequest(segment, bsp, link, status, 0);
        }
    }

    /// <summary>The host presents the loading message before a level's load, as the original does (the load then takes a frame of its own, the game's rules unchanged).</summary>
    public bool ShowsLoading { get; set; }

    // the loading message was shown this frame: the next frame loads
    private bool _loadWaits;

    // the message window: the request's box with its text and no buttons
    // orig: MessageWindow_, DrawMsgReq_ (msgreq.c)
    // spokestr 5031 in the request's box and inset, upper-cased and split at '~'
    private HostApi.ScreenFrame LoadingScreen() => _seat.RequestFrame.Frame(ScreenKind.Request, 0, 0,
        [new Core.Screens.ScreenElement(0, 0, Core.Screens.ClassicRequestLayout.Window, Core.Screens.ScreenElementKind.Text, _start.Texts?.Strings.Text(LoadingText) ?? string.Empty)]);

    private const int LoadingText = 5031;

    // the level of another segment, loaded for the party already in the world: the new level from its segment where the party left it (the working files'),
    // else from the game folder's first segment, else built from its own files (LevelLoader); the members as the walk holds them now (their places already
    // relative to the interior they arrive in)
    // orig: LoadSpokeSegment_ (d6spoke.c); called by NewSpokeSegment_ with the new gSpokeNumber
    // C#: a save of the walk as it stands carries the members into the new world (WalkSave.Of), as the town's way back in carries them; the world states, the
    // clock and the party's tables are the old world's (WalkWorld.KeepAcrossTheSegment)
    private void LoadSegment(int spoke)
    {
        var before = _world;
        var save = WalkSave.Of(before, before.Steered, _walkStart.Save!, null, "", "") with
        {
            Spoke = spoke,
            Segment = Folder.ReadSegment(spoke) ?? (Folder.UseInstalledSegments ? _walkStart.FirstSegment(spoke) : null),
        };
        var loaded = _walkStart.Reload!(save);
        // the loaded start's save holds the segment a level never visited was built to (LevelLoader); what the level left keeps in memory goes with it
        save = loaded.Save ?? save;
        if (loaded.Game.FreshEntries is not null && save.Segment is { } fresh && Folder.Segment(_start.Spoke) is { } left)
        {
            save = save with { Segment = FreshSegment.Carrying(fresh, SegmentReader.Parse(left)) };
        }
        _walkStart = loaded with { SaveBytes = _walkStart.SaveBytes, Save = save };
        _start = loaded.Game with { RandomSeed = before.RandomSeed, RestoredFromSave = false, FromOtherSegment = true, FollowsAnotherWorld = true };
        _levelSegment = save.Segment;
        var world = Built(new Core.Composition.WalkWorld(_start, loaded.Level), _walkStart);
        world.KeepAcrossTheSegment(before);
        world.KeepTheSession(before);
        UseWorld(world, _walkStart);
        LevelTargetsChanged();
        // a session: every player in the world moved with it, its front the new world's; the players in their towns not touched
        _seats.ForEach(s => s.Front = s.Front is { LeftTheWorld: false } ? _world.Fronts.FirstOrDefault(f => f.Player == s.Player) : null);
        Reseat();
        _worldEntry = null;
        RecordSessionRosters(includeHost: false);
    }

    // the level written as the party leaves it: its segment kept in the working files for the way back, and the world data
    // orig: SegWrite_Segment_, SaveWorldGameData_ (segwrite.c); as ReturnHome writes them
    private void WriteLevel(int spoke)
    {
        if (_levelSegment is { } loaded)
        {
            Folder.WriteSegment(spoke, SegmentWriter.Write(LevelArchive.Segment(_world, loaded)));
        }
        Folder.WriteWorld(_world);
    }

    // the walk's world uses its town's message globals (the ids and the queue): the program's one set, which the guildmasters' talk shares; the worlds after it
    // take them from the world before (WalkWorld.KeepAcrossTheLoad)
    // orig: _gMsgMDRID, _gMsgID, _gMsgIDNPC, _npcMsgIDX (npc.c): globals; InitGM_ (guild.c), NpcInitSpoke_ (npc.c) write them
    private void ShareTheTownsMessages()
    {
        if (_home is { } home)
        {
            _world.ShareMessages(home.Messages);
        }
    }

    // the segment change's seams over the walk: the world's own parts are WalkWorld's (WalkWorld.Segments.cs), the levels' files and loads the game's
    // new: ISegmentTransferSeams over WalkGame
    private sealed class SegmentSeams(WalkGame game, int destination) : ISegmentTransferSeams
    {
        public CreatureTable Creatures => game._world.Creatures;

        public List<int> Separated { get; } = [];

        /// <remarks>
        /// C: nothing to do. <c>SetCombatCamera_</c> is called once, by the segment change, with status 0, and every reference to the camera's status
        /// (<c>g_CC_status</c>) and its players (<c>g_CC_players</c>) lies inside thirdeye.c, so the third-person fight camera is never on in the game: turning it off
        /// changes nothing that is read.
        /// </remarks>
        public void CombatViewOff(int steered)
        {
        }

        public void ForgetTargets(int member) => game._world.ForgetTargets(member);

        public void Dismount(int member, int mount) => game._world.Dismount(member, mount);

        // C: drawing: the body's helmet data and its parts' objects
        public void FreeBodyParts(int member)
        {
        }

        public void Unfile(int member) => game._world.Unfile(member);

        public void RemoveFromRegistry(int member) => game._world.RemoveFromRegistry(member);

        public int InteriorOf(int member) => game._world.InteriorOf(member);

        // the origin of the interior in that slot of the level loaded now (the old one's before the load, the new one's after)
        public Vec3? Origin(int bsp) => bsp >= 0 && bsp < game._walkStart.InteriorOrigins.Count ? game._walkStart.InteriorOrigins[bsp] : null;

        // C: the host's: the loading message and the drawing's timer thread
        public void ShowLoading()
        {
        }

        public void FlushJournals() => game.PutJournalsAway(close: false);

        public void WriteLevel(int spoke) => game.WriteLevel(spoke);

        // UnloadSpokeSegment_'s jhpMap_Destroy_: the level's map is put away in the working files
        public void Unload() => game.PutMapAway();

        public void Load(int spoke) => game.LoadSegment(spoke);

        public void File(int member)
        {
            // Wait for the others to arrive before placing a player outside the destination room.
            if (game._world.InSession && Origin(destination) is not null && InteriorOf(member) != destination)
                Separated.Add(member);
            else
                game._world.File(member);
        }

        public void Dress(int member, int modelSlot) => game._world.Dress(member);

        public void SetSwitch(int sw, int state) => game._world.SetSwitch(sw, state);

        public void QuestStates() => game._world.QuestStates();

        public void ClearInput() => game._world.ClearPointer();
    }

    // the level is left for a town: its segment written and kept for the way back in (the original's D6SEGnn.GAM in its folder), the party's records to the
    // roster and the town's party, the town's screens open
    // orig: ReturnToTown_ (d6spoke.c): PCMonsterRemove_ for the living members, SegWrite_Segment_, SaveWorldGameData_, ReturnParty_, UnloadSpokeSegment_
    // C#: LevelArchive and SegmentWriter for the segment (as EnterTown below); TownGame.Return for ReturnParty_
    private void ReturnHome(int town, int state)
    {
        EndEnchantments(_world.World.Party);
        PutAway(leaving: true);
        if (_levelSegment is { } loaded)
        {
            Folder.WriteSegment(_start.Spoke, SegmentWriter.Write(LevelArchive.Segment(_world, loaded)));
        }
        // SaveWorldGameData_: the clock, the NPCs' status and mind bits, the world states and the portals to D6WORLD.DAT
        Folder.WriteWorld(_world);
        var records = PartyRecords();
        _home!.Return(records, town, state, _world.RandomSeed);
        _atHome = true;
        _seats.ForEach(s => s.WorldChanged());
    }

    // every member's enchantments end before its record goes to the town, so Toughen's hit points do not come home above the maximum (switch H-13, on in
    // both modes: the patched game's)
    // orig: ReturnToTown_ (d6spoke.c): PCMonsterRemove_ calls RemoveAllEnchantments_ before ReturnParty_
    private void EndEnchantments(IEnumerable<int> members)
    {
        if (!Rules.IsOn(Core.RuleSets.RuleSwitches.EnchantmentsEndInTown))
        {
            return;
        }
        foreach (var member in members)
        {
            _world.Deeds.Enchantments.RemoveAll(member);
        }
    }

    // Call of Home asked the level change home: the events' ask, as the original's one gGameState and gTownNumber; in Fixed (76) the place it left is kept for
    // the return trip
    // orig: SpellCollide_ (combat.c) sets gGameState 14 and gTownNumber; PlayDeep6_ (deep6.c) runs ReturnToTown_ (d6spoke.c)
    // the events' state when the level is to be left for a town, else null
    private Core.Events.EventDeedState? LeaveAsked()
    {
        if (_world.Events?.DeedState is not { } asked)
        {
            return null;
        }
        if (_world.TakeCallOfHome() is { } call)
        {
            asked.GameState = Core.Events.EventDeedState.LeaveLevelState;
            asked.TownNumber = call.Town;
            if (_home is not null && Rules.IsOn(Core.RuleSets.RuleSwitches.CallOfHomeReturns))
            {
                Folder.Extras.HomeReturn = call.From;
            }
        }
        return asked.GameState == Core.Events.EventDeedState.LeaveLevelState ? asked : null;
    }
}
