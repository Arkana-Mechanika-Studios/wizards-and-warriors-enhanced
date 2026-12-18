using System.Runtime.InteropServices;
using System.Text;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Net;

/// <summary>
/// One seat's frame as the session's host sends it and a player's host draws it: the frame's output (<see cref="FrameOutput"/>: the scene's arrays, the 2D
/// screen, the town's party, the sounds, the music), the world's overlay, the screen's values and the level's lists, each a section of bytes in a fixed
/// order. The scene's records lie as their structs do in memory (the handshake asks the same build on both sides, Windows and Linux x64 alike). The bytes are
/// the frame: a frame decoded on a player's host has the same sections as the host's (<see cref="FrameCodec"/>), and <see cref="Output"/> gives it back as a
/// frame a host draws.
/// </summary>
// new: no original counterpart (model C of the design note: the host runs the one world and sends each player its frame)
public sealed unsafe class NetFrame
{
    /// <summary>The sections, in this order.</summary>
    // new: no original counterpart
    public enum Section
    {
        /// <summary>The frame's number, hash, cursor, end, the scene's time, level, interior, party count, camera and air, the music.</summary>
        Head,
        /// <summary>The scene's objects (<see cref="SceneObject"/>), keyed by their id.</summary>
        Objects,
        /// <summary>The objects past the game's draw range.</summary>
        FarObjects,
        /// <summary>The buildings' placements.</summary>
        Placements,
        /// <summary>The moved BSP models.</summary>
        Models,
        /// <summary>Nearby door and lift controls and their measured travel.</summary>
        Passages,
        /// <summary>The sprites.</summary>
        Sprites,
        /// <summary>The plasmas' pictures.</summary>
        Bitmaps,
        /// <summary>The spell effects' lights.</summary>
        Lights,
        /// <summary>The shadows.</summary>
        Shadows,
        /// <summary>The shadows' corners.</summary>
        ShadowVertices,
        /// <summary>The 2D screen: its kind, pictures, elements and texts.</summary>
        Screen,
        /// <summary>The town's party panel.</summary>
        Party,
        /// <summary>The sound requests and their files' paths.</summary>
        Sounds,
        /// <summary>The world's overlay (<see cref="WalkOverlay"/>).</summary>
        Overlay,
        /// <summary>The screen's values (<see cref="PanelValues"/>).</summary>
        Values,
        /// <summary>The level's model and building names and its water (sent again only when they change).</summary>
        Level,
    }

    /// <summary>The number of sections.</summary>
    public const int SectionCount = (int)Section.Level + 1;

    private readonly byte[][] _sections;

    internal NetFrame(byte[][] sections) => _sections = sections;

    /// <summary>A section's bytes.</summary>
    public ReadOnlySpan<byte> this[Section section] => _sections[(int)section];

    internal byte[] Bytes(int section) => _sections[section];

    /// <summary>The whole frame's bytes (every section's).</summary>
    public int Size => _sections.Sum(s => s.Length);

    /// <summary>The frame's number.</summary>
    public uint Number => BitConverter.ToUInt32(_sections[(int)Section.Head], 0);

    // The transport sequence identifies the picture at the host. The game frame number can start at zero or skip.
    internal uint Sequence { get; set; } = uint.MaxValue;

    /// <summary>Whether the frame reads the menu key as a typed Escape (the head's last byte: <see cref="WalkSeat.TakesEscape"/>).</summary>
    public bool TakesEscape => _sections[(int)Section.Head][^1] != 0;

    /// <summary>Whether another frame has the same bytes in every section.</summary>
    public bool SameAs(NetFrame other) => _sections.Zip(other._sections).All(p => p.First.AsSpan().SequenceEqual(p.Second));

    /// <summary>The sections that differ from another frame's, by name (a test's message).</summary>
    public IEnumerable<Section> Differences(NetFrame other) =>
        Enumerable.Range(0, SectionCount).Where(i => !_sections[i].AsSpan().SequenceEqual(other._sections[i])).Select(i => (Section)i);

    /// <summary>The record size of a section that is an array of one struct, 0 for a section of mixed parts.</summary>
    internal static int RecordSize(int section) => (Section)section switch
    {
        Section.Objects or Section.FarObjects => sizeof(SceneObject),
        Section.Placements => sizeof(SceneBspPlacement),
        Section.Models => sizeof(SceneBspModel),
        Section.Passages => sizeof(ScenePassage),
        Section.Sprites => sizeof(SceneSprite),
        Section.Bitmaps => sizeof(SceneBitmap),
        Section.Lights => sizeof(SceneLight),
        Section.Shadows => sizeof(SceneShadow),
        Section.ShadowVertices => sizeof(SceneShadowVertex),
        _ => 0,
    };

