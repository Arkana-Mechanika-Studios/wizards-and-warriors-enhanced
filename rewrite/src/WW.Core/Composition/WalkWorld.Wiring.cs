using WW.Core.Camera;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Encounters;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Frame;
using WW.Core.Items;
using WW.Core.Missiles;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.Sound;
using WW.Core.Speech;
using WW.Core.Walking;
using WW.Core.World;

namespace WW.Core.Composition;

// new: the walk's composition: wiring steps of the constructor, in the order it calls them
public sealed partial class WalkWorld
{
    // the level's events, where the save has them: the events' 51 instructions (EventInstructions) write the walk's ready modes and data (one state:
    // gPCReadyMode, gPCReadyData) and the members' panels; their callees are the walk's (WalkEventDeedSeams)
    private (WalkEventDeedSeams?, WalkEvents?) WireEvents(StartingGame start, GameState state, NavTables nav, Party party, CreatureTurning creatureTurning,
        FrameSteps frameSeams, Sound.WorldSounds sounds, TargetFacts targetFacts)
    {
        if (start.Events is not { Hulls: { } hulls } events)
        {
            return (null, null);
        }
        var deedState = new EventDeedState { ReadyMode = Controls.Modes, ReadyData = Controls.Data, PanelDirty = Motion.PanelDirty, Pools = start.Pools, Fires = start.Fires, Weather = Weather };
        var deeds = new WalkEventDeedSeams(_level, nav, World, _roster, party, _registry, _mover, creatureTurning, this, () => _creatureSeams.Physics, sounds);
        return (deeds, new WalkEvents(events, start, state, nav, _decisions, hulls, new WalkTranslationSeams(_level, World, frameSeams, () => Simulation.ResetSkyFlag = true) { SeatRiders = SeatRiders },
            this, deedState, ItemObjects.Objects, deeds, () => _mover.PushList) { MarchPlaces = targetFacts.MarchingPlace });
    }

    // the talk and trade, their callees the walk's: the dialog window, the creatures' targets and view, the fight's NpcLeaveAll_, the members' traits, the NPC
    // acts; the dialog window's NPC messages call the NPCs' queue back
    private void WireTalk(TalkGestures gestures, WalkNpcSeams npcSeams, WalkDeedSeams deedSeams, WalkMemberSeams memberSeams)
    {
        var talkSeams = Npcs.TalkSeams;
        talkSeams.Dialog = Messages;
        talkSeams.Speech = Speech;
        talkSeams.Gestures = gestures;
        talkSeams.Target = _decisions.SetTarget;
        talkSeams.ViewLine = ViewLine;
        talkSeams.LeaveAllRule = NpcLeavesAll;
        talkSeams.VanishRule = npc => _creatureTurn.Vanish(npc, _roster[npc], World.CreatureObjects[npc], _creatureSeams.Frame);
        WireTrade(npcSeams);
        Npcs.TradeSeams.Traits = Deeds.Sheet;
        // a thief never takes a quest item (G27, fixed in both modes): the kinds' quest flag and what the NPCs' and guildmasters' scripts take
        Deeds.Theft.QuestItems = new Scripts.QuestKinds(_start.ItemKinds, _start.NpcScripts, _start.GuildScripts);
        Npcs.Trade.QuestItems = Deeds.Theft.QuestItems;           // and an NPC keeps a quest gift out of its sale list (switch X3)
        Npcs.TradeSeams.React = Deeds.Bookkeeping.NpcReacts;
        Npcs.TradeSeams.Show = Messages is null ? null : Messages.StandIn;
        if (Messages is not null)
        {
            Messages.Npc = Npcs.Messages;
        }
        deedSeams.Npcs = _creatureSeams.Npcs = Npcs;
        memberSeams.NpcsNoticing = Npcs.MemberMoved;
    }

    // the members' clicks in the world over the level's events; a click on a creature is ProcessAction_'s creature half
    private WalkClicks ClicksOn(WalkEvents events, StartingGame start, GameState state, SpellWorld spellWorld) =>
        new(events, start, state, _level, _mover, _decisions, ReadyModes, ReadyData, Requests, SoundCues, new ChestActions(this, start.Spells))
        {
            World = new ClickWorld(Controls, () => spellWorld.SafeMode, Npcs.Npc.MindBits, Npcs, Lexicon, Deeds.Spells, Simulation, () => null) { MemberTalk = MemberTalk, Name = MyName },
            Fountain = DrinkAtFountain, Give = GiveAnItem,
        };
}
