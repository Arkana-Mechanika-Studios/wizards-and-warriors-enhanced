using WW.Content.Saves;
using WW.Core.PartyMovement;
using WW.Runner.Walk;
using WW.Runner.Playthrough;
using WW.TestSupport;
using Xunit;
using Xunit.Abstractions;

namespace WW.Runner.Tests;

/// <summary>
/// One whole game through the product: the original's main menu, a new game, six members made at the inn, the
/// guide's scene, the armory's buy and sell and its guild, the village's gate, the walk across level 0 to the crypt, the crypt that has no segment (built
/// fresh) and left at once by its lever, a save from the game's own save screen, the quit to the hub and to the main menu, the hub's load of that save and
/// the way back to the town (through the gate, or through the temple's graveyard when the level's skeletons wipe the party out on the way).
/// Any exception, a step that waits for what never comes (a hang), or a loaded game whose records are not the saved ones fails it.
/// </summary>
public sealed class PlaythroughTests(ITestOutputHelper output)
{
    // the clock's start: the new game's and the load's seeds are the clock's, as the program players run seeds them (ProgramFlow)
    private const uint Seed = 0x00ABCDEF;
    private const int MostTurns = 40_000;

    private PlaythroughRun? Start()
    {
        if (WalkGameTests.GameFolder() is not { } folder)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "NOT RUN: no game folder");
            return null;
        }
        var run = new PlaythroughRun(new FolderGameFiles(folder), Seed);
        // WW_PLAYTHROUGH_LOG=FILE: the script's lines written as they come (where a long run is)
        if (Environment.GetEnvironmentVariable("WW_PLAYTHROUGH_LOG") is { Length: > 0 } log)
        {
            File.WriteAllText(log, "");
            run.Script.Noted = line => File.AppendAllText(log, line + Environment.NewLine);
        }
        return run;
    }

    // plays until done (or the condition), the log printed whatever happens
    private bool Play(PlaythroughRun run, Func<bool>? stop = null)
    {
        try
        {
            return run.Run(MostTurns, stop);
        }
        finally
        {
            foreach (var line in run.Script.Log)
            {
                output.WriteLine(line);
            }
            output.WriteLine($"{run.Turns} turns, last step '{run.Script.Step}'");
        }
    }

    [Trait("Speed", "Slow")]
    [Fact]
    public void AWholeGameIsPlayedFromTheMainMenuToTheDungeonAndBack()
    {
        if (Start() is not { } run)
        {
            return;
        }
        Assert.True(Play(run), $"the playthrough stopped at step '{run.Script.Step}' after {run.Turns} turns");
        // home through the gate with the six, or wiped out by the level's skeletons in the chamber's stair and home through the graveyard with none
        Assert.Equal(run.Script.WipedOut ? 0 : 6, run.View.Town!.Party.Count);
        Assert.Equal(0, run.View.Town.Town);
    }

    /// <summary>
    /// The save the game's save screen wrote in the crypt against the save the loaded game writes before its first frame (its records as the load made them): every block
    /// compared and listed; the member texts and blocks, the adventure's archive and every level's segment (but the NPCs' animation queues) must be equal.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheLoadedGameHoldsTheSavedRecords()
    {
        if (Start() is not { } run)
        {
            return;
        }
        Assert.True(Play(run, () => run.Script.Reloaded is not null), $"no load: stopped at step '{run.Script.Step}'");
        var (saved, reloaded) = (SaveFile.Parse(run.Script.Saved!), SaveFile.Parse(run.Script.Reloaded!));
        foreach (var line in NewGameSaveTests.Compare(saved, reloaded))
        {
            output.WriteLine(line);
        }
        // the members' fields as the reader takes them, by name: the ones the load does not give back
        var (before, after) = (SaveGameReader.Parse(run.Script.Saved!), SaveGameReader.Parse(run.Script.Reloaded!));
        foreach (var (b, a) in before.Members.Zip(after.Members))
        {
            var differing = typeof(SavedMember).GetProperties().Where(p => p.PropertyType.IsValueType && !Equals(p.GetValue(b), p.GetValue(a)))
                .Select(p => $"{p.Name} {p.GetValue(b)} -> {p.GetValue(a)}");
            output.WriteLine($"member {b.Slot}: {string.Join("; ", differing.DefaultIfEmpty("the reader's fields equal"))}");
        }
        Assert.Equal(saved.MemberTexts.Select(t => t.Name.Concat(t.State).ToArray()), reloaded.MemberTexts.Select(t => t.Name.Concat(t.State).ToArray()));
        Assert.Equal(saved.State, reloaded.State);
        // every member block whole: the loaded game's save is written before its first frame
        Assert.Equal(saved.MemberBlocks, reloaded.MemberBlocks);
        Assert.Empty(NewGameSaveTests.Differences(GameArchive.Parse(saved.AdventureArchive!), GameArchive.Parse(reloaded.AdventureArchive!)));
        // the game's archive: every level's segment as it was saved, but the NPCs' animation queues (below)
        var (savedArchive, reloadedArchive) = (GameArchive.Parse(saved.Archive!), GameArchive.Parse(reloaded.Archive!));
        for (var spoke = 0; spoke < GameArchive.Segments; spoke++)
        {
            var name = GameArchive.SegmentFile(spoke);
            Assert.Equal(savedArchive.File(name) is null, reloadedArchive.File(name) is null);
            if (savedArchive.File(name) is { } savedFile && reloadedArchive.File(name) is { } loadedFile)
            {
                var (s, r) = (SegmentReader.Parse(savedFile), SegmentReader.Parse(loadedFile));
                Assert.True(SegmentWriter.Write(s).AsSpan().SequenceEqual(SegmentWriter.Write(WithNpcQueues(r, s))), $"{name} differs from the saved one");
            }
        }
    }

    /// <summary>
    /// The load from the hub after the quit to the main menu goes on from the program's globals as the walk before left them (the project's design notes
    /// "Reload 1"): body.c's inertia and bob, the view's catch-up and the weather, which no load sets (the original's view stood 24 units lower after
    /// such a load: the bob the walk before stopped in).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void TheLoadAfterTheQuitGoesOnFromTheWalksGlobals()
    {
        if (Start() is not { } run)
        {
            return;
        }
        WalkGame? last = null;
        (BodyInertia Before, BodyInertia After, int WavesBefore, int WavesAfter)? carried = null;
        run.Played = r =>
        {
            if (r.Flow.Walk is { } walk && walk != last)
            {
                if (last is not null && carried is null)
                {
                    carried = (last.World.Body, walk.World.Body, last.World.Simulation.WavePhase, walk.World.Simulation.WavePhase);
                }
                last = walk;
            }
        };
        Assert.True(Play(run, () => carried is not null), $"no second walk: stopped at step '{run.Script.Step}'");
        var (before, after, wavesBefore, wavesAfter) = carried!.Value;
        static int[] Fields(BodyInertia b) => [b.Forward, b.Back, b.Right, b.Left, b.Up, b.Down, b.Bob, b.BodyMs, b.BobMs, b.DoBob];
        output.WriteLine($"the body before the quit {string.Join(",", Fields(before))}; after the load {string.Join(",", Fields(after))}");
        Assert.Equal(Fields(before), Fields(after));
        Assert.Equal(wavesBefore, wavesAfter);
    }

    // a loaded segment with its NPCs' animation queues (the man record's +252 and +254) taken from the saved one. The original's load restores the creatures
    // (SegRead_MonsterData_) and then, for each NPC, runs its script from the start (SegRead_NPCData_, NpcInitNPC_): its SetMode queues the NPC's animation
    // and its ready one (NextMonsterAnimSet_) over the saved queue, so the loaded game's NPCs hold 0 and 0 where the save held -1 and -1 (registered,
    // the project's design notes). Its SetNPCMode_ (mode 0) also sets the action and its argument to 0 for an NPC saved walking (action 1): a save
    // made in the NPCs' own level shows it (NpcActs.SetMode); nothing else of a segment may differ
    private static LevelSegment WithNpcQueues(LevelSegment loaded, LevelSegment saved)
    {
        var npcs = saved.Npcs.Select(n => n.Creature).ToHashSet();
        var was = saved.Creatures.ToDictionary(c => c.Slot);
        return loaded with
        {
            Creatures = [.. loaded.Creatures.Select(c => npcs.Contains(c.Slot) && was.TryGetValue(c.Slot, out var w) && c.Man.Fight is { } fight && w.Man.Fight is { } savedFight
                ? c with { Man = c.Man with { AnimSeqBack = w.Man.AnimSeqBack, Action = w.Man.Action, ActionArg = w.Man.ActionArg, Fight = fight with { LaterSequences = [savedFight.LaterSequences[0], .. fight.LaterSequences.Skip(1)] } } }
                : c)],
        };
    }
}
