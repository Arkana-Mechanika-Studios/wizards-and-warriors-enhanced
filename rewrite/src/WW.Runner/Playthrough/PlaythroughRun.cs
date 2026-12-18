using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Walk;

namespace WW.Runner.Playthrough;

/// <summary>
/// The playthrough without a window: the program players run (<see cref="ProgramFlow"/>, the SDL host's), each turn's input the script's. The roster, the
/// shops' stock files and the saves live in a folder in memory; the clock is the turns' own time from <c>seed</c>.
/// </summary>
// new: the headless program of the playthrough's test and the headless host's --playthrough
public sealed class PlaythroughRun
{
    private readonly uint _seed;
    private uint _elapsedMs;

    /// <summary>A run over the game's files; the clock (the new game's and the loads' seeds) starts at <paramref name="seed"/>.</summary>
    public PlaythroughRun(IGameFiles files, uint seed, int members = 6)
    {
        _seed = seed;
        Flow = new ProgramFlow(files, Saves, () => _seed + _elapsedMs, FrontScreen.Open(files) ?? throw new InvalidOperationException("the game folder has no string table"));
        // the script was made with the original's Medium options: its view distance (how far creatures notice the party), not our default; the mouse the original's
        Flow.Settings = GameplaySettings.WithOriginalViewDistance(Flow.Settings).ForScriptedRun();
        View = new PlaythroughView(Flow);
        Script = new PlaythroughScript(View, members);
    }

    /// <summary>The encounters' frequency (0 few, 1 normal, 2 many) of the games played from now on, in place of the script's normal.</summary>
    public int Encounters
    {
        set => Flow.Settings = Flow.Settings with { Gameplay = Flow.Settings.Gameplay with { Encounters = value } };
    }

    /// <summary>Set (a list) to check every scene of every walk played (<see cref="WalkGame.CreatureDrawProblems"/>); the problems are added to it.</summary>
    public List<string>? CreatureDrawProblems { get; set; }

    /// <summary>The walks checked so far.</summary>
    public List<WalkGame> CheckedWalks { get; } = [];

    /// <summary>The program played.</summary>
    public ProgramFlow Flow { get; }

    /// <summary>What the program shows (the script reads it).</summary>
    public PlaythroughView View { get; }

    /// <summary>The scripted player.</summary>
    public PlaythroughScript Script { get; }

    /// <summary>The player's folder: the save screen's and the load screen's slots, the roster, the shops' stock.</summary>
    public MemorySaveFolder Saves { get; } = new(new Dictionary<int, byte[]>(), new DateTime(2026, 11, 27, 12, 0, 0));

    /// <summary>The turns played.</summary>
    public int Turns { get; private set; }

    /// <summary>Called before each turn with its input (a run's trace).</summary>
    public Action<PlaythroughRun, FrameInput>? Playing { get; set; }

    /// <summary>Called after each turn (a test's checks between steps).</summary>
    public Action<PlaythroughRun>? Played { get; set; }

    /// <summary>Plays until the script is done, <paramref name="stop"/> holds, or <paramref name="mostTurns"/> turns; false when the turns ran out.</summary>
    public bool Run(int mostTurns, Func<bool>? stop = null)
    {
        while (Turns < mostTurns && !Script.Done && stop?.Invoke() != true)
        {
            Play(Script.Next());
        }
        return Script.Done || stop?.Invoke() == true;
    }

    /// <summary>One turn on the given input (the script's, or a host's own: the crawl that writes the original's input script plays its own timing).</summary>
    public void Play(FrameInput input)
    {
        Playing?.Invoke(this, input);
        if (CreatureDrawProblems is not null && Flow.Walk is { CreatureDrawProblems: null } walk)
        {
            walk.CreatureDrawProblems = CreatureDrawProblems;
            CheckedWalks.Add(walk);
        }
        _elapsedMs += input.ElapsedMilliseconds;
        Turn(input);
        Turns++;
        Played?.Invoke(this);
    }

    // one turn of the stage in front, then the flow told
    private void Turn(FrameInput input)
    {
        switch (Flow.Stage)
        {
            case ProgramStage.Load:
                View.Screen = Flow.Load!.Turn(input.MouseX, input.MouseY, input.Pointer, input.ElapsedMilliseconds, input.Typed);
                Flow.LoadTurned();
                break;
            case ProgramStage.Walk:
                var output = Flow.Walk!.Frame(input);
                View.Screen = output.Screen;
                if (output.Ended)
                {
                    // the game's end (the hub's quit in the town of a walk): the main menu again
                    Flow.WalkEnded();
                }
                break;
            case ProgramStage.NewGame:
                Flow.NewGame!.Town.WideColumns = input.WideColumns;
                View.Screen = Flow.NewGame.Turn(input.MouseX, input.MouseY, input.Pointer, input.ElapsedMilliseconds, input.Typed.ToArray());
                Flow.NewGameTurned();
                break;
            case ProgramStage.Front:
                var front = Flow.Front!;
                View.Screen = front.Turn(input.MouseX, input.MouseY, input.Pointer, input.ElapsedMilliseconds, input.Typed);
                if (front.Choice == FrontChoice.Start)
                {
                    Flow.BeginNewGame(atHub: true);
                }
                break;
        }
    }
}
