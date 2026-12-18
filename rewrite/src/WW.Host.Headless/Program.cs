using WW.HostApi;
using WW.Runner;
using WW.Host.Headless;
using WW.Runner.Prototype;

// new: headless host; drives a frame source with scripted input and no device, as the tests do.
// usage: WW.Host.Headless [--scene FILE.wwsc] [--hashes OUT.txt] [--frames N] [--seed S] [--quit-from Q]
//   --scene      replay a scene file written by the port scene tap (no game core)
//   without it   the frame-loop prototype runs on its game thread with InputScript input:
//                --frames N (default 3000) at most, --seed S (default 1), --quit-from Q (default N - 60: the script quits from there)
//   --walk       the visible walk from a save: --save FILE --game DIR, the scripted input, --frames N (default 600); prints where the party ended
//                [--place X,Y,Z,HEADING] sets the party down there; [--use FRAME:PICK[,FRAME:PICK...]] clicks at those frames on ScenePick codes
//                [--fight FRAME] presses the fight key (the steered member readies to fight), [--idle] holds no key
//                [--item FRAME[,FRAME...]] presses the item key (the steered member readies its next carried item), [--hold FROM-TO] holds the forward key
//                [--arm-bow N] arms the steered member with a bow and N arrows, [--disarm FRAMES] presses the trap key, [--look-down FROM-TO] looks down
//                [--steer M] steers member M, [--spell ROW] readies that spell table row: a click on a creature casts it
//                [--fight-clock FRAMES] presses the fight clock's key (the original's t): turn-based and real time switch
//   --replay DIR the product's replay of a recorded session: --save FILE (the save it was recorded from) --game DIR [--frames N]
//                [--hashes FILE] per line "frame stateHash frameHash", for comparing two platforms or two builds
//                [--creature-records FILE] [--all] (play on after every column differed); prints per column the frames held and the first difference
//   --playthrough one whole game from the main menu to the crypt and back: --game DIR [--seed S] [--saved DIR];
//                prints each step, the set-downs, the stand-in methods reached
//   --replay-report FILE  plays an input recording (recording.wwrec, or a problem report's zip holding one) again: --game DIR [--any-build]; prints whether every checkpoint held
//                [--packs DIR] the packs folder(s) holding the mods the recording played; [--any-packs] plays without one missing or different; [--mods ID,...] names the
//                mods of a recording made before 1.1.1
//   --sweep DIR  the sweep of every level, NPC, spell, item, creature and building: --game DIR --save FILE [--areas level,npc,...]; writes DIR/sweep.csv
//   --crawl FILE the differential crawl's input script for the original: --game DIR --roster FILE --building NAME
//   --hashes     write "frame hash" per frame (FrameHasher) to this file; the last line of stdout is the combined hash
//   --mp-replay FILE  a session's recording (sessions/*.wwmp) played again: --game DIR; prints whether every seat's hashes held
//   --mp-v19b        with --mp-replay, use build 8's animation frames and model ids for a known v19b recording (WWMP 5)
// a session's options are the only ones that load the network (MultiplayerHost): single play never does
if (Environment.GetCommandLineArgs().Contains("--mp-host"))
{
    MultiplayerHost.Host(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--mp-join"))
{
    MultiplayerHost.Join(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--mp-find"))
{
    MultiplayerHost.Find(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--mp-replay"))
{
    MultiplayerHost.Replay(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--sweep"))
{
    WW.Host.Headless.Sweep.SweepHost.Run(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--crawl"))
{
    CrawlHost.Run(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--playthrough"))
{
    PlaythroughHost.Run(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--replay-report"))
{
    var assembly = typeof(WW.Runner.GameRunner).Assembly;
    Environment.ExitCode = ReportReplayHost.Run(ArgumentAfter, assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
        .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "unknown",
        assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false).Cast<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "Commit")?.Value ?? "unknown");
    return;
}
if (Environment.GetCommandLineArgs().Contains("--replay"))
{
    ReplayHost.Run(ArgumentAfter);
    return;
}
if (Environment.GetCommandLineArgs().Contains("--walk"))
{
    WalkHost.Run(ArgumentAfter);
    return;
}
var scenePath = ArgumentAfter("--scene");
var hashPath = ArgumentAfter("--hashes");
var maxFrames = uint.Parse(ArgumentAfter("--frames") ?? "3000");
var seed = uint.Parse(ArgumentAfter("--seed") ?? "1");
var quitFrom = uint.Parse(ArgumentAfter("--quit-from") ?? (maxFrames - 60).ToString());

using var runner = scenePath is null ? new GameRunner(PrototypeGame.Main) : null;
IFrameSource source = runner ?? (IFrameSource)new SceneReplay(SceneRecording.Parse(File.ReadAllBytes(scenePath!)));
var frames = source.FrameCount >= 0 ? (uint)source.FrameCount : maxFrames;

var combined = FrameHasher.CombinedStart;
using var hashes = hashPath is null ? null : new StreamWriter(hashPath);
uint played = 0;
while (played < frames)
{
    var input = runner is null ? new FrameInput(played, 16, 0, 0, 0, -1) : InputScript.For(seed, played, quitFrom);
    var output = source.Advance(input);
    var hash = FrameHasher.Hash(output);
    hashes?.WriteLine($"{output.FrameNumber} {hash:X16}");
    combined = FrameHasher.Combine(combined, hash);
    played++;
    if (output.Ended)
    {
        break;
    }
}
Console.WriteLine($"headless host: {played} frames, combined hash {combined:X16}");

static string? ArgumentAfter(string name)
{
    var args = Environment.GetCommandLineArgs();
    var at = Array.IndexOf(args, name);
    return at >= 0 && at + 1 < args.Length ? args[at + 1] : null;
}
