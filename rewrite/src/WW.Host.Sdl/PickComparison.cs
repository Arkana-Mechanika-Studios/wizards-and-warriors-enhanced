using WW.Host.Sdl.Gpu;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Host.Sdl;

/// <summary>
/// <c>--pick-compare FRAMES</c>: plays the scripted walk and asks the software renderer and the GPU renderer what the game's camera has under a grid of pixels
/// of a 640 x 480 picture (the 4:3 view, where both see the same), every tenth frame. Prints how often the codes and the game's tags they stand for agree, and the kinds of disagreement: the GPU's pick
/// replaces the software one in the window, and the rules read it.
/// </summary>
// new: no original counterpart; a host check
internal static class PickComparison
{
    private const int Width = 640, Height = 480, Columns = 32, Rows = 24, Every = 10;

    /// <summary>Runs the comparison over the walk's first <paramref name="frames"/> frames.</summary>
    public static void Run(WalkGame game, SceneAssets assets, GpuDevice gpu, Func<uint, FrameInput> script, uint frames)
    {
        using var renderer = new GpuRenderer(gpu, assets, game.ModelNames, game.BspNames);
        var software = new SceneRenderer(assets, game.ModelNames, game.BspNames);
        var picture = new Framebuffer(Width, Height);
        int same = 0, sameTag = 0, total = 0;
        var kinds = new Dictionary<string, int>();
        for (uint frame = 0; frame < frames; frame++)
        {
            var output = game.Frame(script(frame));
            if (frame % Every != 0 || output.Screen.Kind != ScreenKind.None)
            {
                continue;
            }
            software.Render(output.Scene, picture);
            for (var row = 0; row < Rows; row++)
            {
                for (var column = 0; column < Columns; column++)
                {
                    var (x, y) = ((column * Width / Columns) + (Width / Columns / 2), (row * Height / Rows) + (Height / Rows / 2));
                    var cpu = picture.PickAt(x, y);
                    var gpuPick = renderer.Pick(output.Scene, Width, Height, (x, y));
                    total++;
                    sameTag += game.Scene.TagOf(cpu) == game.Scene.TagOf(gpuPick) ? 1 : 0;
                    if (cpu == gpuPick)
                    {
                        same++;
                        continue;
                    }
                    var kind = $"{Kind(cpu)} -> {Kind(gpuPick)}";
                    kinds[kind] = kinds.GetValueOrDefault(kind) + 1;
                }
            }
        }
        Console.WriteLine($"pick compare: {same} of {total} pixels agree ({100.0 * same / Math.Max(1, total):F2} %); the game's tag (what the rules read) agrees on {sameTag} ({100.0 * sameTag / Math.Max(1, total):F2} %)");
        foreach (var (kind, count) in kinds.OrderByDescending(k => k.Value))
        {
            Console.WriteLine($"  software {kind} (GPU): {count}");
        }
    }

    private static string Kind(int pick) => pick == ScenePick.None ? "nothing" : ScenePick.IsBspModel(pick) ? "building" : "object";
}
