using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace WW.Host.Common.Shots;

/// <summary>
/// <c>--shots MANIFEST --references DIR --game DIR --out DIR [--only NAME,...] [--accept] [--ours DIR] [--draw-with EXE] [--commit ID]</c>: the shots' check
/// (usually started by rewrite/shots.ps1). Draws our picture of every spot with this build (the host started again
/// once a scene file or tour, headless), compares each with the original's stored capture and with our accepted baseline (DIR\baseline under the
/// references), and writes into the out folder our pictures (ours\), a sheet a group (sheet-GROUP.png) and summary.md. <c>--accept</c> then makes this
/// run's pictures the baseline. <c>--ours DIR</c> compares pictures drawn before instead of drawing; <c>--draw-with</c> draws with another program (the
/// packaged exe). Ends 0 when no spot fails, 1 when one does (a report: the gate does not run this), 2 when the check could not run.
/// </summary>
// new: no original counterpart; the shots' check (comparison pictures for every build, before a build goes to the play tester)
internal static class ShotRun
{
    public static int Run(Func<string, string?> option, string[] arguments)
    {
        try
        {
            string Need(string name) => option(name) ?? throw new ArgumentException($"--shots needs {name}");
            var manifest = ShotManifest.Parse(File.ReadAllText(Need("--shots")));
            var (references, outFolder) = (Need("--references"), Need("--out"));
            var spots = manifest.Select(option("--only")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? []);
            var ours = option("--ours") ?? Path.Combine(outFolder, "ours");
            Directory.CreateDirectory(ours);
            var notDrawn = option("--ours") is null ? DrawAll(spots, references, Need("--game"), outFolder, ours, option("--draw-with") ?? Environment.ProcessPath!) : [];
            var baseline = Path.Combine(references, "baseline");
            var results = spots.Select(s => (Spot: s, Verdict: notDrawn.Contains(s.Name) ? null : Compare(s, references, ours, baseline, manifest.Tolerance))).ToList();
            var sheets = WriteSheets(results, references, ours, baseline, outFolder);
            // the build's commit: the program's own, else the one the script names (a Debug build does not know its own)
            var commit = ProductVersion.Commit != "unknown" ? ProductVersion.Commit : option("--commit") ?? "unknown";
            var regions = results.Where(r => r.Verdict is not null && r.Spot.Region is not null).Select(r => Region(r.Spot, references, ours)).ToList();
            var summary = Summary(results, manifest.Tolerance, sheets, Accepted(baseline), commit, regions);
            File.WriteAllText(Path.Combine(outFolder, "summary.md"), summary);
            Console.WriteLine(summary);
            if (arguments.Contains("--accept"))
            {
                Accept(results.Where(r => r.Verdict is not null).Select(r => r.Spot.Name), ours, baseline, commit);
            }
            return results.Any(r => r.Verdict is null || r.Verdict.Fails) ? 1 : 0;
        }
        catch (Exception e) when (e is ArgumentException or FormatException or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine("shots: " + e.Message);
            return 2;
        }
    }

    /// <summary>The spot's verdict: ours against the original's frame and against the accepted baseline (when there is one).</summary>
    internal static ShotVerdict Compare(ShotSpot spot, string references, string ours, string baseline, ShotTolerance tolerance)
    {
        var original = Original(spot, references);
        var mine = ShotPicture.Load(Path.Combine(ours, spot.Name + ".png"));
        var basePath = Path.Combine(baseline, spot.Name + ".png");
        var before = File.Exists(basePath) ? ShotPicture.Load(basePath) : null;
        return ShotVerdict.Judge(ShotMeasure.Compare(original, mine, spot.Pointer), before is null ? null : ShotMeasure.Compare(original, before, spot.Pointer),
            before is null ? null : ShotMeasure.Compare(before, mine), tolerance);
    }

    // a spot's region: its mean colour in ours and in the original, and their block difference, as a line of the summary
    private static string Region(ShotSpot spot, string references, string ours)
    {
        var r = spot.Region!;
        var original = Original(spot, references).Crop(r[0], r[1], r[2], r[3]);
        var mine = ShotPicture.Load(Path.Combine(ours, spot.Name + ".png")).Crop(r[0], r[1], r[2], r[3]);
        string Colour((double R, double G, double B) c) => FormattableString.Invariant($"({c.R:0}, {c.G:0}, {c.B:0})");
        // new: Tools 1: the original's pointer as the region sees it (the region's means still hold it)
        int[]? pointer = spot.Pointer is { } p ? [p[0] - r[0], p[1] - r[1], p[2], p[3]] : null;
        return FormattableString.Invariant(
            $"| {spot.Name} | {spot.RegionWhat} | {Colour(ShotMeasure.Mean(mine))} | {Colour(ShotMeasure.Mean(original))} | {ShotMeasure.Compare(original, mine, pointer).Overall:0.0} |");
    }

