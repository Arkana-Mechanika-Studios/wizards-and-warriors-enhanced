using System.Text;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Mods;

namespace WW.Net;

/// <summary>The session's messages, by their first byte.</summary>
// new: no original counterpart as a list; the original's DirectPlay messages were about 160 (network.c), the session's are these
public enum MessageKind : byte
{
    /// <summary>A player's first message: its build, rules, name, token, roster and town's files (<see cref="Hello"/>).</summary>
    Hello = 1,
    /// <summary>The host takes the player: its seat and player number.</summary>
    Welcome = 2,
    /// <summary>The host refuses the player (<see cref="Refusal"/>, a line); the connection closes.</summary>
    Refused = 3,
    /// <summary>A player's frame input, with the last frame it has.</summary>
    Input = 4,
    /// <summary>A seat's frame, as a change from a frame the player has (<see cref="FrameCodec"/>).</summary>
    Frame = 5,
    /// <summary>The player's roster, as the host's town for it wrote it (D3: back to the player's own).</summary>
    Roster = 6,
    /// <summary>The player's town's files that changed (its shops' stock, the guild's), by name.</summary>
    TownFiles = 7,
    /// <summary>The game room as the host has it (<see cref="WW.Runner.Menus.RoomState"/>) and the player's place in it (round R5).</summary>
    Room = 8,
    /// <summary>A player's act in the game room (<see cref="WW.Runner.Menus.RoomAct"/>: Ready, a chat line, Exit).</summary>
    RoomAct = 9,
    /// <summary>The host started the game: the player's frames follow (its town first).</summary>
    Started = 10,
    /// <summary>The host kicked the player (R6): its reason and whether it is banned; its roster came before, its connection closes after.</summary>
    Kicked = 11,
    /// <summary>A guest chose Leave and is waiting for its character to return to town.</summary>
    Leave = 12,
    /// <summary>The host's reply to Leave, carrying the roster after the guest left the world.</summary>
    FinalRoster = 13,
    /// <summary>The host is ending the session. The next ordered roster is the last one.</summary>
    HostEnding = 14,
    /// <summary>The guest saved the roster sent after HostEnding.</summary>
    RosterSaved = 15,
    /// <summary>The host committed this generation, or a reconnect has just recovered its status.</summary>
    CampaignSaved = 16,
    /// <summary>No personal roster is due on departure from a shared campaign.</summary>
    CampaignEnded = 17,
    /// <summary>A guest asks to let the campaign continue without them.</summary>
    StayAtInn = 18,
    /// <summary>Only a positive reply ends play and leaves the character at the inn.</summary>
    InnReply = 19,
    /// <summary>A fresh challenge for a campaign connection.</summary>
    CampaignChallenge = 20,
}

/// <summary>Why the host refuses a player (D14 of the design note: one world runs one build and one rule set).</summary>
// new: no original counterpart (the original checked nothing: 5046 "Network Error~%s Unable To Join" was its one refusal, a full party)
public enum Refusal : byte
{
    /// <summary>Taken.</summary>
    None = 0,
    /// <summary>Another version of the session's messages.</summary>
    Protocol = 1,
    /// <summary>Another build of the game.</summary>
    Build = 2,
    /// <summary>Other rules (Classic or Fixed, or a switch set otherwise).</summary>
    Rules = 3,
    /// <summary>Other rule mods (an id, a version or a content missing or different).</summary>
    RuleMods = 4,
    /// <summary>The session has its six players.</summary>
    Full = 5,
    /// <summary>The password given is not the session's (ours: the design note's section 5).</summary>
    Password = 6,
    /// <summary>The host banned the player for the session (ours: R6, the host's kick with 6010 Ban User).</summary>
    Banned = 7,
    /// <summary>The supplied roster is incomplete or invalid.</summary>
    Roster = 8,
    /// <summary>The player has no available seat in this generation.</summary>
    Campaign = 9,
}

