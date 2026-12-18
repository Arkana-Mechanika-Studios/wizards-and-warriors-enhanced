using WW.Recording.Marks;
using WW.Runner.Assets;

namespace WW.Host.Common;

/// <summary>
/// <c>--walk --report FILE --mark N --game DIR [--png OUT] [--any-build] [--packs DIR] [--any-packs] [--mods ID,...]</c>: plays a problem report's recording to the frame of its glitch mark N, draws that
/// frame with the software renderer (no window), asks what is under each of the mark's points and says whether it is what the player's mark holds; with
/// <c>--png</c> the picture is written with a cross at each point (rewrite/public/the project's design notes).
/// </summary>
// new: no original counterpart; the replay of a report stops at a mark and draws it
internal static class MarkViewer
{
    /// <summary>What the replay finds under one point of a mark.</summary>
    /// <param name="Spot">The mark's point.</param>
    /// <param name="Pick">The software renderer's pick under it now.</param>
    /// <param name="Facts">The facts of that pick.</param>
    /// <param name="SameAsMark">Its pick and tag are the mark's, or the mark's point is on an interface element (which hides the world: the replay draws no interface) (a mark made in a GPU window may differ at an edge: the renderers' picks agree on most pixels, not all).</param>
    // new: not in the original; a replayed mark's spot as seen again
    internal sealed record Seen(MarkSpot Spot, int Pick, PointFacts Facts, bool SameAsMark);

    /// <summary>Runs the command line's replay to a mark; returns the exit code (0 reached and the game is the marked one, 3 not).</summary>
    public static int Run(Func<string, string?> option, string[] arguments)
    {
        var file = option("--report") ?? throw new ArgumentException("--report FILE is required");
        var game = new DirectoryGameFiles(option("--game") ?? throw new ArgumentException("--game DIR is required"));
        var report = ReportFile.Read(file);
        var header = report.Recording.Header;
        if (!arguments.Contains("--any-build") && (header.Program != ProductVersion.Text || (header.Commit != ProductVersion.Commit && header.Commit != "unknown" && ProductVersion.Commit != "unknown")))
        {
            Console.WriteLine($"replay refused: the recording was made by {header.Program} ({header.Commit}); this is {ProductVersion.Text} ({ProductVersion.Commit}); --any-build plays it anyway");
            return 3;
        }
        // the mods the recording played, from --packs DIR (Packs.PackRecords)
        var packs = Packs.PackRecords.ForReplay(header, game, option("--packs")?.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries) ?? [],
            option("--mods")?.Split(',', StringSplitOptions.RemoveEmptyEntries) ?? [], arguments.Contains("--any-packs"));
        foreach (var line in packs.Lines)
        {
            Console.WriteLine(line);
        }
        if (packs.Refusal is { } refusal)
        {
            Console.WriteLine(refusal);
            return 3;
        }
        // the look mods the settings file ticks (--packs DIR's, else those installed) play over the replay as over the player's game: the load keeps them beside
        // the save's own mods (ModsAtLoad) and the picture draws them; no hash changes with them (v14c)
        var settingsPath = SettingsFile.PathOf(option);
        var files = packs.Files.Playing(Packs.ModPacks.Looks(SettingsFile.Read(settingsPath).Packs, settingsPath, option("--packs"), game));
        using var reached = MarkReplay.Run(report.Recording, report.Marks, files, int.Parse(option("--mark") ?? "1", System.Globalization.CultureInfo.InvariantCulture));
        Console.WriteLine(reached.Message);
        if (!reached.Frame.Reached)
        {
            return 3;
        }
        var picture = new Framebuffer(640, 480);
        var seen = Look(reached, files, picture);
        foreach (var s in seen)
        {
            Console.WriteLine($"spot at window {s.Spot.WindowX},{s.Spot.WindowY}: {(s.SameAsMark ? "same as the mark" : "differs from the mark")}: " + string.Join(" | ", s.Facts.Lines()));
        }
        if (option("--png") is { } png)
        {
            File.WriteAllBytes(png, PngWriter.Encode(picture));
            Console.WriteLine("picture -> " + png);
        }
        return reached.SameGame ? 0 : 3;
    }

    /// <summary>Draws the reached frame into <paramref name="picture"/> (640 x 480, the software renderer) and reads what is under each of the mark's points; crosses mark the points.</summary>
    public static IReadOnlyList<Seen> Look(MarkReplay.Reached reached, IGameFiles files, Framebuffer picture)
    {
        var (game, scene, mark) = (reached.Frame.Game!, reached.Frame.Output.Scene, reached.Mark);
        new SceneRenderer(new SceneAssets(game.Files ?? files), game.ModelNames, game.BspNames).Render(scene, picture);    // the game's mods' pictures and models
        var seen = new List<Seen>();
        foreach (var spot in mark.Spots)
        {
            // the window's point in the 640 x 480 picture (the picture is the scene's own view: the same proportion)
            var (x, y) = (spot.WindowX * picture.Width / Math.Max(1, mark.WindowWidth), spot.WindowY * picture.Height / Math.Max(1, mark.WindowHeight));
            var pick = picture.PickAt(x, y);
            var facts = InspectFacts.Of(game, scene, pick);
            seen.Add(new Seen(spot, pick, facts, spot.Facts.Interface.Length > 0 || (pick == spot.Facts.Pick && facts.Tag == spot.Facts.Tag)));
        }
        var canvas = new FramebufferCanvas(picture);
        foreach (var s in seen)
        {
            var (x, y) = (s.Spot.WindowX * picture.Width / Math.Max(1, mark.WindowWidth), s.Spot.WindowY * picture.Height / Math.Max(1, mark.WindowHeight));
            canvas.Fill(x - 6, y, x + 6, y, (255, 90, 60));
            canvas.Fill(x, y - 6, x, y + 6, (255, 90, 60));
        }
        return seen;
    }
}
