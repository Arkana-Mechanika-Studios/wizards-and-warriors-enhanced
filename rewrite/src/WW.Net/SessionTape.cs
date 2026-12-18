using System.IO.Compression;
using System.Text;
using System.Text.Json;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Net;

/// <summary>Where a session's replay first differed from its recording, or how far it held.</summary>
/// <param name="Frames">The frames played.</param>
/// <param name="Seats">The seats at the end.</param>
/// <param name="Lines">The frames' hashes compared (every seat's of every frame).</param>
/// <param name="FirstDifference">The first frame and seat whose hash differed, null when none did.</param>
// new: no original counterpart
public sealed record TapeReplay(int Frames, int Seats, int Lines, (int Frame, int Seat)? FirstDifference)
{
    /// <summary>The game played again, as the replay left it (v19a: its host options and players' names read from the recording).</summary>
    public WalkGame? Game { get; init; }

    /// <summary>Number of seat hashes that differed across the entire recording.</summary>
    public int Differences { get; init; }

    /// <summary>Values captured at the first mismatch, before the next turn reuses the scene buffers.</summary>
    public ReplayMismatch? Mismatch { get; init; }
}

/// <summary>Only Expected comes from the recording. The other values describe the local replay of that turn.</summary>
// new: WWMP stores one combined hash per seat. Keep the local components separate for comparisons between runs.
public sealed record ReplayMismatch(int Version, ulong Expected, ulong Actual, ulong State, ulong View, uint WorldSeed, string? PartySha256)
{
    internal static ReplayMismatch Capture(int version, ulong expected, ulong actual, FrameOutput output, WalkGame game)
    {
        var view = output with { StateHash = 0 };
        var (seed, party) = game.ReplayCheckpoint();
        return new(version, expected, actual, output.StateHash, SessionTape.FrameHash(version, view), seed, party);
    }
}

/// <summary>
/// The multi-seat recording of a session: what the host needs to play the session again on one
/// machine: how its game began (the caller's start, opaque here: <see cref="SessionStart"/> for the program's), the room's options, each player's arrival
/// with its roster and town's files, its drops and returns, and every frame's inputs of every seat with each seat's frame hash. The host's log of every input
/// is a lockstep log as well (the design note's section 3). Written whole at the end (Brotli); <see cref="Replay"/> plays it.
/// </summary>
// new: no original counterpart (the original recorded nothing); the single-play tape (WW.Recording) records one seat
public sealed class SessionTape
{
    private const string Magic = "WWMP";
    private const int Version = 8;
    // new: the recording's entries, one byte each before its fields
    private enum Entry : byte
    {
        Frame = 1,
        Seat = 2,
        Drop = 3,
        Rejoin = 4,
        Begin = 5,
        Announcement = 6,
    }

    private readonly MemoryStream _body = new();
    private readonly BinaryWriter _w;
    private readonly byte[] _start;

    /// <summary>A recording beginning with the caller's start (how the host's game is made again).</summary>
    public SessionTape(byte[] start)
    {
        _start = start;
        _w = new BinaryWriter(_body, Encoding.UTF8, leaveOpen: true);
    }

    /// <summary>The frames recorded.</summary>
    public int Frames { get; private set; }

    /// <summary>
    /// The session began: the room's options (version 4: the host options of ours, D17 and D18, after the original's three), whether every player starts in
    /// its own town (a room's start, in Valeia), and the host's player's name (version 4: the session's lines name it).
    /// </summary>
    public void Begin(RoomOptions options, bool inTowns, string hostName = "")
    {
        _w.Write((byte)Entry.Begin);
        _w.Write((byte)options.Safeguard);
        _w.Write((byte)options.Difficulty);
        _w.Write((byte)options.Encounters);
        _w.Write((byte)options.Talks);
        _w.Write((byte)options.TimePhase);
        _w.Write(inTowns);
        _w.Write(hostName);
    }