/// <summary>
/// What one world must share (D14 of the design note): the build, the rules and the rule mods; the language pack and the look mods are each player's own.
/// </summary>
/// <param name="Build">The build (the program's version and commit).</param>
/// <param name="Rules">The rules in a line (<c>WalkGame.RulesLine</c>'s: "Fixed", "Classic, with 1.1.18c on").</param>
/// <param name="RuleMods">
/// Each rule mod's mark and content hash in a line ("id version hash", <see cref="RuleModLines"/>): the host's, the mods its world plays; a player's, the rule
/// mods it has installed (it needs every one the host plays, the same).
/// </param>
// new: no original counterpart
public sealed record SessionRules(string Build, string Rules, IReadOnlyList<string> RuleMods)
{
    /// <summary>The build of this program (the runner's version and, when built with one, its commit).</summary>
    public static string ThisBuild
    {
        get
        {
            var assembly = typeof(WW.Runner.GameRunner).Assembly;
            var version = assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
                .Cast<System.Reflection.AssemblyInformationalVersionAttribute>().FirstOrDefault()?.InformationalVersion ?? "unknown";
            var commit = assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), false).Cast<System.Reflection.AssemblyMetadataAttribute>()
                .FirstOrDefault(a => a.Key == "Commit")?.Value;
            return commit is null ? version : $"{version}+{commit}";
        }
    }

    /// <summary>
    /// The lines of rule mods (the look mods left out: pictures only, each player's own): each one's mark (<see cref="WW.Runner.Mods.InstalledMod.Mark"/>: its id and
    /// version) and the first 16 hex digits of the SHA-256 of its content (its rule lines, its data changes, its pictures' and models' names and bytes).
    /// </summary>
    // new: D14 of the design note (the rule mods by id, version and content)
    public static IReadOnlyList<string> RuleModLines(IEnumerable<WW.Runner.Mods.InstalledMod> mods) =>
        [.. mods.Where(m => !m.IsLook).Select(m => $"{m.Mark} {m.ContentHash()}")];

    /// <summary>
    /// Why a player with <paramref name="player"/>'s rules may not join a world with these (none: it may): another build, other rules, or a rule mod the world
    /// plays that the player lacks or has otherwise (its version or content). The player's look mods and language are its own.
    /// </summary>
    public Refusal Refuses(SessionRules player) =>
        player.Build != Build ? Refusal.Build
        : player.Rules != Rules ? Refusal.Rules
        : !RuleMods.All(player.RuleMods.Contains) ? Refusal.RuleMods
        : Refusal.None;
}

/// <summary>A player's first message.</summary>
/// <param name="Protocol">The version of the session's messages it speaks.</param>
/// <param name="Rules">Its build, rules and rule mods.</param>
/// <param name="Name">The player's name (6017 Enter Your Name).</param>
/// <param name="Token">The player's own token: the same player coming back after a drop gets its seat again (D15).</param>
/// <param name="Roster">Its roster's file (null: none).</param>
/// <param name="TownFiles">Its town's files (its shops' stock, the guild's), by name.</param>
// new: no original counterpart (the original's player sent its character at the world's entry: NetMsg_ADDPC_)
public sealed record Hello(int Protocol, SessionRules Rules, string Name, string Token, byte[]? Roster, IReadOnlyDictionary<string, byte[]> TownFiles)
{
    /// <summary>The password the player gives (the session's, when it asks for one; empty: none).</summary>
    public string Password { get; init; } = "";

    /// <summary>The exact room and checkpoint selected in discovery.</summary>
    public CampaignOffer? Campaign { get; init; }

    // Assigned by the host after verifying the challenge, never read from a guest packet.
    internal SeatKeys? Verified { get; init; }

    /// <summary>The player's mouse settings: the host turns the player's member with them, as the player's own program would (null: the defaults).</summary>
    public WW.Runner.Menus.MouseSettings? Mouse { get; init; }

    /// <summary>This greeting with the mouse settings of <paramref name="settings"/>.</summary>
    public Hello WithMouseOf(WW.Runner.Menus.GameSettings settings) => this with { Mouse = settings.Mouse };
}

/// <summary>The messages' bytes.</summary>
// new: no original counterpart
public static class Messages
{
    /// <summary>The version of the session's messages this build speaks.</summary>
    // Protocol 11 adds voluntary inn stays and the host reply.
    public const int Protocol = 12;

    /// <summary>A Hello's bytes.</summary>
    public static byte[] Of(Hello hello) => Message(MessageKind.Hello, w =>
    {
        w.Write(hello.Protocol);
        w.Write(hello.Rules.Build);
        w.Write(hello.Rules.Rules);
        Strings(w, hello.Rules.RuleMods);
        w.Write(hello.Name);
        w.Write(hello.Token);
        Bytes(w, hello.Roster);
        Files(w, hello.TownFiles);
        w.Write(hello.Password);
        w.Write(hello.Mouse is { } mouse ? System.Text.Json.JsonSerializer.Serialize(mouse) : "");
        WriteOffer(w, hello.Campaign);
    });

