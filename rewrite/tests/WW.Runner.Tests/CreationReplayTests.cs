using WW.TestSupport;
using WW.Content.Saves;
using WW.Runner.Assets;
using WW.Runner.Replay;
using WW.Runner.Screens;
using Xunit;

namespace WW.Runner.Tests;

/// <summary>
/// Party creation and the inn played over the scripted creation tour: every
/// recorded turn of the four creations equals the original's in the request, its field table, the member being made and the generator's seed, and each
/// member's record equals the one the original wrote to its roster file, byte for byte.
/// </summary>
public sealed class CreationReplayTests
{
    internal const string TourFolder = "creation-tour-20261115";
    private const int RecordBytes = 10232, RosterHeader = 120, PlayerBytes = 4;

    internal static string? Folder() =>
        WalkGameTests.GameFolder() is { } game && Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", TourFolder)) is var folder && Directory.Exists(folder) ? folder : null;

    [Fact]
    public void TheInnAndItsCreationsHoldEveryTurnAndWriteTheOriginalsRoster()
    {
        if (Folder() is not { } folder || WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(TourFolder) is not { } turns)
        {
            Console.WriteLine("NOT RUN: no game folder or no creation tour recording");
            return;
        }
        var result = InnReplay.Run(turns, CreationContent.Load(new FolderGameFiles(game)));
        foreach (var s in result.Screens)
        {
            Console.WriteLine($"{s.Screen}: {s.Turns} turns; " + string.Join("; ", s.Parts.Select(p => $"{p.Part} {p.Held}/{p.Equal} {p.FirstDifference}")));
        }
        Console.WriteLine($"creations {result.Creations}, made {result.Created}; turns reseeded (the 3D model's draws, a recorded seam): {result.Reseeded}; left {result.Left}");
        var original = File.ReadAllBytes(Path.Combine(folder, "ROSTER.DAT"));
        var product = result.Roster.Bytes();
        var differ = Enumerable.Range(0, Math.Min(original.Length, product.Length)).Where(i => original[i] != product[i]).ToArray();
        Console.WriteLine($"roster: {original.Length} / {product.Length} bytes, {differ.Length} differ {string.Join(" ", differ.Take(12).Select(i => $"+{i}"))}");
        Assert.All(result.Screens, s => Assert.True(s.AllHeld, string.Join("; ", s.Parts.Where(p => p.Equal != s.Turns).Select(p => $"{s.Screen} {p.Part}: {p.FirstDifference}"))));
        Assert.Equal((5, 4), (result.Creations, result.Created));
        Assert.True(result.Left);
        Assert.Equal(original, product);
    }

    /// <summary>
    /// The skills' picks: one human
    /// warrior whose first skill takes two of the three picks and a second skill the third; two clicks on skills after the last pick (the original ignores
    /// them: the pick waits for the continue ball); the back ball, which undoes all three picks; then one skill takes all three (level 2). Every recorded
    /// creation and inn turn equals the original's (request, field table, the member's skill points and record hash) and the roster equals its bytes.
    /// </summary>
    [Fact]
    public void TheSkillPicksMayFallOnOneSkillAndTheBackBallUndoesThemAll()
    {
        const string folderName = "creation-skills-20261203";
        if (WalkGameTests.GameFolder() is not { } game || SessionReplayTests.ScreenTurns(folderName) is not { } turns)
        {
            Console.WriteLine("NOT RUN: no game folder or no creation skills recording");
            return;
        }
        var folder = Path.GetFullPath(Path.Combine(game, "..", "..", "recordings", folderName));
        var result = InnReplay.Run(turns, CreationContent.Load(new FolderGameFiles(game)));
        foreach (var s in result.Screens)
        {
            Console.WriteLine($"{s.Screen}: {s.Turns} turns; " + string.Join("; ", s.Parts.Select(p => $"{p.Part} {p.Held}/{p.Equal} {p.FirstDifference}")));
        }
        Assert.All(result.Screens, s => Assert.True(s.AllHeld, string.Join("; ", s.Parts.Where(p => p.Equal != s.Turns).Select(p => $"{s.Screen} {p.Part}: {p.FirstDifference}"))));
        Assert.Equal((1, 1), (result.Creations, result.Created));
        Assert.Equal(File.ReadAllBytes(Path.Combine(folder, "ROSTER.DAT")), result.Roster.Bytes());
    }
}
