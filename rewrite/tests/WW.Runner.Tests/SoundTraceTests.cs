using System.Globalization;
using WW.Content.Saves;
using WW.Core.Sound;
using WW.Runner.Replay;
using WW.Runner.Screens;
using WW.TestSupport;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// The town's sounds against the original's: a tour's recording holds, beside its screen trace, the sound trace of the same oracle run (the project's study files,
/// <c>baseline-sound.tsv</c>: every call of the original's sound starts, with the screen trace's lines written so far). The product plays the tour (<see cref="TownReplay"/>)
/// and the interface sounds it cues in each played turn (from the turn after the last played one, a building's welcome included) are compared with the sounds the
/// original started over the same lines, by number and order. The hub's own sounds are not compared: the replay does not play the hub's turns (it opens the
/// buildings through its seam). Nor is the guildmasters' speech (the speech queue's starts, <c>CheckSFXQueue_</c>): the product's buildings time a talk without
/// speech, as the oracle's sound-off runs do; those starts are counted.
/// </summary>
public sealed class SoundTraceTests
{
    private const string SoundFile = "baseline-sound.tsv", CreationRoster = "creation-tour-20261115";

    [Theory]
    [InlineData("shops-tour-20261115")]
    [InlineData("hall-tour-20261115")]
    public void TheTownsSoundsAreTheOriginals(string tour)
    {
        if (WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(tour) is not { } turns
            || !File.Exists(Path.Combine(Recordings(game), tour, SoundFile)))
        {
            TestSettings.NotRun($"NOT RUN: no game folder, or no screen and sound traces of {tour}");
            return;
        }
        var recordings = Recordings(game);
        var (original, speech) = Read(Path.Combine(recordings, tour, SoundFile));
        var start = File.ReadAllBytes(Path.Combine(recordings, CreationRoster, GameArchive.RosterFile));
        var town = TownGame.Open(new FolderGameFiles(game), start, _ => { }, 1);
        var product = new List<(int Turn, int[] Sounds)>();
        TownReplay.Run(turns, town, t => product.Add((t.Turn, [.. town.Sounds.Take().Where(c => c.Action == CueAction.Play).Select(c => c.Sound)])));

        var differences = new List<string>();
        var previous = product.Count > 0 ? product[0].Turn - 1 : 0;
        var compared = 0;
        foreach (var (turn, sounds) in product)
        {
            int[] theirs = [.. original.Where(s => s.Turns > previous && s.Turns <= turn).Select(s => s.Sound)];
            previous = turn;
            compared += theirs.Length;
            if (!theirs.SequenceEqual(sounds))
            {
                differences.Add($"turn {turn}: original {string.Join(",", theirs)} / product {string.Join(",", sounds)}");
            }
        }
        Console.WriteLine($"{tour}: {product.Count} turns played, {compared} sounds of the original's compared, {differences.Count} turns differ; {speech} speech starts not compared");
        Console.WriteLine(string.Join(Environment.NewLine, differences.Take(40)));
        if (Environment.GetEnvironmentVariable("WW_SOUND_DUMP") is { Length: > 0 } dump)
        {
            File.WriteAllLines(Path.Combine(dump, tour + "-sounds.txt"), differences);
        }
        Assert.True(compared > 0, "no sound of the original's in the played turns");
        Assert.Empty(differences);
    }

    // the started sounds of the trace (kinds P and X), but the hub's own and the speech queue's (counted)
    private static (List<(int Turns, int Sound)> Rows, int Speech) Read(string path)
    {
        var rows = new List<(int, int)>();
        var speech = 0;
        string[]? header = null;
        foreach (var line in File.ReadLines(path))
        {
            var cells = line.Split('\t');
            if (line.StartsWith('#'))
            {
                header = [.. cells.Select(c => c.TrimStart('#'))];
                continue;
            }
            var at = (string name) => cells[Array.IndexOf(header!, name)];
            if (at("caller") == "CheckSFXQueue_")
            {
                speech++;
            }
            else if (at("kind") is "P" or "X" && at("caller") != "Deep6Town_")
            {
                rows.Add((int.Parse(at("turns"), CultureInfo.InvariantCulture), int.Parse(at("sound"), CultureInfo.InvariantCulture)));
            }
        }
        return (rows, speech);
    }

    private static string Recordings(string game) => Path.GetFullPath(Path.Combine(game, "..", "..", "recordings"));
}