    /// <summary>A Hello read back (after its kind's byte).</summary>
    public static Hello ReadHello(BinaryReader r, bool signed = false)
    {
        var protocol = r.ReadInt32();
        var rules = new SessionRules(r.ReadString(), r.ReadString(), Strings(r));
        if (protocol != Protocol)
        {
            return new Hello(protocol, rules, "", "", null, new Dictionary<string, byte[]>());      // another version: refused before the rest is read
        }
        var hello = new Hello(protocol, rules, r.ReadString(), r.ReadString(), ReadBytes(r), ReadFiles(r)) { Password = r.ReadString() };
        var mouse = r.ReadString();
        return hello with { Campaign = ReadOffer(r, signed), Mouse = mouse.Length > 0 ? System.Text.Json.JsonSerializer.Deserialize<WW.Runner.Menus.MouseSettings>(mouse) : null };
    }

    internal static void WriteOffer(BinaryWriter writer, CampaignOffer? offer)
    {
        if (offer is null) return;
        writer.Write(offer.Id.ToByteArray());
        writer.Write(offer.Room.ToByteArray());
        writer.Write(offer.Generation);
        writer.Write(offer.Recovery);
        writer.Write(offer.Import);
    }

    internal static CampaignOffer? ReadOffer(BinaryReader reader, bool signed = false)
    {
        var remaining = reader.BaseStream.Length - reader.BaseStream.Position;
        if (remaining == 0) return null;
        if (signed ? remaining < 38 : remaining != 38) throw new InvalidDataException("Invalid campaign offer.");
        var id = new Guid(reader.ReadBytes(16));
        var room = new Guid(reader.ReadBytes(16));
        var generation = reader.ReadInt32();
        var recovery = reader.ReadByte();
        var import = reader.ReadByte();
        if (id == Guid.Empty || room == Guid.Empty || generation < 0 || recovery > 1 || import > 1 ||
            (generation == 0 ? recovery != 0 : import != 0))
        {
            throw new InvalidDataException("Invalid campaign offer.");
        }
        return new CampaignOffer(id, room, generation, recovery != 0, import != 0);
    }

    internal static byte[] CampaignSaved(int generation) => Message(MessageKind.CampaignSaved, w => w.Write(generation));

    internal static byte[] StayAtInn() => [(byte)MessageKind.StayAtInn];

    internal static byte[] InnReply(bool accepted) => Message(MessageKind.InnReply, writer => writer.Write(accepted));

    internal static byte[] CampaignEnded() => [(byte)MessageKind.CampaignEnded];

    /// <summary>The game room for a player: the room and the player's place in it (0 the host).</summary>
    public static byte[] Room(RoomState room, int place) => Message(MessageKind.Room, w =>
    {
        w.Write(place);
        w.Write(room.Session);
        w.Write(room.Players.Count);
        foreach (var player in room.Players)
        {
            w.Write(player.Name);
            w.Write(player.Ready);
            w.Write(player.Portrait);
        }
        var o = room.Options;
        w.Write((byte)o.Safeguard);
        w.Write((byte)o.Difficulty);
        w.Write((byte)o.Encounters);
        w.Write((byte)o.Talks);
        w.Write((byte)o.TimePhase);
        Strings(w, room.Chat);
        w.Write(room.Rules);
        Strings(w, room.RuleMods);
    });