    private static ShotPicture Original(ShotSpot spot, string references) =>
        ShotPicture.Load(Path.Combine(references, spot.Original)).Crop(spot.Crop[0], spot.Crop[1], spot.Crop[2], spot.Crop[3]);

    // draws every spot: one start of the host a scene file (all its frames) or tour; the names of the spots not drawn
    private static HashSet<string> DrawAll(IReadOnlyList<ShotSpot> spots, string references, string game, string outFolder, string ours, string program)
    {
        var draw = Path.Combine(outFolder, "draw");
        Directory.CreateDirectory(draw);
        var failed = new HashSet<string>();
        using var log = new StreamWriter(Path.Combine(outFolder, "draw.log"));
        foreach (var group in spots.Where(s => s.Draw == "scene").GroupBy(s => (s.Scene, s.Crop[2], s.Crop[3], s.ViewDistance)))
        {
            var (scene, width, height, tiles) = group.Key;
            List<string> args = ["--scene", Path.Combine(references, scene!), "--game", game, "--renderer", "gpu", "--size", $"{width}x{height}", "--gamma", "1",
                "--view-distance", tiles.ToString(CultureInfo.InvariantCulture)];
            foreach (var spot in group)
            {
                args.AddRange(["--png", spot.Frame.ToString(CultureInfo.InvariantCulture), Path.Combine(ours, spot.Name + ".png")]);
            }
            Start(program, args, log);
        }
        foreach (var group in spots.Where(s => s.Draw == "tour").GroupBy(s => (s.Tour, s.Saves, s.Crop[2], s.Crop[3])))
        {
            var (tour, saves, width, height) = group.Key;
            var folder = Path.Combine(draw, $"tour-{tour}");
            Start(program, ["--menu-pictures", folder, "--gpu-pictures", "--tour", tour!, "--game", game, "--saves", Path.Combine(references, saves!),
                "--settings", Path.Combine(draw, "settings.json"), "--no-launcher", "--no-sound", "--size", $"{width}x{height}"], log);
            foreach (var spot in group.Where(s => File.Exists(Path.Combine(folder, s.Stop + ".png"))))
            {
                File.Copy(Path.Combine(folder, spot.Stop + ".png"), Path.Combine(ours, spot.Name + ".png"), overwrite: true);
            }
        }
        foreach (var spot in spots.Where(s => !File.Exists(Path.Combine(ours, s.Name + ".png"))))
        {
            failed.Add(spot.Name);
            log.WriteLine($"not drawn: {spot.Name}");
        }
        return failed;
    }

    // starts the host without a window (SDL's dummy video driver) and waits; its output goes to the log
    private static void Start(string program, List<string> args, StreamWriter log)
    {
        var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        args.ForEach(start.ArgumentList.Add);
        start.Environment["SDL_VIDEODRIVER"] = "dummy";
        log.WriteLine("> " + program + " " + string.Join(" ", args));
        Console.WriteLine("shots: drawing " + string.Join(" ", args.Take(2)));
        using var process = Process.Start(start) ?? throw new IOException("cannot start " + program);
        var errors = process.StandardError.ReadToEndAsync();
        log.WriteLine(process.StandardOutput.ReadToEnd());
        process.WaitForExit();
        log.WriteLine(errors.Result);
        log.WriteLine($"exit {process.ExitCode}");
        log.Flush();
    }

