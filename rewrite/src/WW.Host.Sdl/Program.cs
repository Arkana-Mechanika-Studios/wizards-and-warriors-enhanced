using WW.Host.Sdl;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;

// new: SDL3 host of the scene viewer; plays a scene file (a recording of the original's draw data) through the runner and draws it.
// usage: WW.Host.Sdl --scene FILE.wwsc --game GAMEDIR [--hashes OUT.txt] [--max N] [--draw-every N] [--png FRAME OUT.png]...
//   --scene       scene file written by the port scene tap
//   --game        a game folder COPY (terrain, buildings, models are read from it)
//   --hashes      write "frame hash" per frame (FrameHasher); the last line of stdout is the combined hash, the same number the headless host prints
//   --max N       play only the first N frames
//   --draw-every  draw and present every N-th frame (0 = never; the window still opens); default 1
//   --size WxH    picture size, default 640x480 (the original shows its 3D view in 440x378 of its 640x480 screen)
//   --png         instead of a window: draw that frame (0-based index in the file) into a PNG file; may be repeated
//   --prototype   instead of a scene: run the frame-loop prototype (PrototypeLoop.cs); --scene and --game are not needed
//   --walk        instead of a scene: the visible walk from a save (WalkLoop.cs): --save FILE --game DIR [--frames N] [--script] [--draw-every N] [--place X,Y,Z,HEADING] [--png FRAME OUT.png]... [--idle] [--profile] [--press-every N] [--use FRAME:PICK[,FRAME:PICK...]] (with --script or --png: clicks on ScenePick codes) [--fight FRAME] (the fight key at that frame) [--item FRAME[,FRAME...]] [--hold FROM-TO] (the item key at those frames, the forward key held)
//                 in the window the F key toggles the steered member's fight ready mode; then a left click on a creature orders a blow;
//                 the I key readies the steered member's next carried item; then a click on a locked switch tries it as the key
//                 [--arm-bow N] arms the steered member with a bow; [--steer M] steers member M; [--spell ROW] readies that spell table row, and a click
//                 on a creature casts it
//   --log-window  opens a console window for the messages (the program has none of its own; started from a terminal, the messages show there)
//   --shots       the shots' check: --shots MANIFEST --references DIR --game DIR --out DIR [--only NAME,...] [--accept] (WW.Host.Common/Shots/ShotRun.cs, rewrite/shots.ps1)
//   --version     print the product's name and version and end
//   --gpu-driver  vulkan or direct3d12 (the GPU renderer's; default Vulkan where it runs, else SDL's choice)
//   (none of --scene, --walk, --prototype) the main menu: continue, new game (STAND-IN(-): a starting save), load, settings, quit; [--settings FILE]
//                 [--game DIR] [--saves DIR] [--new-game FILE] [--menu-layout FILE] [--menu-pictures DIR] (the menus drawn to PNG files) and the display flags
//                 the launcher (the settings screen: the game folder, the saves, the display, the sound) shows before the menu on a first start, when the game folder is missing or holds no game,
//                 [--report-at N] a scripted run packs a problem report after N frames of a walk, as Ctrl-F12 does (reports\ beside the settings file)
//                 [--mark-at N:X,Y:NOTE] a scripted run marks a glitch after N frames as Ctrl-F11 does (a click at window pixel X,Y and the note typed), [--mark-pictures DIR]
//                 writes the inspect box's and the marker's pictures there (the software renderer's); --walk --report FILE --mark N --game DIR [--png OUT] plays a report to that mark and draws it
//                 or when asked: [--setup] or Shift held; [--no-launcher] never; [--launcher-pictures DIR] draws its pages to PNG files
// SDL_VIDEODRIVER=dummy runs without a display.
// no console window opens with the program: the output goes to the terminal it was started from, to a redirect, or to the --log-window console (ConsoleWindow)
ConsoleWindow.Connect(ownWindow: args.Contains("--log-window"));
// on Linux, the libSDL3.so.0 beside the program first, then the system's (SdlLibrary); before any SDL call
SdlLibrary.Use();
var arguments = args;
string? Option(string name) => Array.IndexOf(arguments, name) is var at and >= 0 && at + 1 < arguments.Length ? arguments[at + 1] : null;

// --version prints the product's name and version (ProductVersion.cs) and ends; nothing else starts
if (arguments.Contains("--version"))
{
    Console.WriteLine(ProductVersion.Line);
    return;
}

// --gpu-driver vulkan|direct3d12: the GPU renderer's driver (SDL_GPU_DRIVER; default Vulkan where it runs, else SDL's choice); the host embeds DXIL and SPIR-V shaders (WW.Host.Sdl.csproj)
if (Option("--gpu-driver") is { } driver)
{
    SDL.SDL3.SDL_SetHint(SDL.SDL3.SDL_HINT_GPU_DRIVER, driver);
}

