using System.Globalization;
using System.Reflection;
using System.Text;
using WW.Content.Saves;
using WW.Core;
using WW.Core.Events;
using WW.HostApi;
using WW.Core.Screens;
using WW.Runner.Screens;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests.SaveMaking;

/// <summary>
/// Makes a save with the rewrite, as play would leave it: a fixture loaded, the party taken to a level by the level's own segment changes (the walk's
/// <c>NewSpokeSegment_</c>), teleported to a place by the events' <c>Teleport_</c> (room found, the floor found by the collision), states and flags set, frames
/// run, and the game saved by the rewrite's writer (<c>SaveCurrentGame_</c>'s format). Not a raw poke of a save's bytes: the original loads the made save
/// as one of its own.
/// </summary>
// new: test-side tool
internal static class SaveMaker
{
    private const int FrameMs = 45, SettleFrames = 10, ChangeFrames = 5;
    private const string Date = "MADE BY THE REWRITE";

    /// <summary>The made save and the lines that tell what was done and where the party stands.</summary>
    public sealed record Made(byte[] Save, IReadOnlyList<string> Report);

    /// <summary>Makes the save of <paramref name="recipe"/> from the fixture folder and the game folder.</summary>
    public static Made Make(SaveRecipe recipe, string fixtures, string gameFolder)
    {
        var report = new List<string> { $"save {recipe.Name} from {recipe.From}" };
        var bytes = File.ReadAllBytes(Path.Combine(fixtures, recipe.From + ".sav"));
        var files = new FolderGameFiles(gameFolder);
        // the game with its town, as the main menu's Load starts one
        var game = new WalkGame(LevelLoader.LoadSave(bytes, files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
        uint frame = 0;
        Run(game, ref frame, SettleFrames);
        report.Add($"loaded: level {Spoke(game)}, leader at {Where(game)}");
        foreach (var (request, town, gate) in recipe.Moves)
        {
            if (request is { } r)
            {
                ChangeSegment(game, r, ref frame);
                report.Add($"segment {r.Segment},{r.Bsp},{r.Switch},{r.Status},{r.Bounds}: level {Spoke(game)}, leader at {Where(game)}");
                continue;
            }
            ThroughTownGate(game, town, gate, ref frame);
            report.Add($"town {town}, gate {gate}: level {Spoke(game)}, leader at {Where(game)}");
        }
        SetStatesAndFlags(game, recipe, report);
        Run(game, ref frame, recipe.Before);
        SetHitPoints(game, recipe, report);
        if (recipe.Place is var (at, bsp))
        {
            Teleport(game, at, bsp ?? game.World.AreaAt(at), report);
        }
        if (recipe.Face is var (fx, fz))
        {
            Face(game, fx, fz, report);
        }
        Run(game, ref frame, recipe.Frames);
        report.AddRange(Standing(game));
        report.AddRange(Shown(game, recipe.Shown, recipe.ShownNpcs));
        var save = game.SaveFileNow(recipe.Name.Length > 40 ? recipe.Name[..40] : recipe.Name, Date);
        report.AddRange(Summary(SaveGameReader.Parse(save), "made"));
        return new Made(save, report);
    }

    // a segment change as an event's LOADSEGMENT asks it, carried out at the frame's end (NewSpokeSegment_)
    // orig: ExecuteEventCode_ (events.c), LOADSEGMENT; NewSpokeSegment_ (d6spoke.c); C# (WalkGame.ChangeSegmentIfAsked)
    private static void ChangeSegment(WalkGame game, SegmentRequest request, ref uint frame)
    {
        game.World.Events!.DeedState.Segment = request;
        for (var n = 0; n < ChangeFrames && Spoke(game) != request.Segment; n++)
        {
            Run(game, ref frame, 1);
        }
        if (Spoke(game) != request.Segment)
        {
            throw new InvalidOperationException($"the segment change to {request.Segment} did not happen (level {Spoke(game)})");
        }
    }

    // the level left for a town as an event's ENTERTOWN leaves it, then the town's hub left by a gate: the view turned to the gate and the gate clicked
    // orig: ExecuteEventCode_ (events.c), ENTERTOWN; PlayDeep6_ (deep6.c), its case 4: SetSpokeEntry_, Deep6Spoke_; C# (TownGateCrossingTests)
    private static void ThroughTownGate(WalkGame game, int town, int gate, ref uint frame)
    {
        var at = frame;
        FrameInput Input(short x, short y, PointerButtons b) => new() { FrameNumber = ++at, ElapsedMilliseconds = FrameMs, MouseX = x, MouseY = y, Pointer = b };
        game.Frame(Input(0, 0, PointerButtons.None));
        var deed = game.World.Events!.DeedState;
        deed.TownNumber = town;
        deed.GameState = EventDeedState.LeaveLevelState;
        for (var n = 0; n < ChangeFrames && !game.AtHome; n++)
        {
            game.Frame(Input(0, 0, PointerButtons.None));
        }
        if (!game.AtHome || game.Frame(Input(0, 0, PointerButtons.None)).Screen.Kind != ScreenKind.TownHub)
        {
            throw new InvalidOperationException($"the party did not reach town {town}");
        }
        var (x, y) = TownGateCrossingTests.PointAt(game.Home!, TownSpotKind.Gate, gate, (x, y, b) => game.Frame(Input(x, y, b)).Screen);
        game.Frame(Input(x, y, PointerButtons.LeftPressed | PointerButtons.LeftHeld));
        game.Frame(Input(x, y, PointerButtons.None));
        frame = at;
        if (game.AtHome)
        {
            throw new InvalidOperationException($"gate {gate} of town {town} left the party in the town; asked: {string.Join("; ", game.Home!.Asked)}");
        }
    }

    /// <summary>
    /// Each member put at <paramref name="at"/> as an event's TELEPORT puts it (<c>Teleport_</c>: room found around the place, the floor below it); a member
    /// standing in another interior than the place's is first sent there as a group teleport sends it (<c>TeleportMonsterToBase_</c>), since
    /// <c>Teleport_</c> moves only a creature of the place's interior.
    /// </summary>
    // orig: Teleport_, TeleportMonsterToBase_ (events.c); C# (EventMoves), reached as the events' TELEPORT and the spells' group teleport reach it
    private static void Teleport(WalkGame game, Vec3 at, int bsp, List<string> report)
    {
        var world = game.World;
        var moves = (EventMoves)typeof(EventInstructions).GetField("_moves", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(world.Events!.Instructions)!;
        // every member to the one place: a party's members share their leader's place (the original's saves hold six equal places)
        foreach (var m in world.World.Party)
        {
            if (world.InteriorOf(m) != bsp)
            {
                moves.TeleportToBase(m, at);
            }
            moves.Teleport(m, bsp, at);
        }
        report.Add($"teleported to {at.X:F0},{at.Y:F0},{at.Z:F0} (interior {bsp}): leader at {Where(game)}");
    }

    // each member and its view turned to face a point, as AssignPartyCamera_ sets a member down facing the entry's way (heading 1,024 a turn, x by the sine)
    // orig: AssignPartyCamera_ (d6spoke.c); C# (PartyEntry.SetDown)
    private static void Face(WalkGame game, float x, float z, List<string> report)
    {
        var world = game.World;
        var leader = world.Creatures[world.World.Party[0]].Position;
        var heading = (float)(((int)Math.Round(Math.Atan2(x - leader.X, z - leader.Z) * TurnUnits / (2 * Math.PI)) + TurnUnits) % TurnUnits);
        foreach (var m in world.World.Party)
        {
            var c = world.Creatures[m];
            c.Angles = new Vec3(0f, heading, 0f);
            Core.PartyMovement.CreatureMotion.UpdateMatrix(c);
            world.Motion.CameraRotation[m] = new Vec3(0f, heading, 0f);
        }
        report.Add($"facing {x:F0},{z:F0}: heading {heading}");
    }

    private const int TurnUnits = 1024;

    // the recipe's world states, quest flags and NPC flags, set as the events and the scripts set them
    private static void SetStatesAndFlags(WalkGame game, SaveRecipe recipe, List<string> report)
    {
        var events = game.World.Events!;
        foreach (var (spoke, state, value) in recipe.States)
        {
            events.World.States.All[(spoke * WorldStates.PerSpoke) + state] = value;
            report.Add($"state {spoke},{state} = {value}");
        }
        foreach (var (member, flag, value) in recipe.Quests)
        {
            foreach (var m in member < 0 ? game.World.World.Party : [member])
            {
                events.SetQuestFlag(m, flag, value);
            }
            report.Add($"quest flag {flag} = {value} for {(member < 0 ? "every member" : $"member {member}")}");
        }
        foreach (var (npc, flag, value) in recipe.NpcFlags)
        {
            var slot = game.World.Npcs.Active.FirstOrDefault(s => game.World.Creatures[s].Species == npc && game.World.Creatures[s].Mind is not null, -1);
            if (slot < 0)
            {
                throw new InvalidOperationException($"NPC {npc} is not active in level {Spoke(game)}");
            }
            game.World.Creatures[slot].Mind!.Flags[flag] = value;
            report.Add($"NPC {npc} (slot {slot}) flag {flag} = {value}");
        }
    }

    /// <summary>The recipe's NPC hit points, set after the 'before' frames (a script that plays on may restore them, as Kerah's possession does).</summary>
    private static void SetHitPoints(WalkGame game, SaveRecipe recipe, List<string> report)
    {
        foreach (var (npc, hitPoints) in recipe.NpcHitPoints)
        {
            var slot = game.World.Npcs.Active.FirstOrDefault(s => game.World.Creatures[s].Species == npc, -1);
            if (slot < 0)
            {
                throw new InvalidOperationException($"NPC {npc} is not active in level {Spoke(game)}");
            }
            game.World.Creatures[slot].HitPoints = (short)hitPoints;
            report.Add($"NPC {npc} (slot {slot}) hit points = {hitPoints}");
        }
    }

    /// <summary>A save's parts the original's state is compared on: level, members' places, the segment's creatures, NPCs and objects.</summary>
    public static IEnumerable<string> Summary(SaveGame save, string label)
    {
        yield return $"{label}: level {save.Spoke}, clock {save.WorldClockSeconds}";
        foreach (var m in save.Members)
        {
            yield return $"{label}: member {m.Slot} at {m.Position.X:F0},{m.Position.Y:F0},{m.Position.Z:F0}";
        }
        if (save.Segment is { } s)
        {
            yield return $"{label}: segment creatures {s.Creatures.Count} (count word {s.CreatureCount}), NPCs {s.Npcs.Count}, objects {s.Objects.Count} (count word {s.ObjectCount})";
        }
    }

    /// <summary>Two saves compared on <see cref="Summary"/>'s parts: the lines of each, then the differences (a member's place more than a step apart).</summary>
    public static IReadOnlyList<string> Compare(SaveGame made, SaveGame original, float near = 64f)
    {
        var lines = Summary(made, "made").Concat(Summary(original, "original")).ToList();
        if (made.Spoke != original.Spoke)
        {
            lines.Add($"DIFFERS: level {made.Spoke} / {original.Spoke}");
        }
        foreach (var m in made.Members)
        {
            if (original.Members.FirstOrDefault(o => o.Slot == m.Slot) is not { } o)
            {
                lines.Add($"DIFFERS: member {m.Slot} not in the original's save");
                continue;
            }
            var d = MathF.Sqrt(Sq(m.Position.X - o.Position.X) + Sq(m.Position.Y - o.Position.Y) + Sq(m.Position.Z - o.Position.Z));
            lines.Add($"{(d > near ? "DIFFERS" : "same")}: member {m.Slot} moved {d:F0}");
        }
        if (made.Segment is { } a && original.Segment is { } b)
        {
            lines.Add($"{(a.Creatures.Count == b.Creatures.Count ? "same" : "DIFFERS")}: creatures {a.Creatures.Count} / {b.Creatures.Count}");
            lines.Add($"  creature records only in the first: {Only(a, b)}; only in the second: {Only(b, a)}");
            lines.Add($"{(a.Npcs.Count == b.Npcs.Count ? "same" : "DIFFERS")}: NPCs {a.Npcs.Count} / {b.Npcs.Count}");
            lines.Add($"{(a.Objects.Count == b.Objects.Count ? "same" : "DIFFERS")}: objects {a.Objects.Count} / {b.Objects.Count}");
        }
        return lines;
    }

    /// <summary>
    /// The made save played on by the rewrite until its world clock reaches <paramref name="untilSeconds"/> (the clock of the original's save of it), no key
    /// held, then saved: the rewrite's state at the time the original's save was written, to compare with it. <paramref name="frameMs"/> is each frame's
    /// length (the original's run with <c>--frame-step</c>). The sound is off, as in the original's oracle runs (<c>run_port.py --oracle</c>: D6PLAT_NO_SOUND), so
    /// an NPC's line ends without waiting for its speech file: with the speech playing, a scene of spoken lines runs far slower than the oracle's run of it
    /// (the "slow scene" lead of repro-3.md was this).
    /// </summary>
    public static byte[] PlayedOn(byte[] made, string gameFolder, uint untilSeconds, int mostFrames = 40000, uint frameMs = FrameMs)
    {
        var files = new FolderGameFiles(gameFolder);
        var game = new WalkGame(LevelLoader.LoadSave(made, files)) { Home = TownGame.Open(files, null, _ => { }, 1) };
        game.World.SoundOff = true;
        uint frame = 0;
        while (game.World.Simulation.Clock.Seconds < untilSeconds && frame < mostFrames * (FrameMs / frameMs))
        {
            game.Frame(new FrameInput(++frame, frameMs, 0, 320, 200, 0));
        }
        return game.SaveFileNow("played on", Date);
    }

    // the creature record ids (slot:record) of one segment that the other does not hold in that slot
    private static string Only(LevelSegment a, LevelSegment b)
    {
        var other = b.Creatures.Select(c => (c.Slot, c.RecordId)).ToHashSet();
        return string.Join(" ", a.Creatures.Where(c => !other.Contains((c.Slot, c.RecordId))).Select(c => $"{c.Slot}:{c.RecordId}"));
    }

    private static float Sq(float v) => v * v;

    private static int Spoke(WalkGame game) => game.World.Events?.World.States.Spoke ?? -1;

    private static string Where(WalkGame game)
    {
        var p = game.World.Creatures[game.World.World.Party[0]].Position;
        return string.Create(CultureInfo.InvariantCulture, $"{p.X:F0},{p.Y:F0},{p.Z:F0} (interior {game.World.InteriorOf(game.World.World.Party[0])})");
    }

    // every member's place, interior and hit points at the save
    private static IEnumerable<string> Standing(WalkGame game)
    {
        foreach (var m in game.World.World.Party)
        {
            var c = game.World.Creatures[m];
            yield return string.Create(CultureInfo.InvariantCulture,
                $"member {m} at {c.Position.X:F0},{c.Position.Y:F0},{c.Position.Z:F0} interior {game.World.InteriorOf(m)} hit points {c.MemberHitPoints}");
        }
    }

    // the creatures of the kinds asked for: slot, kind, place, hit points, death state
    private static IEnumerable<string> Shown(WalkGame game, IReadOnlyList<int> kinds, IReadOnlyList<int> npcs)
    {
        var creatures = game.World.Creatures;
        for (var s = 0; s < creatures.Count; s++)
        {
            var c = creatures[s];
            if (c.InUse != 0 && (kinds.Contains(c.Kind) || (c.Mind is not null && npcs.Contains(c.Species))))
            {
                yield return string.Create(CultureInfo.InvariantCulture,
                    $"creature {s} kind {c.Kind} species {c.Species} at {c.Position.X:F0},{c.Position.Y:F0},{c.Position.Z:F0} hit points {c.HitPoints} death state {c.DeathState}");
            }
        }
    }

    // idle frames: no key, the pointer in the view's middle
    private static void Run(WalkGame game, ref uint frame, int frames)
    {
        for (var n = 0; n < frames; n++)
        {
            game.Frame(new FrameInput(++frame, FrameMs, 0, 320, 200, 0));
        }
    }

    /// <summary>The recipe file's saves made and written to <paramref name="outFolder"/> (NAME.sav and NAME.txt, the report).</summary>
    public static void MakeAll(string recipeFile, string fixtures, string gameFolder, string outFolder)
    {
        Directory.CreateDirectory(outFolder);
        foreach (var recipe in SaveRecipe.Parse(File.ReadAllText(recipeFile)))
        {
            var made = Make(recipe, fixtures, gameFolder);
            File.WriteAllBytes(Path.Combine(outFolder, recipe.Name + ".sav"), made.Save);
            File.WriteAllText(Path.Combine(outFolder, recipe.Name + ".txt"), string.Join(Environment.NewLine, made.Report) + Environment.NewLine, Encoding.ASCII);
        }
    }
}
