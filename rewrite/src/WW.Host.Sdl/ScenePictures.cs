using WW.Host.Sdl.Gpu;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;

namespace WW.Host.Sdl;

/// <summary>
/// Pictures of a scene file (a recording of the original's own scene data) drawn by the GPU renderer: the same camera and objects
/// the original drew, so a picture lies beside the original's capture of the same moment. <c>--list-still</c> prints the
/// stretches where the camera stood still (a capture taken in one shows that view).
/// </summary>
// new: no original counterpart; a host tool
internal static class ScenePictures
{
    private const int StillFrames = 20;

    /// <summary>
    /// Draws the asked frames of the recording into PNG files, at the picture's <paramref name="gamma"/> (1: none, as the original with its brightness at 0), with the
    /// original's <paramref name="viewDistance"/> in tiles when it was recorded (its graphics options: 8 to 16).
    /// </summary>
    public static unsafe void Draw(SceneRecording recording, SceneAssets assets, (int Frame, string Path)[] requests, int width, int height, int msaa, float gamma = 1f,
        int viewDistance = 12)
    {
        SDL.SDL3.SDL_Init(SDL.SDL_InitFlags.SDL_INIT_VIDEO);
        var gpu = GpuDevice.TryCreate(null, msaa, true, out var why) ?? throw new InvalidOperationException("no GPU device: " + why);
        using var drawing = new GpuDrawing(gpu, assets, recording.ModelNames, recording.BspNames, width, height, gamma) { RecordedViewDistance = viewDistance };
        var replay = new SceneReplay(recording);
        foreach (var (frame, path) in requests.OrderBy(r => r.Frame))
        {
            var scene = replay.Advance(new FrameInput((uint)frame, 16, 0, 0, 0, -1)).Scene;
            drawing.World(scene, Runner.Walk.WalkOverlay.Empty, ViewPoint.Of(scene.Camera), "", cursor: null);
            var (w, h, rgba) = drawing.Picture;
            File.WriteAllBytes(path, PngWriter.Encode(w, h, rgba));
            Console.WriteLine($"frame {frame} (time {scene.TimeMs} ms, clock {scene.Atmosphere.WorldClock}, fog {scene.Atmosphere.FogColor} {scene.Atmosphere.FogPercent}, heading {Gpu.SkyPass.Turns(ViewPoint.Of(scene.Camera)):F1}) -> {path}");
        }
    }

    /// <summary>Prints the stretches of at least <see cref="StillFrames"/> frames where the camera did not move.</summary>
    public static void ListStill(SceneRecording recording)
    {
        var replay = new SceneReplay(recording);
        var (first, last) = (0, default(SceneCamera));
        for (var frame = 0; frame <= replay.FrameCount; frame++)
        {
            var camera = frame < replay.FrameCount ? replay.Advance(new FrameInput((uint)frame, 16, 0, 0, 0, -1)).Scene.Camera : default;
            if (frame == replay.FrameCount || camera != last)
            {
                if (frame - first >= StillFrames)
                {
                    Console.WriteLine($"still: frames {first} to {frame - 1} at {last.Position}");
                }
                (first, last) = (frame, camera);
            }
        }
    }
}