    /// <summary>
    /// A player was seated: its seat, name, roster, town's files, its town's generator's seed, whether it starts at the start town's inn, and the mouse options
    /// settings its member is turned with.
    /// </summary>
    public void Seat(int seat, string name, byte[]? roster, IReadOnlyDictionary<string, byte[]> files, uint seed, bool inTown, MouseSettings mouse)
    {
        _w.Write((byte)Entry.Seat);
        _w.Write(seat);
        _w.Write(name);
        Messages.Bytes(_w, roster);
        Messages.Files(_w, files);
        _w.Write(seed);
        _w.Write(inTown);
        _w.Write(JsonSerializer.Serialize(mouse));
    }

    /// <summary>
    /// A player was dropped (its connection lost or silent), left or was kicked: version 5 keeps the line the players in the world were told (empty: 5061's
    /// drop), so that a replay tells the same.
    /// </summary>
    public void Drop(int seat, string name, string? line = null)
    {
        _w.Write((byte)Entry.Drop);
        _w.Write(seat);
        _w.Write(name);
        _w.Write(line ?? "");
    }

    /// <summary>A dropped player came back.</summary>
    public void Rejoin(int seat)
    {
        _w.Write((byte)Entry.Rejoin);
        _w.Write(seat);
    }

    /// <summary>Record the exact join or return message, including the host's translation.</summary>
    internal void Announce(string line)
    {
        _w.Write((byte)Entry.Announcement);
        _w.Write(line);
    }

    /// <summary>A frame: every seat's input as the host played it, and every seat's frame hash.</summary>
    public void Frame(IReadOnlyList<FrameInput> inputs, IReadOnlyList<FrameOutput> outputs)
    {
        _w.Write((byte)Entry.Frame);
        _w.Write(inputs.Count);
        for (var i = 0; i < inputs.Count; i++)
        {
            InputCodec.Write(_w, inputs[i]);
            _w.Write(FrameHasher.SessionHash(outputs[i]));
        }
        Frames++;
    }

    /// <summary>The recording's bytes: its mark, the start, the entries, Brotli.</summary>
    public byte[] Bytes()
    {
        _w.Flush();
        using var file = new MemoryStream();
        using (var w = new BinaryWriter(new BrotliStream(file, CompressionLevel.Optimal, leaveOpen: true), Encoding.UTF8))
        {
            w.Write(Encoding.ASCII.GetBytes(Magic));
            w.Write(Version);
            w.Write(_start.Length);
            w.Write(_start);
            // Write the existing buffer straight into Brotli. Only the used bytes belong to the recording.
            w.Write(_body.GetBuffer(), 0, (int)_body.Length);
        }
        return file.ToArray();
    }

    /// <summary>The start a recording began with (to make the host's game again).</summary>
    /// <exception cref="InvalidDataException">Not a session's recording, or another version.</exception>
    public static byte[] StartOf(byte[] tape)
    {
        using var r = Open(tape, out _);
        return r.ReadBytes(r.ReadInt32());
    }

