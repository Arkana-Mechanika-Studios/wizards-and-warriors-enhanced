using WW.HostApi;
using WW.Runner.Flow;
using WW.Recording;
using WW.Runner.Walk;
using WW.TestSupport;

namespace WW.Runner.Tests;

/// <summary>
/// The input recording of a problem report: the tape's coding, and a short recorded run that replays to the same hashes
/// (frame-exact, as the recorded sessions), also after the recording went through its zip bytes.
/// </summary>
public sealed class ReportRecordingTests
{
    private const int Frames = 650;     // two checkpoints (every 300) and a last one at the snapshot

    private static FrameInput InputOf(uint frame)
    {
        var buttons = frame % 120 < 70 ? WalkButtons.Forward : frame % 120 < 90 ? WalkButtons.TurnLeft : WalkButtons.None;
        return new FrameInput(frame, 40 + (frame % 3), (ushort)buttons, (short)(300 + (frame % 17)), (short)(200 + (frame % 5)), frame % 11 == 0 ? 7 : -1)
        {
            Pointer = frame % 50 == 5 ? PointerButtons.LeftPressed | PointerButtons.LeftHeld : PointerButtons.None,
            Typed = frame % 90 == 3 ? TypedKeys.Of("ab") : default,
            MouseMoveX = (short)(frame % 7 - 3),
            HotKey = frame % 200 == 100 ? WalkHotKey.Fight : WalkHotKey.None,
            SafeModeOverride = frame % 60 < 5,
            PickSource = frame % 80 < 40 ? PickSource.Classic : PickSource.Tactical,
            Commands = (WalkCommands)(frame % 70 < 9 ? frame % 32 : 0) & ~WalkCommands.Pause,      // a pause would hold the walk at its card
        };
    }

    /// <summary>Every field of a frame's input comes back from the tape as it went in, over many frames and a walk's start in the middle.</summary>
    [Fact]
    public void TheTapeGivesBackEveryFrameInput()
    {
        var tape = new TapeWriter();
        var writer = new TapeEntryWriter(tape);
        for (uint f = 0; f < 400; f++)
        {
            writer.Frame(InputOf(f));
        }
        writer.WalkStart(new WalkStartEntry("walk/2.sav", "settings/2.json", true));
        writer.Clock(0xDEADBEEF);
        writer.Now(123456789L);
        writer.Note("walk-ended");
        writer.Checkpoint(42, 0x1122334455667788UL);
        writer.Frame(InputOf(0));
        var entries = TapeReader.Read(TapeWriter.Unpack(tape.Snapshot())).ToList();
        Assert.Equal(400 + 6, entries.Count);
        for (var f = 0; f < 400; f++)
        {
            var (expected, actual) = (InputOf((uint)f), ((FrameEntry)entries[f]).Input);
            Assert.Equal(expected.FrameNumber, actual.FrameNumber);
            Assert.Equal((expected.ElapsedMilliseconds, expected.PressedButtons, expected.MouseX, expected.MouseY, expected.PickedObjectId),
                (actual.ElapsedMilliseconds, actual.PressedButtons, actual.MouseX, actual.MouseY, actual.PickedObjectId));
            Assert.Equal((expected.Pointer, expected.MouseMoveX, expected.MouseMoveY, expected.HotKey, expected.SafeModeOverride, expected.PickSource),
                (actual.Pointer, actual.MouseMoveX, actual.MouseMoveY, actual.HotKey, actual.SafeModeOverride, actual.PickSource));
            Assert.Equal(expected.Typed.ToArray(), actual.Typed.ToArray());
            Assert.Equal(expected.Commands, actual.Commands);
        }
        Assert.Equal(new WalkStartEntry("walk/2.sav", "settings/2.json", true), entries[400]);
        Assert.Equal(new ClockEntry(0xDEADBEEF), entries[401]);
        Assert.Equal(new NowEntry(123456789L), entries[402]);
        Assert.Equal(new NoteEntry("walk-ended"), entries[403]);
        Assert.Equal(new CheckpointEntry(42, 0x1122334455667788UL), entries[404]);
        Assert.Equal(0u, ((FrameEntry)entries[405]).Input.FrameNumber);
    }

    /// <summary>A still mouse and a held key cost a few bytes a frame, and a tape of many frames is far smaller packed (it is kept in memory for the whole session).</summary>
    [Fact]
    public void AnOrdinaryFrameCostsFewBytes()
    {
        var tape = new TapeWriter();
        var writer = new TapeEntryWriter(tape);
        const int frames = 60 * 60 * 10;      // ten minutes at 60 frames a second
        for (uint f = 0; f < frames; f++)
        {
            writer.Frame(new FrameInput(f, 16, (ushort)WalkButtons.Forward, 320, 240, -1));
        }
        Assert.True(tape.Snapshot().Length < frames * 2, $"{tape.Snapshot().Length} bytes for {frames} frames");
    }