    /// <summary>A game room read back (after its kind's byte): the room and the player's place.</summary>
    public static (RoomState Room, int Place) ReadRoom(BinaryReader r)
    {
        var place = r.ReadInt32();
        var session = r.ReadString();
        var players = Enumerable.Range(0, r.ReadInt32()).Select(_ => new RoomPlayer(r.ReadString(), r.ReadBoolean(), r.ReadInt32())).ToArray();
        var options = new RoomOptions(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
        return (new RoomState(session, players, options, Strings(r), r.ReadString(), Strings(r)), place);
    }

    /// <summary>A player's act in the game room.</summary>
    public static byte[] Act(RoomAct act) => Message(MessageKind.RoomAct, w =>
    {
        w.Write((byte)act.Kind);
        w.Write(act.Ready);
        w.Write(act.Text);
    });

    /// <summary>A player's act read back (after its kind's byte).</summary>
    public static RoomAct ReadAct(BinaryReader r) => new((RoomActKind)r.ReadByte(), r.ReadBoolean(), r.ReadString());

    /// <summary>The game started.</summary>
    public static byte[] Started() => Message(MessageKind.Started, _ => { });

    /// <summary>The host kicked the player: its reason (empty: none given) and whether it is banned for the session.</summary>
    public static byte[] Kicked(string reason, bool banned) => Message(MessageKind.Kicked, w =>
    {
        w.Write(reason);
        w.Write(banned);
    });

    /// <summary>The welcome: the player's seat and number.</summary>
    public static byte[] Welcome(int seat, int player) => Message(MessageKind.Welcome, w =>
    {
        w.Write(seat);
        w.Write(player);
    });

    /// <summary>A refusal and its line, with the host's rules (the player says in its own words what differs; null: not sent).</summary>
    public static byte[] Refused(Refusal why, string line, SessionRules? host = null) => Message(MessageKind.Refused, w =>
    {
        w.Write((byte)why);
        w.Write(line);
        if (host is not null)
        {
            w.Write(host.Build);
            w.Write(host.Rules);
            Strings(w, host.RuleMods);
        }
    });

    /// <summary>The host's rules after a refusal's line, null when it sent none.</summary>
    public static SessionRules? ReadHostRules(BinaryReader r) =>
        r.BaseStream.Position < r.BaseStream.Length ? new SessionRules(r.ReadString(), r.ReadString(), Strings(r)) : null;

    /// <summary>A frame's input, with the last frame the player has (<see cref="uint.MaxValue"/>: none).</summary>
    public static byte[] Input(uint has, in FrameInput input)
    {
        var copy = input;
        return Message(MessageKind.Input, w =>
        {
            w.Write(has);
            InputCodec.Write(w, copy);
        });
    }

    /// <summary>A frame: its number, the number of the frame it changes (<see cref="uint.MaxValue"/>: a key frame), the change.</summary>
    public static byte[] Frame(uint number, uint baseline, byte[] change) => Message(MessageKind.Frame, w =>
    {
        w.Write(number);
        w.Write(baseline);
        w.Write(change);
    });

    /// <summary>Ask for a final roster before closing the connection.</summary>
    public static byte[] Leave() => [(byte)MessageKind.Leave];

    /// <summary>Tell a guest to confirm its next roster after writing it.</summary>
    public static byte[] HostEnding() => [(byte)MessageKind.HostEnding];

    /// <summary>Confirm that the host's last checkpoint reached the guest's disk.</summary>
    public static byte[] RosterSaved() => [(byte)MessageKind.RosterSaved];

    /// <summary>Only the final roster confirms that an explicit leave has completed.</summary>
    public static byte[] Roster(byte[] roster, bool final = false) =>
        Message(final ? MessageKind.FinalRoster : MessageKind.Roster, w => Bytes(w, roster));

    /// <summary>A town's files sent back.</summary>
    public static byte[] TownFiles(IReadOnlyDictionary<string, byte[]> files) => Message(MessageKind.TownFiles, w => Files(w, files));

    /// <summary>The kind of a message and a reader after it.</summary>
    public static (MessageKind Kind, BinaryReader Reader) Open(byte[] message) =>
        ((MessageKind)message[0], new BinaryReader(new MemoryStream(message, 1, message.Length - 1), Encoding.UTF8));

    private static byte[] Message(MessageKind kind, Action<BinaryWriter> write) => NetFrame.Written(w =>
    {
        w.Write((byte)kind);
        write(w);
    });

    private static void Strings(BinaryWriter w, IReadOnlyList<string> list)
    {
        w.Write(list.Count);
        foreach (var s in list)
        {
            w.Write(s);
        }
    }

    private static string[] Strings(BinaryReader r) => [.. Enumerable.Range(0, r.ReadInt32()).Select(_ => r.ReadString())];

    internal static void Bytes(BinaryWriter w, byte[]? bytes)
    {
        w.Write(bytes?.Length ?? -1);
        if (bytes is not null)
        {
            w.Write(bytes);
        }
    }

    internal static byte[]? ReadBytes(BinaryReader r) => r.ReadInt32() is var n && n >= 0 ? r.ReadBytes(n) : null;

    /// <summary>Files by name.</summary>
    internal static void Files(BinaryWriter w, IReadOnlyDictionary<string, byte[]> files)
    {
        w.Write(files.Count);
        foreach (var (name, bytes) in files)
        {
            w.Write(name);
            Bytes(w, bytes);
        }
    }

    /// <summary>Files by name read back.</summary>
    public static Dictionary<string, byte[]> ReadFiles(BinaryReader r)
    {
        var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        for (var n = r.ReadInt32(); n > 0; n--)
        {
            var name = r.ReadString();
            files[name] = ReadBytes(r) ?? [];
        }
        return files;
    }
}