    /// <summary>
    /// Plays a recording again on one machine: the host's game made again by <paramref name="make"/> from the recording's start, each player seated as it came
    /// (its town over <paramref name="files"/>, its roster and files), dropped and back as it was, every frame's inputs of every seat played; each seat's frame
    /// hash compared with the recorded one. Set <paramref name="v19bScenes"/> for a known v19b tape.
    /// Both v19b and v19c wrote version 5 without a build identifier.
    /// </summary>
    /// <exception cref="InvalidDataException">Not a session's recording, or another version.</exception>
    public static TapeReplay Replay(byte[] tape, Func<byte[], WalkGame> make, IGameFiles files, bool v19bScenes = false)
    {
        using var r = Open(tape, out var version);
        if (v19bScenes && version != 5)
        {
            throw new InvalidDataException("v19b scenes require a version 5 session recording");
        }
        var game = make(r.ReadBytes(r.ReadInt32()));
        game.ReplaySessionVersion(version, v19bScenes);
        var (frames, lines, differences, begun) = (0, 0, 0, false);
        (int, int)? first = null;
        ReplayMismatch? mismatch = null;
        // a session started before its recording (the command line's at once): begun as it begins, on the first entry
        void Begun()
        {
            if (!begun)
            {
                (begun, game.ShowsLoading) = (true, true);
                game.StartSession();
            }
        }
        while (r.BaseStream.Position < r.BaseStream.Length)
        {
            switch ((Entry)r.ReadByte())
            {
                case Entry.Begin:
                    begun = true;
                    BeginAgain(r, game);
                    break;
                case Entry.Seat:
                    Begun();
                    SeatAgain(r, game, files, version);
                    break;
                case Entry.Drop:
                    var dropped = r.ReadInt32();
                    var name = r.ReadString();
                    var told = r.ReadString();
                    game.Drop(game.Seats[dropped], name, told.Length > 0 ? told : null);
                    break;
                case Entry.Rejoin:
                    game.Rejoin(game.Seats[r.ReadInt32()]);
                    break;
                case Entry.Announcement when version >= 6:
                    game.Tell(r.ReadString());
                    break;
                case Entry.Frame:
                    Begun();
                    var count = r.ReadInt32();
                    var inputs = new FrameInput[count];
                    var hashes = new ulong[count];
                    for (var i = 0; i < count; i++)
                    {
                        inputs[i] = InputCodec.Read(r);
                        hashes[i] = r.ReadUInt64();
                    }
                    var outputs = game.Frames(inputs);
                    for (var i = 0; i < count; i++)
                    {
                        lines++;
                        var actual = FrameHash(version, outputs[i]);
                        if (actual != hashes[i])
                        {
                            differences++;
                            first ??= (frames, i);
                            mismatch ??= ReplayMismatch.Capture(version, hashes[i], actual, outputs[i], game);
                        }
                    }
                    frames++;
                    break;
                default:
                    throw new InvalidDataException("a session recording's entry of no known kind");
            }
        }
        return new TapeReplay(frames, game.Seats.Count, lines, first) { Game = game, Differences = differences, Mismatch = mismatch };
    }

    internal static ulong FrameHash(int version, in FrameOutput output) =>
        version == 5 ? FrameHasher.Hash(output) : FrameHasher.SessionHash(output);

    private static void BeginAgain(BinaryReader r, WalkGame game)
    {
        var options = new RoomOptions(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
        var inTowns = r.ReadBoolean();
        (game.ProtectsTalkers, game.SharedTimePhase, game.Seats[0].PlayerName) = (options.ProtectsTalkers, options.SharesTimePhase, r.ReadString());
        if (inTowns)
        {
            game.StartSessionInTown(options.Safeguard, RoomOptions.StartTown);
        }
        else
        {
            game.StartSession();
        }
        game.ShowsLoading = true;
    }

    // a player seated again as recorded: its town over the files, its roster and town files, its seed; its hub opened after the seat (a network game's town)
    private static void SeatAgain(BinaryReader r, WalkGame game, IGameFiles files, int version)
    {
        var seat = r.ReadInt32();
        var name = r.ReadString();
        var roster = Messages.ReadBytes(r);
        var townFiles = Messages.ReadFiles(r);
        var played = version == 5 ? files : game.Files ?? files;
        var town = TownGame.OfPlayer(played, roster, townFiles, _ => { }, r.ReadUInt32(), useHostFolder: version == 5);
        var inTown = r.ReadBoolean();
        var mouse = r.ReadString();
        var added = game.AddSeat(town);
        if (added.Number != seat)
        {
            throw new InvalidDataException($"the recording seats {name} at {seat}, the replay at {game.Seats.Count - 1}");
        }
        added.UseMouse(JsonSerializer.Deserialize<MouseSettings>(mouse) ?? new MouseSettings());
        added.PlayerName = name;
        if (inTown)
        {
            town.AllToInn(RoomOptions.StartTown);           // as the host seated it (NetHost.Seat)
        }
    }

    // a recording's reader after its mark and version
    private static BinaryReader Open(byte[] tape, out int version)
    {
        var body = new MemoryStream();
        using (var brotli = new BrotliStream(new MemoryStream(tape), CompressionMode.Decompress))
        {
            brotli.CopyTo(body);
        }
        body.Position = 0;
        var r = new BinaryReader(body, Encoding.UTF8);
        var magic = Encoding.ASCII.GetString(r.ReadBytes(Magic.Length));
        version = r.ReadInt32();
        if (magic != Magic || version is < 5 or > Version)
        {
            throw new InvalidDataException("not a session recording of this version");
        }
        return r;
    }
}