    /// <summary>A recorded run of the product from a save plays again to the same checkpoints, whole and through the recording's zip bytes.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ARecordedRunReplaysToTheSameHashes()
    {
        if (WalkGameTests.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } savePath)
        {
            Assert.False(Environment.GetEnvironmentVariable("WW_REQUIRE_GAME") == "1", "The report replay needs WW_GAME_DIR and the fixture save.");
            return;
        }
        var save = File.ReadAllBytes(savePath);
        var (recording, liveHash) = Record(new FolderGameFiles(folder), save, tamperAt: null);
        Assert.Equal(1, recording.Header.Walks);
        Assert.Equal(Frames, recording.Header.Frames);
        var result = ReportReplay.Run(SessionRecording.Read(recording.ToBytes()), new FolderGameFiles(folder));
        Assert.True(result.Same && result.Complete, result.Message);
        Assert.Equal((Frames, 1, liveHash), (result.Frames, result.Walks, result.Hash));
    }

    /// <summary>A replay that does not give the game what the recording says it was given differs at a checkpoint, and says where.</summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AReplayThatDiffersIsFoundAtACheckpoint()
    {
        if (WalkGameTests.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } savePath)
        {
            return;
        }
        var (recording, _) = Record(new FolderGameFiles(folder), File.ReadAllBytes(savePath), tamperAt: 100);
        var result = ReportReplay.Run(recording, new FolderGameFiles(folder));
        Assert.False(result.Same);
        Assert.Contains("differs from the recording at frame 300", result.Message);
    }

    /// <summary>
    /// The host's own screens that take the clock before a walk (a new game's town, left for a load, as issue #3's player did) are not replayed: the replay
    /// gives the walk's start the values it took, not those the town took first.
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void AWalkLoadedAfterANewGamesTownReplaysToTheSameHashes()
    {
        if (WalkGameTests.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } savePath)
        {
            return;
        }
        var (recording, liveHash) = Record(new FolderGameFiles(folder), File.ReadAllBytes(savePath), tamperAt: null, townFirst: true);
        var result = ReportReplay.Run(recording, new FolderGameFiles(folder));
        Assert.True(result.Same && result.Complete, result.Message);
        Assert.Equal(liveHash, result.Hash);
    }

    /// <summary>
    /// A crash's recording ends with the input of the frame that failed, then the checkpoint of the frames before it (the recorder's snapshot): a build that
    /// plays that frame to its end holds that checkpoint (the frames before it are the recorded ones).
    /// </summary>
    [Trait("Speed", "Slow")]
    [Fact]
    public void ACrashRecordingsLastCheckpointHoldsWhenTheFailedFramePlays()
    {
        if (WalkGameTests.GameFolder() is not { } folder || TestSettings.SaveFile(folder) is not { } savePath)
        {
            return;
        }
        var (recording, _) = Record(new FolderGameFiles(folder), File.ReadAllBytes(savePath), tamperAt: null, failedLast: true);
        var entries = TapeReader.Read(TapeWriter.Unpack(recording.Tape)).ToList();
        Assert.Equal(new CheckpointEntry(Frames, ((CheckpointEntry)entries[^1]).Hash), entries[^1]);
        Assert.IsType<FrameEntry>(entries[^2]);
        var result = ReportReplay.Run(recording, new FolderGameFiles(folder));
        Assert.True(result.Same && result.Complete, result.Message);
        Assert.Equal(Frames + 1, result.Frames);
    }

    // a walk from the save recorded as the host does it: the program flow over the wrapped folder and clock, a frame's input noted before the game is given it
    // (tamperAt: the game is given a different input than the one noted at that frame, so the recording does not hold what happened; townFirst: a new game's
    // town is opened first, taking the clock, and left for the load; failedLast: one more frame's input is noted and the game fails in it, as a hang's)
    private static (SessionRecording Recording, ulong Hash) Record(WW.Runner.Assets.IGameFiles files, byte[] save, int? tamperAt, bool townFirst = false,
        bool failedLast = false)
    {
        var recorder = new SessionRecorder("test", "unknown");
        uint clock = 1000;
        var flow = new ProgramFlow(files, recorder.Folder(new MemorySaveFolder(new Dictionary<int, byte[]>(), new DateTime(2026, 11, 28, 10, 0, 0))),
            recorder.Clock(() => clock += 17), null) { StartNote = recorder };
        if (townFirst)
        {
            flow.BeginNewGame(atHub: true);
        }
        flow.StartFromSave(save);
        var game = flow.Walk!;
        recorder.WalkBegan(GameSettingsJson.ToJson(new WW.Runner.Menus.GameSettings()), game.ShowsLoading);
        using var runner = new GameRunner(game.Main);
        var combined = FrameHasher.CombinedStart;
        for (uint f = 0; f < Frames; f++)
        {
            var input = InputOf(f);
            recorder.Input(input);
            var given = f == tamperAt ? input with { PressedButtons = (ushort)WalkButtons.Back } : input;
            var hash = FrameHasher.Hash(runner.Advance(given));
            combined = FrameHasher.Combine(combined, hash);
            recorder.Output(hash);
        }
        if (failedLast)
        {
            recorder.Input(InputOf(Frames));
        }
        return (recorder.Snapshot(), combined);
    }
}
