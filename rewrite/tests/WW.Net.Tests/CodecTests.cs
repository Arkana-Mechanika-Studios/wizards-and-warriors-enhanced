using WW.Core.Sound;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Net.Tests;

/// <summary>
/// The session's codecs without a game: an input crosses the wire whole; inputs keep each press in order; a
/// frame (scene, screen, party, sounds, overlay, values, level) decodes to the same bytes as a key frame and as a change from the frame before, its objects
/// as the original behaves by id when they are re-sorted; a change cannot be read without its frame.
/// </summary>
// new: no original counterpart; tests of InputCodec, FrameCodec, NetFrame and OverlayCodec
public sealed unsafe class CodecTests
{
    [Fact]
    public void TheLegacyLanKitCannotJoinWithItsOldGuestFrameLayout()
    {
        var hello = new Hello(8, new SessionRules("lan05", "Fixed", []), "Guest", "token", null, new Dictionary<string, byte[]>());
        using var reader = new BinaryReader(new MemoryStream(Messages.Of(hello)));
        Assert.Equal((byte)MessageKind.Hello, reader.ReadByte());
        var rejected = Messages.ReadHello(reader);
        Assert.NotEqual(Messages.Protocol, rejected.Protocol);
        Assert.Empty(rejected.Name);
        Assert.Empty(rejected.Token);
    }

    private static FrameInput Full => new(77, 33, (ushort)(WalkButtons.Forward | WalkButtons.Run), 123, -45, 991)
    {
        Pointer = PointerButtons.LeftPressed | PointerButtons.LeftHeld | PointerButtons.WheelDown,
        Typed = TypedKeys.Of("hello\r"),
        MouseMoveX = -7,
        MouseMoveY = 12,
        HotKey = (WalkHotKey)3,
        SafeModeOverride = true,
        Commands = WalkCommands.DialogWindow | WalkCommands.YAxisHeld,
        WideColumns = 160,
        PickSource = PickSource.Tactical,
    };

