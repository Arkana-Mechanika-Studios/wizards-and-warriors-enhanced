using WW.Core.Screens;
using WW.Runner.Walk;

namespace WW.Runner.Replay;

// The session replay's start: the walk from the save at the trace's first line, or a new game's walk from the town's gate (the project's design notes
// "Faith 4"): the level loaded at the gate's entry from the generator as the town left it.
// new: no original counterpart; the replay's start
public sealed partial class SessionReplay
{
    // (Re)starts the walk from the save so that its seed at the trace's line equals the recording's.
    // RECORDED SEAM "start seed": the generator's seed before the start's own draws. The original seeds it from the clock (pinned by the oracle build) and draws through
    // a start-up the walk does not run; what the trace shows is the seed at the first frame, after the level's load. The load's draws, which the walk makes
    // (the members' look timers, the trees' kinds, the props' animated textures, the creatures' hit dice; the NPCs' load scripts, LoadNPC_), are taken
    // back: the start seed is the line's seed stepped back by as many draws as the walk's start makes. The original's load draws as many from its own start seed; more
    // than one seed can end at the line, so the walk's need not be the original's (the trees' kinds then differ); the summary says how many (StartDraws). A load
    // after the town or the load screen needs no seam: it goes on from the world before, as the original's does
    private void StartAt(int line)
    {
        var recorded = Convert.ToUInt32(_session.Frames[line].Values[_seed], 16);
        if (_gate is { } gate && _game is null)
        {
            StartAtTheGate(gate, recorded);
            return;
        }
        if (line == 0 && _worldBefore is { } program)
        {
            StartAfter(program);
            return;
        }
        uint Load(uint trial) => new WalkGame(_start with { Game = _start.Game with { RandomSeed = trial } }).World.RandomSeed;
        // the original's own count of the start's draws, where the trace has it (RecordedSession.StartDraws): the seed that many draws back is the original's
        // start seed if the walk's load from it ends at the line's seed (the walk's load then drew what the original's did); else the search, whose seed
        // need not be the original's
        var (seed, draws) = _session.StartDraws is { } counted && line == 0 && Load(StepBack(recorded, counted)) == recorded
            ? (StepBack(recorded, counted), counted)
            : SeedLeadingTo(recorded, Load);
        _startDraws.Add(draws);
        var before = _game?.World;
        _game = new WalkGame(_start with { Game = _start.Game with { RandomSeed = seed, FollowsAnotherWorld = before is not null } }) { RecordedPick = Pick, SaveFolder = SaveFolder, Music = _music, Home = _home };
        if (before is not null)
        {
            KeepAcrossTheLoad(before, _game.World);
        }
        Hook(_game.World);
        // the party comes back from the town into a world that is a new object
        _game.WorldEntered = Hook;
        // a save loaded through the load screen is a new world too
        _game.GameLoaded = LoadedByProduct;
        Count("start seed (Random_'s seed at the first frame, less the start's draws)");
    }

    // a load after another walk of the program (the constructor's worldBefore): the generator goes on from that world's, as the original's (Random_Seed_ is
    // called once, by InitStuff_ at the program's start; no load seeds it again), and the globals no load sets are the world's (KeepAcrossTheLoad). No seam:
    // where the load drew otherwise than the original's, the first line's seed differs and the seed column says so
    // orig: InitStuff_ (deep6.c); its call of Random_Seed_ (random.ASM), the only writer of the seed but Random_ itself
    private void StartAfter(WW.Core.Composition.WalkWorld program)
    {
        _game = new WalkGame(_start with { Game = _start.Game with { RandomSeed = program.RandomSeed, FollowsAnotherWorld = true } })
        {
            RecordedPick = Pick, SaveFolder = SaveFolder, Music = _music, Home = _home,
        };
        _startDraws.Add(Draws($"{program.RandomSeed:x8}", $"{_game.World.RandomSeed:x8}") ?? -1);
        KeepAcrossTheLoad(program, _game.World);
        Hook(_game.World);
        _game.WorldEntered = Hook;
        _game.GameLoaded = LoadedByProduct;
    }

    // the globals a load of the save does not set (WalkWorld.KeepAcrossTheLoad); the rest clock starts again as the walk's does (InitSpoke_ sets gRestTime and
    // gRestMinute to 0). Part of the "reload" seam
    private static void KeepAcrossTheLoad(WW.Core.Composition.WalkWorld before, WW.Core.Composition.WalkWorld after) => after.KeepAcrossTheLoad(before);

    private readonly EntryPlace? _gate;
    // the world before the recording's first line, or null (the constructor's worldBefore)
    private readonly WW.Core.Composition.WalkWorld? _worldBefore;
    private readonly uint? _gateSeed;

    // the generator's seed as the gate is taken: the screen trace's last line before the first world frame (null: no gate, or no such line)
    private static uint? GateSeed(EntryPlace? gate, IReadOnlyList<RecordedScreenTurn>? screenTurns) =>
        gate is not null && screenTurns?.LastOrDefault(t => t.AfterFrame == 0) is { } last ? Convert.ToUInt32(last.Values["seed"], 16) : null;

    // a new game's walk: the level's load from the gate draws from the generator as the town left it (the screen trace's last line before the first world
    // frame), as the original's does; where the trace has no such line, the line's seed taken back by the load's draws (RECORDED SEAM "start seed")
    private void StartAtTheGate(EntryPlace gate, uint recorded)
    {
        var gateSeed = _gateSeed ?? SeedLeadingTo(recorded, trial => new WalkGame(_start with { Game = _start.Game with { RandomSeed = trial } }, gate).World.RandomSeed).Seed;
        _game = new WalkGame(_start with { Game = _start.Game with { RandomSeed = gateSeed } }, gate, _home) { RecordedPick = Pick, SaveFolder = SaveFolder, Music = _music };
        _startDraws.Add(Draws($"{gateSeed:x8}", $"{_game.World.RandomSeed:x8}") ?? -1);
        if (_game.World.RandomSeed != recorded)
        {
            // RECORDED SEAM "the gate's load draws": the original's load drew more than the product's (the difference is in the summary's start draws)
            _game.World.ReseedFromRecording(recorded);
            Count("the gate's load drew otherwise than the original's: the first line's seed set");
        }
        Hook(_game.World);
        _game.WorldEntered = Hook;
        _game.GameLoaded = LoadedByProduct;
        if (_gateSeed is null)
        {
            Count("start seed (Random_'s seed at the first frame, less the start's draws)");
        }
    }
}