    /// <summary>
    /// The frame of a seat's output, with the overlay and the screen's values its host draws beside it and the level's lists (<see cref="Level"/>, made once a
    /// level by the session's host).
    /// </summary>
    /// <param name="output">The seat's frame.</param>
    /// <param name="overlay">The world's overlay as the seat sees it.</param>
    /// <param name="values">The screen's values.</param>
    /// <param name="level">The level's lists.</param>
    /// <param name="takesEscape">The frame reads the menu key as a typed Escape (<see cref="WalkSeat.TakesEscape"/>).</param>
    /// <param name="stops">Stops from skipped pictures, applied before new sounds on the same voices.</param>
    public static NetFrame Of(in FrameOutput output, WalkOverlay overlay, PanelValues values, byte[] level, bool takesEscape = false, SoundRequest[]? stops = null)
    {
        var scene = output.Scene;
        var sections = new byte[SectionCount][];
        sections[(int)Section.Head] = Head(output, takesEscape);
        sections[(int)Section.Objects] = Raw(scene.ObjectSpan);
        sections[(int)Section.FarObjects] = Raw(scene.FarObjectSpan);
        sections[(int)Section.Placements] = Raw(scene.PlacementSpan);
        sections[(int)Section.Models] = Raw(scene.ModelSpan);
        sections[(int)Section.Passages] = Raw(scene.PassageSpan);
        sections[(int)Section.Sprites] = Raw(scene.SpriteSpan);
        sections[(int)Section.Bitmaps] = Raw(scene.BitmapSpan);
        sections[(int)Section.Lights] = Raw(scene.LightSpan);
        sections[(int)Section.Shadows] = Raw(scene.ShadowSpan);
        sections[(int)Section.ShadowVertices] = Raw(scene.ShadowVertexSpan);
        sections[(int)Section.Screen] = Screen(output.Screen);
        sections[(int)Section.Party] = Party(output.Party);
        sections[(int)Section.Sounds] = Sounds(output.Sounds, stops);
        sections[(int)Section.Overlay] = Written(w => OverlayCodec.Write(w, overlay));
        sections[(int)Section.Values] = Written(w => OverlayCodec.Values(w, values));
        sections[(int)Section.Level] = level;
        return new NetFrame(sections);
    }

    /// <summary>
    /// A level's lists as the frames carry them: the model names and the building names a scene's ids index (a player's host loads them from its own game
    /// files), and the outdoor water, static for the level.
    /// </summary>
    public static byte[] Level(IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames, SceneWater water) => Written(w =>
    {
        w.Write(modelNames.Count);
        foreach (var name in modelNames)
        {
            w.Write(name);
        }
        w.Write(bspNames.Count);
        foreach (var name in bspNames)
        {
            w.Write(name);
        }
        w.Write(water.Width);
        w.Write(water.Height);
        w.Write(Raw(water.TileSpan));
        w.Write(water.WaveCount);
        w.Write(Raw(water.WaveSpan));
    });

    private static byte[] Head(FrameOutput output, bool takesEscape)
    {
        var scene = output.Scene;
        var (camera, atmosphere) = (scene.Camera, scene.Atmosphere);
        return Written(w =>
        {
            w.Write(output.FrameNumber);
            w.Write(output.StateHash);
            w.Write(output.CursorShape);
            w.Write(output.Ended);
            w.Write(scene.TimeMs);
            w.Write(scene.Spoke);
            w.Write(scene.InteriorBspId);
            w.Write(scene.PartyCount);
            w.Write(Raw(new ReadOnlySpan<SceneCamera>(in camera)));
            w.Write(Raw(new ReadOnlySpan<SceneAtmosphere>(in atmosphere)));
            w.Write((byte)output.Music.Action);
            w.Write(output.Music.Track);
            w.Write(takesEscape);
        });
    }

    private static byte[] Screen(in ScreenFrame screen)
    {
        var s = screen;
        return Written(w =>
        {
            w.Write((byte)s.Kind);
            w.Write(s.PictureSet);
            w.Write(s.Picture);
            w.Write(s.WideColumns);
            w.Write(s.ElementCount);
            w.Write(Raw(s.ElementSpan));
            w.Write(s.TextLength);
            w.Write(Raw(s.Text == null ? default : new ReadOnlySpan<char>(s.Text, s.TextLength)));
        });
    }