    [Theory]
    [InlineData(WalkCommands.Interact)]
    [InlineData(WalkCommands.Strike)]
    public void AnInteractionKeepsItsPickOnceAndExpiresIfThePictureOrMemberChanges(WalkCommands command)
    {
        var input = new FrameInput(9, 33, 0, 320, 200, 17)
            { PickSource = PickSource.Tactical, Commands = command };
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) InputCodec.Write(writer, input);
        stream.Position = 0;
        var queue = new PlayerInputs();
        queue.Add(InputCodec.Read(new BinaryReader(stream)), member: 1, picture: 10);
        queue.Add(input with { Commands = default, PickedObjectId = 29 });
        Assert.Equal(input, queue.Take(default, 1, 16));
        Assert.Equal(WalkCommands.None, queue.Take(input).Commands);
        Assert.Equal(WalkCommands.None, InputCodec.Held(input).Commands);
        queue.Add(input, member: 1, picture: 10);
        Assert.Equal(WalkCommands.None, queue.Take(default, 2, 11).Commands);
        queue.Add(input, member: 1, picture: 10);
        Assert.Equal(WalkCommands.None, queue.Take(default, 1, 17).Commands);
    }

    [Fact]
    public void StrategicStepsCrossTheWireButExpireOnTheNextTickWithoutInput()
    {
        var input = new FrameInput(9, 33, (ushort)WalkButtons.Forward, 320, 200, ScenePick.None)
            { PickSource = PickSource.Tactical, Commands = WalkCommands.StrategicStep };
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            InputCodec.Write(writer, input);
        }
        stream.Position = 0;
        var queue = new PlayerInputs();
        queue.Add(InputCodec.Read(new BinaryReader(stream)));
        var step = queue.Take(default);
        Assert.Equal(input, step);
        Assert.Equal(0, queue.Take(step).PressedButtons);
        Assert.Equal(input.PressedButtons, queue.Take(input with { Commands = default }).PressedButtons);
        queue.Add(input);
        queue.Add(input with { PressedButtons = 0, Commands = default });
        Assert.Equal(0, queue.Take(step).PressedButtons);
    }

    [Fact]
    public void AnInputCrossesTheWireWhole()
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            InputCodec.Write(w, Full);
        }
        var bytes = stream.ToArray();
        var back = InputCodec.Read(new BinaryReader(new MemoryStream(bytes)));
        Assert.Equal(Full, back);
        Assert.Equal("hello\r", new string([.. back.Typed.ToArray().Select(b => (char)b)]));
        Assert.True(bytes.Length < 40, $"an input is {bytes.Length} bytes");
    }

    [Fact]
    public void ArrivalsBetweenTicksKeepEachClickOnItsOwnTarget()
    {
        var inputs = new PlayerInputs();
        var first = Full with { PickedObjectId = 5, MouseX = 10, MouseY = 10 };
        var second = Full with { PickedObjectId = 6, MouseX = 20, MouseY = 30, SafeModeOverride = false };
        var hover = new FrameInput(3, 33, (ushort)WalkButtons.Forward, 25, 30, 7) { Commands = WalkCommands.ViewDistanceIn };
        inputs.Add(first);
        inputs.Add(second);
        inputs.Add(hover);
        Assert.Equal(first, inputs.Take(default));
        Assert.Equal(second, inputs.Take(first));
        Assert.Equal(hover, inputs.Take(second));
        Assert.False(inputs.Waiting);
        var held = inputs.Take(hover);
        Assert.Equal(WalkCommands.ViewDistanceIn, held.Commands);
        Assert.Equal((ushort)WalkButtons.Forward, held.PressedButtons);
        Assert.Equal(0, InputCodec.Held(first).Typed.Count);
        Assert.Equal(PointerButtons.LeftHeld, InputCodec.Held(first).Pointer);
    }

    [Fact]
    public void ALongStallDropsTheOldestActionAndPreservesTheFollowingRelease()
    {
        var inputs = new PlayerInputs();
        for (var target = 0; target < 65; target++)
        {
            inputs.Add(Full with { PickedObjectId = target });
        }
        inputs.Add(default);
        for (var target = 1; target < 65; target++)
        {
            Assert.Equal(Full with { PickedObjectId = target }, inputs.Take(default));
        }
        Assert.Equal(default, inputs.Take(Full));
        Assert.False(inputs.Waiting);
    }

    [Fact]
    public void SessionHashesIncludeTheScreenAndPartyWithoutChangingLegacyHashes()
    {
        using var sample = new Made([], "", []);
        var frame = sample.Output;
        var otherScreen = frame with { Screen = default };
        var otherParty = frame with { Party = default };
        Assert.Equal(FrameHasher.Hash(frame), FrameHasher.Hash(otherScreen));
        Assert.Equal(FrameHasher.Hash(frame), FrameHasher.Hash(otherParty));
        Assert.NotEqual(FrameHasher.SessionHash(frame), FrameHasher.SessionHash(otherScreen));
        Assert.NotEqual(FrameHasher.SessionHash(frame), FrameHasher.SessionHash(otherParty));
    }

    [Fact]
    public void MotionCanAccumulateBeforeAPressWithoutMovingItsTarget()
    {
        var inputs = new PlayerInputs();
        inputs.Add(new FrameInput(1, 33, 0, 5, 6, 9) { MouseMoveX = 7 });
        inputs.Add(Full);
        Assert.Equal(Full with { ElapsedMilliseconds = 66, MouseMoveX = 0 }, inputs.Take(default));
        Assert.False(inputs.Waiting);
    }

    private static NetGuest AudioGuest(MemoryNetwork network, INetEndpoint host, out INetPeer sender)
    {
        var hello = new Hello(Messages.Protocol, new SessionRules("test", "Fixed", []), "Bo", "bo", null, new Dictionary<string, byte[]>());
        var guest = new NetGuest(network.Connect(), hello);
        INetPeer? peer = null;
        host.Connected += p => peer = p;
        host.Poll();
        sender = peer!;
        return guest;
    }

    [Fact]
    public void AudioPlaysInHostOrderAndNeverReplaysAnOlderCommand()
    {
        var network = new MemoryNetwork();
        using var host = network.Listen();
        using var guest = AudioGuest(network, host, out var peer);
        using var start = new Made([], "", ["Start"], sound: true);
        using var stop = new Made([], "", ["Stop"]);
        var level = NetFrame.Level([], [], default);
        var play = NetFrame.Of(start.Output, start.Overlay, start.Values, level);
        var silence = NetFrame.Of(stop.Output with { Music = new MusicRequest(MusicAction.Stop, 0) }, stop.Overlay, stop.Values, level);
        void Send(uint number, NetFrame frame) =>
            peer.Send(Messages.Frame(number, uint.MaxValue, FrameCodec.Encode(frame, null)), Delivery.Frame);

        var commands = new List<(int Sounds, MusicAction Music)>();
        void Hear(in SoundFrame sounds, in MusicRequest music)
        {
            if (sounds.RequestCount != 0 || music.Action != MusicAction.None)
            {
                commands.Add((sounds.RequestCount, music.Action));
            }
        }
        Send(3, silence);
        Send(2, play);
        guest.Poll();
        guest.PlayArrived(Hear);
        Assert.Equal([(1, MusicAction.Play), (0, MusicAction.Stop)], commands);
        commands.Clear();
        Send(1, play);
        Send(3, silence);
        guest.Poll();
        guest.PlayArrived(Hear);
        Assert.Empty(commands);
        Assert.True(silence.SameAs(guest.Latest!));
        Send(4, play);
        Send(6, NetFrame.Of(start.Output with { Music = default }, start.Overlay, start.Values, level));
        guest.Poll();
        guest.PlayArrived(Hear);
        Send(5, silence);
        guest.Poll();
        guest.PlayArrived(Hear);
        Assert.Equal([(1, MusicAction.Play), (0, MusicAction.Stop), (1, MusicAction.None)], commands);
    }

    [Fact]
    public void ADelayedStopEndsTheLoopEvenWhenAnotherSoundArrivesFirst()
    {
        var network = new MemoryNetwork();
        using var host = network.Listen();
        using var guest = AudioGuest(network, host, out var peer);
        using var sample = new Made([], "", []);
        var level = NetFrame.Level([], [], default);
        var buffer = new SoundFrameBuffer();
        var heard = new List<(SoundAction Action, int Voice)>();
        void Hear(in SoundFrame sounds, in MusicRequest music)
        {
            foreach (var request in sounds.RequestSpan)
            {
                heard.Add((request.Action, request.Voice));
            }
        }
        void Send(uint number, Action<SoundCues> cue)
        {
            var cues = new SoundCues();
            cue(cues);
            var output = sample.Output with { FrameNumber = number, Sounds = buffer.Frame(cues.Pending) };
            var frame = NetFrame.Of(output, sample.Overlay, sample.Values, level);
            peer.Send(Messages.Frame(number, uint.MaxValue, FrameCodec.Encode(frame, null)), Delivery.Frame);
            guest.Poll();
            guest.PlayArrived(Hear);
        }
        Send(1, c => c.Start(7, 45, 0, 0, looping: true));
        Send(3, c => c.Play(3));
        Assert.Equal(3u, guest.Latest!.Number);
        Send(2, c => c.Stop(7));
        Assert.Equal([(SoundAction.Play, 7), (SoundAction.Stop, 7), (SoundAction.Play, 0)], heard);

        // A missing frame must not hold subsequent audio forever.
        heard.Clear();
        Send(5, c => c.Play(5));
        for (var turn = 0; turn < 10; turn++)
        {
            guest.PlayArrived(Hear);
        }
        Send(4, c => c.Start(7, 45, 0, 0, looping: true));
        Assert.Equal([(SoundAction.Play, 0)], heard);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AStopAfterTheAudioWaitOnlyEndsOlderLoops(bool stopAll)
    {
        var network = new MemoryNetwork();
        using var host = network.Listen();
        using var guest = AudioGuest(network, host, out var peer);
        using var sample = new Made([], "", ["Loop"]);
        var level = NetFrame.Level([], [], default);
        var buffer = new SoundFrameBuffer();
        var stops = new List<int>();
        var music = new List<MusicAction>();
        var starts = 0;
        void Hear(in SoundFrame sounds, in MusicRequest track)
        {
            foreach (var request in sounds.RequestSpan)
            {
                if (request.Action == SoundAction.Play)
                {
                    starts++;
                }
                else
                {
                    Assert.Equal(SoundAction.Stop, request.Action);
                    stops.Add(request.Voice);
                }
            }
            if (track.Action != MusicAction.None)
            {
                music.Add(track.Action);
            }
        }
        void Send(uint number, SoundCues cues, MusicAction action)
        {
            var output = sample.Output with { Sounds = buffer.Frame(cues.Pending), Music = new MusicRequest(action, 1) };
            var frame = NetFrame.Of(output, sample.Overlay, sample.Values, level);
            peer.Send(Messages.Frame(number, uint.MaxValue, FrameCodec.Encode(frame, null)), Delivery.Frame);
            guest.Poll();
            guest.PlayArrived(Hear);
        }

        var first = new SoundCues();
        first.Start(7, 45, 0, 0, looping: true);
        first.Start(8, 46, 0, 0, looping: true);
        Send(1, first, MusicAction.Play);
        var newer = new SoundCues();
        newer.Start(8, 47, 0, 0, looping: true);
        Send(3, newer, stopAll ? MusicAction.Play : MusicAction.None);
        for (var turn = 0; turn < 10; turn++)
        {
            guest.PlayArrived(Hear);
        }
        var late = new SoundCues();
        late.Play(15);
        if (stopAll)
        {
            late.StopAll();
        }
        else
        {
            late.Stop(7);
            late.Stop(8);
        }
        Send(2, late, MusicAction.Stop);
        Send(2, late, MusicAction.Stop);
        Assert.Equal(3, starts);
        Assert.Equal([7], stops);
        Assert.Equal([MusicAction.Play, stopAll ? MusicAction.Play : MusicAction.Stop], music);
    }

    [Fact]
    public void AFrameDecodesToItsOwnBytesAsAKeyFrameAndAsAChange()
    {
        using var first = new Made([Object(1, 0f), Object(2, 10f), Object(3, 20f)], "Points", ["The door opens."]);
        // the next frame: object 3 moved and first, object 1 the same, object 4 new, object 2 gone; another line; the sounds
        using var second = new Made([Object(3, 25f), Object(1, 0f), Object(4, 40f)], "Fight", ["The door opens.", "Gwen: hello"], sound: true);
        var level = NetFrame.Level(["a.mdl", "b.mdl"], ["house.bsp"], default);
        var before = NetFrame.Of(first.Output, first.Overlay, first.Values, level);
        var now = NetFrame.Of(second.Output, second.Overlay, second.Values, level, takesEscape: true);

        var key = FrameCodec.Encode(now, null);
        Assert.True(FrameCodec.Decode(key, null).SameAs(now));
        var change = FrameCodec.Encode(now, before);
        var decoded = FrameCodec.Decode(change, before);
        Assert.True(decoded.SameAs(now), "sections that differ: " + string.Join(", ", decoded.Differences(now)));
        Assert.True(change.Length < key.Length, $"the change is {change.Length} bytes, the key frame {key.Length}");

        // the frame back as a host draws it: the same hash, overlay, values and lists
        Assert.Equal(FrameHasher.Hash(second.Output), FrameHasher.Hash(decoded.Output()));
        var output = decoded.Output();
        Assert.Equal(3, output.Scene.ObjectCount);
        Assert.Equal(25f, output.Scene.ObjectSpan[0].Position.X);
        Assert.Equal("Gwen: hello", decoded.Overlay.Lines[1]);
        Assert.Equal("Fight", decoded.Overlay.Pointer);
        Assert.Equal(second.Overlay.Members[0].Values.Text("armour"), decoded.Overlay.Members[0].Values.Text("armour"));
        Assert.Equal(4, decoded.Values.Images["slot"].Width);
        Assert.Equal(ScreenKind.Request, output.Screen.Kind);
        Assert.Equal("Yes", output.Screen.TextOf(output.Screen.ElementSpan[0]).ToString());
        Assert.Equal("speech/a.wav", output.Sounds.PathOf(output.Sounds.RequestSpan[0]).ToString());
        Assert.Equal(["a.mdl", "b.mdl"], decoded.ModelNames);
        Assert.Equal(["house.bsp"], decoded.BspNames);
        Assert.True(decoded.TakesEscape);                       // the seat's talk or screen reads Escape (v17b)
        Assert.False(before.TakesEscape);

        // a change cannot be read without the frame it changes
        Assert.Throws<InvalidDataException>(() => FrameCodec.Decode(change, null));
    }

    private static SceneObject Object(int id, float x) =>
        new(new SceneObjectId(id), SceneObjectKind.Creature, id, new SceneVec3(x, 0, 5), default, id * 2, 0, true, 10, 0, SceneObjectId.None, -1);

    // a frame made by hand, its arrays pinned while it is used
    private sealed class Made : IDisposable
    {
        private readonly List<System.Runtime.InteropServices.GCHandle> _pins = [];

        public Made(SceneObject[] objects, string pointer, string[] lines, bool sound = false)
        {
            var elements = new[] { new ScreenElement(1, 0, 10, 10, 50, 30, ScreenElementKind.Button, false, 0, 3) };
            const string Text = "Yes";
            var sounds = sound ? new[] { new SoundRequest(SoundAction.Play, 0, -1, SoundKind.Speech, 0, 0, false, 0, 12) } : [];
            var members = new[] { new ScreenMember(0, 4, 1, -1, 10, 12, 3, 5, 2, 7, 0, 1, false, true) };
            var scene = new SceneFrame(1000, 3, -1, default, default, Pin(objects), objects.Length, null, 0) { PartyCount = 1 };
            Output = new FrameOutput(5, 99, 1, scene)
            {
                Screen = new ScreenFrame(ScreenKind.Request, 0, 0, Pin(elements), 1, Pin(Text.ToCharArray()), Text.Length),
                Party = new ScreenParty(Pin(members), 1, Pin("Gwen".ToCharArray()), 4),
                Sounds = sound ? new SoundFrame(Pin(sounds), 1, Pin("speech/a.wav".ToCharArray()), 12) : default,
                Music = new MusicRequest(MusicAction.Play, 2),
            };
            var values = new PanelValues { Texts = new Dictionary<string, string> { ["armour"] = "7" } };
            Overlay = new WalkOverlay(lines, [new MemberPanel("Gwen", 10, 12, false, true) { Values = values, SecondBarSchool = "Fire" }], ["yes", "no"])
            {
                LineParts = [[(7, "The door opens.")]],
                Interface = [new OverlayElement(1, 2, 3, 4, "Mode", true) { Command = "Mode", Argument = 2, Kind = "Button", Selected = true, Variant = 1 }],
                Pointer = pointer,
                DialogWindow = 2,
            };
            Values = new PanelValues
            {
                Texts = new Dictionary<string, string> { ["gold"] = "12" },
                Pictures = new Dictionary<string, IReadOnlyList<PanelPicture>> { ["status"] = [new PanelPicture("afflic", 3)] },
                Images = new Dictionary<string, TextureImage> { ["slot"] = new TextureImage(4, 2, new byte[32]) },
            };
        }

        public FrameOutput Output { get; }

        public WalkOverlay Overlay { get; }

        public PanelValues Values { get; }

        private T* Pin<T>(T[] array) where T : unmanaged
        {
            var handle = System.Runtime.InteropServices.GCHandle.Alloc(array, System.Runtime.InteropServices.GCHandleType.Pinned);
            _pins.Add(handle);
            return (T*)handle.AddrOfPinnedObject();
        }

        public void Dispose() => _pins.ForEach(p => p.Free());
    }
}
