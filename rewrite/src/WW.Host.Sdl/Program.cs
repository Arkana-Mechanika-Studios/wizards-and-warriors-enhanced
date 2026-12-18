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
//   --check-pack DIR|ZIP  check a language pack or a mod as the program reads it: every problem, exit code 0 none, 1 warnings, 2 refused
//   --list-packs  list the packs installed beside the program, with why any is not used
//   --check-language-pack DIR|ZIP  --check-pack, then a language pack's texts against the game's English [--game DIR]
//   --translator-template DIR  write the game's English (from the game folder: --game DIR or the settings') as a pack to translate, keys and boxes in comments
//   --pseudo-language-pack DIR  write the pseudo-language's pack (qps) from the game's English, to test a layout
//   --subtitle-template intro|ending1|ending2 FILE  write a narrated movie's subtitle timing template (its phrases' times, no text) from the game folder's movie
//   --make-font-pack DIR [--scripts latin]  build a language pack's accented Latin letters in the look of the game's own fonts (from the game folder's) into DIR
//   --convert-keyboard-translation DIR [--letters FILE] [--translation-json FILE] [--language ru] --out DIR  an old keyboard-coded translation as a language pack
//   --language-pack ID|DIR|ZIP  draw the texts in that language pack (else the setting packs.language)
//   --play-movie intro|ending1|ending2|ending3 [--from TIME] [--shot-at TIME FILE]...  play one movie with the language pack (its movie and its
//                 subtitles) and end; with --shot-at no window: the pictures at those times into PNG files
//   --convert-ludmeister DIR [--game DIR] [--out DIR]  write the mod pack of the player's copy of Ludmeister's mod v1.1
//   --mp-join ADDRESS  a player's window in a multiplayer session (R4; NetPlay.cs): --game DIR --port P --name NAME
//                 --roster FILE --rules LINE; with the main menu's MULTI-PLAYER CONNECT (R5) the only ways the network is loaded
//   --input-script FILE  the window's input from a script, a step a line "MS ACTION ARGS" by the wall's time (WindowScript.cs): move/click/rclick/hold/release X Y,
//                 down/up/press KEY, type TEXT, mark NAME (a log line for a tool that takes the window's picture); the file is followed as it grows
//                 (a line added later with a time passed, e.g. 0, is given at once); with --no-launcher
//   --mp-menu     a scripted run's main menus offer MULTI-PLAYER CONNECT too (a player's always do; a script's do not, so that their pictures stay the same)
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

// --input-script FILE: the first window's input from a script by the wall's time (WindowScript; the two-copy multiplayer check)
var inputScript = Option("--input-script") is { } scriptPath ? WW.Host.Common.WindowScript.Following(Path.GetFullPath(scriptPath)) : null;
WW.Host.Common.WindowScript? TakeScript()
{
    var script = inputScript;
    inputScript = null;
    return script;
}

// --version prints the product's name and version (ProductVersion.cs) and ends; nothing else starts
if (arguments.Contains("--version"))
{
    Console.WriteLine(ProductVersion.Line);
    return;
}