    // a sheet a group: original | ours | ours - original | ours - baseline
    private static List<string> WriteSheets(List<(ShotSpot Spot, ShotVerdict? Verdict)> results, string references, string ours, string baseline, string outFolder)
    {
        var sheets = new List<string>();
        foreach (var group in results.Where(r => r.Verdict is not null).GroupBy(r => r.Spot.Group))
        {
            var rows = group.Select(r =>
            {
                var original = Original(r.Spot, references);
                var mine = ShotPicture.Load(Path.Combine(ours, r.Spot.Name + ".png"));
                var basePath = Path.Combine(baseline, r.Spot.Name + ".png");
                var moved = File.Exists(basePath) ? ShotMeasure.Difference(ShotPicture.Load(basePath), mine) : ShotPicture.Filled(mine.Width, mine.Height, 0, 0, 0);
                var text = $"{r.Spot.Name}  {r.Verdict!.Status}  to the original {r.Verdict.ToOriginal}" + (r.Verdict.Moved is { } m ? $"  moved {m}" : "");
                return new ShotSheet.Row(text, [original, mine, ShotMeasure.Difference(original, mine), moved]);
            }).ToList();
            var path = Path.Combine(outFolder, $"sheet-{group.Key}.png");
            File.WriteAllBytes(path, ShotSheet.Compose(rows).Png());
            sheets.Add(path);
        }
        return sheets;
    }

    /// <summary>The run's summary as markdown: a line a spot, then the sheets.</summary>
    internal static string Summary(IReadOnlyList<(ShotSpot Spot, ShotVerdict? Verdict)> results, ShotTolerance tolerance, IReadOnlyList<string> sheets, string accepted,
        string commit, IReadOnlyList<string>? regions = null)
    {
        string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        var text = new StringBuilder();
        var fails = results.Count(r => r.Verdict is null || r.Verdict.Fails);
        text.AppendLine($"# Shots: {ProductVersion.Line} (commit {commit})").AppendLine();
        text.AppendLine($"{results.Count} spots, {fails} failing. Baseline: {accepted}. Tolerance: moved {F(tolerance.Moved)}, worse {F(tolerance.Worse)} "
            + "(mean block colour difference, 0 to 255, bands top / middle / bottom (whole)).").AppendLine();
        text.AppendLine("| spot | clock, heading | to the original | baseline to the original | moved from the baseline | status |");
        text.AppendLine("|---|---|---|---|---|---|");
        foreach (var (spot, verdict) in results)
        {
            var status = verdict is null ? "**not drawn**" : verdict.Fails ? $"**{verdict.Status}**" + (verdict.Closer ? " (closer)" : "") : verdict.Status.ToString();
            var where = spot.Draw == "tour" ? $"stop {spot.Stop}" : $"{(spot.Clock.Length > 0 ? spot.Clock + ", " : "")}h{spot.Heading}";
            text.AppendLine($"| {spot.Name} | {where} | {verdict?.ToOriginal.ToString() ?? "-"} | {verdict?.BaselineToOriginal?.ToString() ?? "-"} "
                + $"| {verdict?.Moved?.ToString() ?? "-"} | {status} |");
        }
        if (regions is { Count: > 0 })
        {
            text.AppendLine().AppendLine("Regions (mean colour, 0 to 255; the block difference as above):").AppendLine();
            text.AppendLine("| spot | region | ours | the original | difference |").AppendLine("|---|---|---|---|---|");
            regions.ToList().ForEach(line => text.AppendLine(line));
        }
        text.AppendLine().AppendLine("Sheets (the original | ours | ours - original x4 | ours - baseline x4):").AppendLine();
        sheets.ToList().ForEach(s => text.AppendLine($"- `{s}`"));
        return text.ToString();
    }

    // the baseline's note: when and from which build it was accepted
    private static string Accepted(string baseline) =>
        File.Exists(Path.Combine(baseline, "accepted.txt"))
            ? string.Join("; ", File.ReadAllLines(Path.Combine(baseline, "accepted.txt")).Where(l => l.Trim().Length > 0)) : "none yet";   // every acceptance

    // this run's pictures become the baseline (only the spots compared in it)
    private static void Accept(IEnumerable<string> names, string ours, string baseline, string commit)
    {
        Directory.CreateDirectory(baseline);
        var list = names.ToList();
        list.ForEach(n => File.Copy(Path.Combine(ours, n + ".png"), Path.Combine(baseline, n + ".png"), overwrite: true));
        // new: Tools 1: a line a acceptance, the earlier lines kept (two workers may accept their own spots)
        File.AppendAllText(Path.Combine(baseline, "accepted.txt"),
            $"accepted {DateTime.Now:yyyy-MM-dd HH:mm} from commit {commit} ({list.Count} spots: {string.Join(", ", list)}){Environment.NewLine}");
        Console.WriteLine($"shots: {list.Count} pictures accepted as the baseline in {baseline}");
    }
}