    private static byte[] Party(in ScreenParty party)
    {
        var p = party;
        return Written(w =>
        {
            w.Write(p.Given);
            w.Write(p.Count);
            w.Write(Raw(p.MemberSpan));
            w.Write(p.NamesLength);
            w.Write(Raw(p.Names == null ? default : new ReadOnlySpan<char>(p.Names, p.NamesLength)));
        });
    }

    private static byte[] Sounds(in SoundFrame sounds, SoundRequest[]? stops)
    {
        var s = sounds;
        return Written(w =>
        {
            w.Write(s.RequestCount + (stops?.Length ?? 0));
            if (stops is { Length: > 0 })
            {
                w.Write(MemoryMarshal.AsBytes(stops.AsSpan()));
            }
            w.Write(Raw(s.RequestSpan));
            w.Write(s.PathsLength);
            w.Write(Raw(s.Paths == null ? default : new ReadOnlySpan<char>(s.Paths, s.PathsLength)));
        });
    }

    private static byte[] Raw<T>(ReadOnlySpan<T> span) where T : unmanaged => MemoryMarshal.AsBytes(span).ToArray();

    internal static byte[] Written(Action<BinaryWriter> write)
    {
        using var stream = new MemoryStream();
        using (var w = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            write(w);
        }
        return stream.ToArray();
    }

    // ---- the frame back as a host draws it ----

    private FrameOutput? _output;
    private readonly List<object> _pinned = [];

    /// <summary>The world's overlay of the frame.</summary>
    public WalkOverlay Overlay => Read(Section.Overlay, OverlayCodec.Read);

    /// <summary>The screen's values of the frame.</summary>
    public PanelValues Values => Read(Section.Values, OverlayCodec.Values);

    /// <summary>The level's model names (a scene object's model id indexes them).</summary>
    public IReadOnlyList<string> ModelNames => LevelLists().Models;

    /// <summary>The level's building names (a placement's BSP id indexes them).</summary>
    public IReadOnlyList<string> BspNames => LevelLists().Bsps;

    private (string[] Models, string[] Bsps)? _lists;