// --check-pack DIR|ZIP checks a language pack or a mod and prints every problem (exit code 0 none, 1 warnings, 2 refused); --list-packs lists the packs
// installed beside the program; nothing else starts
// --check-language-pack (and --check-pack on a language pack, when the game's texts can be read) checks its texts too; --translator-template and
// --pseudo-language-pack write a pack of the game's English
string GameFolder() => Option("--game") ?? SettingsFile.Read(SettingsFile.PathOf(Option)).Paths.GameFolder;
WW.Host.Common.DirectoryGameFiles GameTexts() => new(GameFolder());
if ((Option("--check-language-pack") ?? Option("--check-pack")) is { } packPath)
{
    var languagePack = Option("--check-language-pack") is not null
        || WW.Host.Common.Packs.Pack.Read(packPath, ProductVersion.Text).Kind == WW.Host.Common.Packs.PackKind.Language && Directory.Exists(GameFolder());
    Environment.ExitCode = languagePack ? WW.Host.Common.Languages.LanguageTools.Check(packPath, GameTexts(), ProductVersion.Text, Console.Out)
        : WW.Host.Common.Packs.PackCheck.Run(packPath, ProductVersion.Text, Console.Out,
            WW.Host.Common.Packs.PackCatalog.Roots(AppContext.BaseDirectory, SettingsFile.PlaceOf(Option).Path), Directory.Exists(GameFolder()) ? GameTexts() : null);
    return;
}
if ((Option("--translator-template") ?? Option("--pseudo-language-pack")) is { } templateFolder)
{
    Environment.ExitCode = WW.Host.Common.Languages.LanguageTools.Template(templateFolder, GameTexts(), Option("--translator-template") is null, Console.Out);
    return;
}
// --subtitle-template MOVIE FILE writes a narrated movie's timing template (SubtitleTemplate: cues with times and no text) for a pack's subtitles/MOVIE.srt;
// exit code 0 written, 2 not (rewrite/packaging/the project's design notes)
if (Option("--subtitle-template") is { } subtitleMovie)
{
    Environment.ExitCode = WW.Host.Common.Languages.SubtitleTemplate.Run(subtitleMovie, arguments.SkipWhile(a => a != "--subtitle-template").Skip(2).FirstOrDefault(),
        GameTexts(), Console.Out);
    return;
}
// --make-font-pack DIR builds the pack's pixel fonts (accented Latin) from the game folder's fonts (a Greek, Cyrillic, Chinese, Japanese or Korean pack, or
// --scripts naming only greek or cyrillic, refused with a sentence: drawn in HD); exit code 0 built, 2 not (rewrite/packaging/the project's design notes)
if (Option("--make-font-pack") is { } fontPack)
{
    Environment.ExitCode = WW.Host.Common.Languages.PixelFonts.PixelFontPack.Run(fontPack, GameTexts(), Option("--scripts"), Console.Out);
    return;
}
// --convert-keyboard-translation DIR writes an old translation that coded its letters as the game's Latin codes (its data files and translation.json in DIR) as a
// language pack in real letters into --out DIR, its letter table from --letters FILE or read from its modded fonts; exit code 0 written, 2 not
// (rewrite/packaging/the project's design notes); nothing else starts
if (Option("--convert-keyboard-translation") is { } codedFolder)
{
    Environment.ExitCode = WW.Host.Common.Languages.KeyboardTranslation.Run(codedFolder, GameTexts(), Option("--letters"), Option("--translation-json"),
        Option("--out"), Option("--language") ?? "ru", Console.Out);
    return;
}
// --convert-ludmeister DIR writes the mod pack of the player's own copy of Ludmeister's mod v1.1 in DIR over the settings' game folder (or --game DIR) into
// packs/mods/ludmeister beside the settings (or --out DIR); exit code 0 written, 2 not; nothing else starts
if (Option("--convert-ludmeister") is { } modFolder)
{
    Environment.ExitCode = WW.Host.Common.Packs.LudmeisterPack.Run(modFolder, Option("--game") ?? SettingsFile.Read(SettingsFile.PlaceOf(Option).Path).Paths.GameFolder,
        Option("--out") ?? Path.Combine(WW.Host.Common.Packs.PackCatalog.Roots(AppContext.BaseDirectory, SettingsFile.PlaceOf(Option).Path)[^1], "mods", "ludmeister"),
        Console.Out);
    return;
}
// --play-movie NAME: one movie with the chosen language pack, in a window, or (--shot-at) its pictures into PNG files; nothing else starts (MovieRun)
if (Option("--play-movie") is not null)
{
    using var movieBackend = new SdlBackend();
    Environment.ExitCode = MovieRun.Run(movieBackend, Option, arguments);
    return;
}
if (arguments.Contains("--list-packs"))
{
    Environment.ExitCode = WW.Host.Common.Packs.PackCheck.List(WW.Host.Common.Packs.PackCatalog.Roots(AppContext.BaseDirectory, SettingsFile.PlaceOf(Option).Path),
        ProductVersion.Text, Console.Out);
    return;
}

// --gpu-driver vulkan|direct3d12: the GPU renderer's driver (SDL_GPU_DRIVER; default Vulkan where it runs, else SDL's choice); the host embeds DXIL and SPIR-V shaders (WW.Host.Sdl.csproj)
if (Option("--gpu-driver") is { } driver)
{
    SDL.SDL3.SDL_SetHint(SDL.SDL3.SDL_HINT_GPU_DRIVER, driver);
}

// --mp-join ADDRESS: a player's window in a session, drawing the host's frames (NetPlay); nothing else starts
if (Option("--mp-join") is not null)
{
    using var netBackend = new SdlBackend();
    Environment.ExitCode = WW.Host.Common.NetPlay.Join(netBackend, Option, arguments);
    return;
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
    MenuHost.Start(() => new SdlBackend { Scripts = TakeScript }, Option, arguments);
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
using var window = new SdlWindow($"{ProductVersion.Name} scene viewer", PictureWidth, PictureHeight);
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
