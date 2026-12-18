using WW.HostApi;
using WW.Runner;
using WW.Runner.Prototype;

namespace WW.Host.Sdl;

/// <summary>
/// The SDL3 host's loop for the frame-loop prototype: each turn it presents (which also polls SDL's events), gives the next scripted input
/// to the runner and hashes the output, so its per-frame hashes can be compared with the headless and the engine-style host
///. The picture is only a colour per screen and a dot per object: drawing is not what is tested.
/// Options: --frames N (default 3000), --seed S (default 1), --quit-from Q (default N - 60), --hashes OUT.txt, --draw-every N (default 1).
/// </summary>
// new: no original counterpart; the SDL host's driver of GameRunner
internal static class PrototypeLoop
{
    /// <summary>Runs the prototype to its end (or the window's close, or the frame limit) and prints the combined hash.</summary>
    public static void Run(Func<string, string?> option, int width, int height)
    {
        var maxFrames = uint.Parse(option("--frames") ?? "3000");
        var seed = uint.Parse(option("--seed") ?? "1");
        var quitFrom = uint.Parse(option("--quit-from") ?? (maxFrames - 60).ToString());
        var drawEvery = uint.TryParse(option("--draw-every"), out var every) ? every : 1;
        using var hashes = option("--hashes") is { } hashPath ? new StreamWriter(hashPath) : null;
        using var window = new SdlWindow($"{ProductVersion.Name} frame-loop prototype", width, height);
        using var runner = new GameRunner(PrototypeGame.Main);
        var picture = new Framebuffer(width, height);
        var combined = FrameHasher.CombinedStart;
        uint played = 0;
        while (played < maxFrames)
        {
            var output = runner.Advance(InputScript.For(seed, played, quitFrom));
            var hash = FrameHasher.Hash(output);
            hashes?.WriteLine($"{output.FrameNumber} {hash:X16}");
            combined = FrameHasher.Combine(combined, hash);
            played++;
            if (output.Ended)
            {
                break;
            }
            if (drawEvery > 0 && output.FrameNumber % drawEvery == 0)
            {
                Draw(output, picture);
                if (!window.Present(picture))
                {
                    break;
                }
            }
        }
        Console.WriteLine($"sdl host: {played} frames, combined hash {combined:X16}");
    }

    // A colour per screen (the cursor shape tells which) and a white dot per object, with the world origin at the picture's centre.
    private static void Draw(in FrameOutput output, Framebuffer picture)
    {
        var shade = (byte)(output.CursorShape * 60);
        picture.Clear(shade, 40, (byte)(200 - shade));
        foreach (var o in output.Scene.ObjectSpan)
        {
            var x = (picture.Width / 2) + ((int)o.Position.X / 8);
            var y = (picture.Height / 2) + ((int)o.Position.Z / 8);
            if (x >= 0 && y >= 0 && x < picture.Width && y < picture.Height)
            {
                picture.Rgba.AsSpan(((y * picture.Width) + x) * 4, 3).Fill(255);
            }
        }
    }
}