    private (string[] Models, string[] Bsps) LevelLists() => _lists ??= Read(Section.Level, r =>
        ((string[])[.. Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadString())], (string[])[.. Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadString())]));

    private T Read<T>(Section section, Func<BinaryReader, T> read)
    {
        using var r = new BinaryReader(new MemoryStream(_sections[(int)section]), Encoding.UTF8);
        return read(r);
    }

    /// <summary>
    /// The frame as the output a host draws: its arrays pinned for this object's life (the output's pointers stay valid while the frame is kept).
    /// </summary>
    public FrameOutput Output() => _output ??= MakeOutput();

    private FrameOutput MakeOutput()
    {
        using var head = new BinaryReader(new MemoryStream(_sections[(int)Section.Head]));
        var (number, hash, cursor, ended) = (head.ReadUInt32(), head.ReadUInt64(), head.ReadByte(), head.ReadBoolean());
        var (time, spoke, interior, partyCount) = (head.ReadUInt32(), head.ReadInt32(), head.ReadInt32(), head.ReadInt32());
        var camera = MemoryMarshal.Read<SceneCamera>(head.ReadBytes(sizeof(SceneCamera)));
        var atmosphere = MemoryMarshal.Read<SceneAtmosphere>(head.ReadBytes(sizeof(SceneAtmosphere)));
        var music = new MusicRequest((MusicAction)head.ReadByte(), head.ReadInt32());
        var objects = Pin<SceneObject>(_sections[(int)Section.Objects], out var objectCount);
        var far = Pin<SceneObject>(_sections[(int)Section.FarObjects], out var farCount);
        var placements = Pin<SceneBspPlacement>(_sections[(int)Section.Placements], out var placementCount);
        var models = Pin<SceneBspModel>(_sections[(int)Section.Models], out var modelCount);
        var passages = Pin<ScenePassage>(_sections[(int)Section.Passages], out var passageCount);
        var sprites = Pin<SceneSprite>(_sections[(int)Section.Sprites], out var spriteCount);
        var bitmaps = Pin<SceneBitmap>(_sections[(int)Section.Bitmaps], out var bitmapCount);
        var lights = Pin<SceneLight>(_sections[(int)Section.Lights], out var lightCount);
        var shadows = Pin<SceneShadow>(_sections[(int)Section.Shadows], out var shadowCount);
        var corners = Pin<SceneShadowVertex>(_sections[(int)Section.ShadowVertices], out var cornerCount);
        var scene = new SceneFrame(time, spoke, interior, camera, atmosphere, objects, objectCount, placements, placementCount, models, modelCount)
        {
            FarObjects = far,
            Passages = passages,
            PassageCount = passageCount,
            FarObjectCount = farCount,
            Sprites = sprites,
            SpriteCount = spriteCount,
            Bitmaps = bitmaps,
            BitmapCount = bitmapCount,
            Lights = lights,
            LightCount = lightCount,
            Shadows = shadows,
            ShadowCount = shadowCount,
            ShadowVertices = corners,
            ShadowVertexCount = cornerCount,
            PartyCount = partyCount,
            Water = Water(),
        };
        return new FrameOutput(number, hash, cursor, scene) { Ended = ended, Screen = ScreenOf(), Party = PartyOf(), Sounds = SoundsOf(), Music = music };
    }

    private SceneWater Water()
    {
        using var r = new BinaryReader(new MemoryStream(_sections[(int)Section.Level]), Encoding.UTF8);
        for (var list = 0; list < 2; list++)
        {
            for (var n = r.ReadInt32(); n > 0; n--)
            {
                r.ReadString();
            }
        }
        var (width, height) = (r.ReadInt32(), r.ReadInt32());
        var tiles = Pin<SceneWaterTile>(r.ReadBytes(width * height * sizeof(SceneWaterTile)), out _);
        var waveCount = r.ReadInt32();
        var waves = Pin<SceneWave>(r.ReadBytes(waveCount * sizeof(SceneWave)), out _);
        return width == 0 ? default : new SceneWater(width, height, tiles, waves, waveCount);
    }

    private ScreenFrame ScreenOf()
    {
        using var r = new BinaryReader(new MemoryStream(_sections[(int)Section.Screen]));
        var (kind, set, picture, wide) = ((ScreenKind)r.ReadByte(), r.ReadInt32(), r.ReadInt32(), r.ReadInt32());
        var count = r.ReadInt32();
        var elements = Pin<ScreenElement>(r.ReadBytes(count * sizeof(ScreenElement)), out _);
        var length = r.ReadInt32();
        var text = Pin<char>(r.ReadBytes(length * sizeof(char)), out _);
        return new ScreenFrame(kind, set, picture, count == 0 ? null : elements, count, length == 0 ? null : text, length) { WideColumns = wide };
    }

    private ScreenParty PartyOf()
    {
        using var r = new BinaryReader(new MemoryStream(_sections[(int)Section.Party]));
        var (given, count) = (r.ReadBoolean(), r.ReadInt32());
        var members = Pin<ScreenMember>(r.ReadBytes(count * sizeof(ScreenMember)), out _, keepEmpty: given);
        var length = r.ReadInt32();
        var names = Pin<char>(r.ReadBytes(length * sizeof(char)), out _);
        return new ScreenParty(given ? members : null, count, length == 0 ? null : names, length);
    }

    private SoundFrame SoundsOf()
    {
        using var r = new BinaryReader(new MemoryStream(_sections[(int)Section.Sounds]));
        var count = r.ReadInt32();
        var requests = Pin<SoundRequest>(r.ReadBytes(count * sizeof(SoundRequest)), out _);
        var length = r.ReadInt32();
        var paths = Pin<char>(r.ReadBytes(length * sizeof(char)), out _);
        return count == 0 ? default : new SoundFrame(requests, count, length == 0 ? null : paths, length);
    }

    // a section's records copied into a pinned array this frame keeps (null and 0 for none; with keepEmpty an array of one for none, so the pointer is given)
    private T* Pin<T>(ReadOnlySpan<byte> bytes, out int count, bool keepEmpty = false) where T : unmanaged
    {
        count = bytes.Length / sizeof(T);
        if (count == 0 && !keepEmpty)
        {
            return null;
        }
        var array = GC.AllocateArray<T>(Math.Max(count, 1), pinned: true);
        bytes.CopyTo(MemoryMarshal.AsBytes(array.AsSpan()));
        _pinned.Add(array);
        return (T*)System.Runtime.CompilerServices.Unsafe.AsPointer(ref array[0]);
    }
}