var size = (Option("--size") ?? "640x480").Split('x').Select(int.Parse).ToArray();
var (PictureWidth, PictureHeight) = (size[0], size[1]);
if (arguments.Contains("--prototype"))
{
    PrototypeLoop.Run(Option, PictureWidth, PictureHeight);
    return;
}
// new: --shots MANIFEST ...: the shots' check, our pictures of fixed spots drawn and compared with the original's and our accepted baseline (ShotRun)
if (Option("--shots") is not null)
{
    Environment.ExitCode = WW.Host.Common.Shots.ShotRun.Run(Option, arguments);
    return;
}
// --walk --report FILE --mark N: a problem report's recording played to a glitch mark's frame and drawn there (MarkViewer)
if (arguments.Contains("--walk") && Option("--report") is not null)
{
    Environment.ExitCode = MarkViewer.Run(Option, arguments);
    return;
}
// --walk --replay DIR --save FILE --png FRAME OUT.png: a recorded session's replay played to a frame and drawn there (ReplayPictures)
if (arguments.Contains("--walk") && Option("--replay") is not null)
{
    ReplayPictures.Run(new SdlBackend(), Option, arguments, PictureWidth, PictureHeight);
    return;
}
if (arguments.Contains("--walk"))
{
    WalkLoop.Run(new SdlBackend(), Option, arguments, PictureWidth, PictureHeight);
    return;
}
// without a scene (nor --walk, --prototype) the program starts at the main menu (MenuHost.cs: the settings file, the flags over it)
if (Option("--scene") is not { } scenePath)
{
    MenuHost.Start(() => new SdlBackend(), Option, arguments);
    return;
}
var gamePath = Option("--game") ?? throw new ArgumentException("--game DIR is required");
var recording = SceneRecording.Parse(File.ReadAllBytes(scenePath));
var replay = new SceneReplay(recording);
var renderer = new SceneRenderer(new SceneAssets(new DirectoryGameFiles(gamePath)), recording.ModelNames, recording.BspNames);
var picture = new Framebuffer(PictureWidth, PictureHeight);

var pngRequests = arguments.Select((a, i) => (a, i)).Where(t => t.a == "--png").Select(t => (Frame: int.Parse(arguments[t.i + 1]), Path: arguments[t.i + 2])).ToArray();
// --list-still prints where the recorded camera stands still; --png with --renderer gpu draws the recorded frames with the GPU renderer (ScenePictures;
// --gamma G its gamma, default 1; --view-distance N the original's view distance in tiles, default 12)
if (arguments.Contains("--list-still"))
{
    ScenePictures.ListStill(recording);
    return;
}
if (pngRequests.Length > 0 && Option("--renderer") == "gpu")
{
    ScenePictures.Draw(recording, new SceneAssets(new DirectoryGameFiles(gamePath)), pngRequests, PictureWidth, PictureHeight,
        int.TryParse(Option("--msaa"), out var msaa) ? msaa : 4,
        float.TryParse(Option("--gamma"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var gamma) ? gamma : 1f,
        int.TryParse(Option("--view-distance"), out var tiles) ? tiles : 12);
    return;
}
if (pngRequests.Length > 0)
{
    foreach (var (frame, path) in pngRequests)
    {
        renderer.Render(replay.Advance(new FrameInput((uint)frame, 16, 0, 0, 0, -1)).Scene, picture);
        File.WriteAllBytes(path, PngWriter.Encode(picture));
        Console.WriteLine($"frame {frame} -> {path}");
    }
    return;
}

var frames = int.TryParse(Option("--max"), out var max) ? Math.Min(max, replay.FrameCount) : replay.FrameCount;
var drawEvery = int.TryParse(Option("--draw-every"), out var every) ? every : 1;
var combined = FrameHasher.CombinedStart;
using var hashes = Option("--hashes") is { } hashPath ? new StreamWriter(hashPath) : null;
using var window = new SdlWindow("Wizards & Warriors scene viewer", PictureWidth, PictureHeight);
for (uint frame = 0; frame < frames; frame++)
{
    var output = replay.Advance(new FrameInput(frame, 16, 0, 0, 0, -1));
    var hash = FrameHasher.Hash(output);
    hashes?.WriteLine($"{output.FrameNumber} {hash:X16}");
    combined = FrameHasher.Combine(combined, hash);
    if (drawEvery > 0 && frame % drawEvery == 0)
    {
        renderer.Render(output.Scene, picture);
        if (!window.Present(picture))
        {
            frames = (int)frame + 1;
            break;
        }
    }
}
Console.WriteLine($"sdl host: {frames} frames, combined hash {combined:X16}");
