using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Headless;

/// <summary>The headless host's run of the visible walk: the scripted input through the game thread, the per-frame hash, and where the party ended.</summary>
// new: no original counterpart; the headless host's driver of WalkGame
internal static class WalkHost
{
    private const uint DefaultFrames = 600;

    /// <summary>Runs the scripted walk and prints the combined hash.</summary>
    public static void Run(Func<string, string?> option)
    {
        var savePath = option("--save") ?? throw new ArgumentException("--save FILE is required");
        var gamePath = option("--game") ?? throw new ArgumentException("--game DIR is required");
        var frames = uint.TryParse(option("--frames"), out var n) ? n : DefaultFrames;
        using var hashes = option("--hashes") is { } path ? new StreamWriter(path) : null;
        var start = LevelLoader.LoadSave(File.ReadAllBytes(savePath), new GameFolderFiles(gamePath));
        // --steer M steers member M, leading its row (STAND-IN(-): a click on its portrait)
        start = int.TryParse(option("--steer"), out var steer) ? LevelLoader.Steered(start, steer) : start;
        var place = option("--place")?.Split(',').Select(t => float.Parse(t, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        // --effect KIND@FRAME[:SPELL],... starts effects at the nearest creature (STAND-IN(-): a creature's cast)
        var game = new WalkGame(place is null ? start : LevelLoader.Placed(start, place)) { EffectsAt = WalkScript.ParseEffects(option("--effect")) };
        // --spell ROW readies that row of the spell table for the steered member (STAND-IN(-): the spell book); a click on a creature casts it
        if (int.TryParse(option("--spell"), out var spell))
        {
            game.ReadySpell(spell);
        }
        // --arm-bow N gives the steered member a bow and N arrows (STAND-IN(-): the inventory screen); --disarm FRAMES presses the disarming key
        if (int.TryParse(option("--arm-bow"), out var arrows))
        {
            game.ArmWithBow(arrows);
        }
        var disarmAt = WalkScript.ParseFrames(option("--disarm"));
        var lookDown = WalkScript.ParseHold(option("--look-down"));
        var clicks = ScriptedClick.ParseAll(option("--use"));
        // --answer FRAME:N,... presses the answer key N at FRAME (N 1 the first answer)
        var answers = ScriptedClick.ParseAll(option("--answer"));
        uint? fightAt = uint.TryParse(option("--fight"), out var f) ? f : null;
        var idle = Environment.GetCommandLineArgs().Contains("--idle");
        var itemAt = WalkScript.ParseFrames(option("--item"));
        var forward = WalkScript.ParseHold(option("--hold"));
        // --fight-clock FRAMES presses the fight clock's key (the original's t: turn-based and real time switch)
        var fightClockAt = WalkScript.ParseFrames(option("--fight-clock"));
        using var runner = new GameRunner(game.Main);
        var combined = FrameHasher.CombinedStart;
        for (uint frame = 0; frame < frames; frame++)
        {
            var output = runner.Advance(WalkScript.For(frame, clicks, fightAt, idle, itemAt, forward, disarmAt, lookDown, answers, fightClockAt));
            var hash = FrameHasher.Hash(output);
            hashes?.WriteLine($"{output.FrameNumber} {hash:X16}");
            combined = FrameHasher.Combine(combined, hash);
        }
        runner.Advance(WalkScript.Close(frames));
        var leader = game.Scene.Leader;
        Console.WriteLine($"switches on: {string.Join(",", game.SwitchesOn)}");
        Console.WriteLine(game.FightSummary);
        Console.WriteLine(game.ItemSummary);
        Console.WriteLine(game.NpcSummary);
        // the dialog window's lines as the overlay shows them at the end
        foreach (var line in game.LastOverlay.Lines)
        {
            Console.WriteLine($"dialog: {line}");
        }
        Console.WriteLine($"the party stands at {leader.Position.X:F1}, {leader.Position.Y:F1}, {leader.Position.Z:F1}; view height {game.Scene.ViewHeight:F1}");
        Console.WriteLine($"headless host: {frames} frames, combined hash {combined:X16}");
    }

    // new: the headless host's IGameFiles; hosts read files themselves, the runner does no I/O
    internal sealed class GameFolderFiles(string root) : IGameFiles
    {
        public bool Exists(string path) => File.Exists(Path.Combine(root, path));

        public byte[] Read(string path) => File.ReadAllBytes(Path.Combine(root, path));
    }
}
