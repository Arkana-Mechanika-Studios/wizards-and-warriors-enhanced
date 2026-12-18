using System.Text;
using System.Text.Json;
using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.Runner.Walk;

namespace WW.Net;

/// <summary>What a new adventure is made with (the settings of new games when the host started it): the rules' preset and the mods' ids.</summary>
/// <param name="Rules">The rules of new games (<see cref="GameSettings.Rules"/>: "fixed" or "classic").</param>
/// <param name="Mods">The mods of new games (<see cref="PackSettings.Mods"/>), by id.</param>
// new: v18d (a session's new adventure)
public sealed record NewGames(string Rules, IReadOnlyList<string> Mods);

/// <summary>
/// How a session's host makes its game: a save of the host's,
/// or a new adventure (<see cref="Save"/> null: the game's starting world, as START THE GAME begins it, with <see cref="New"/>'s rules and mods); its roster,
/// the generator's seed, and the settings the walk is played with (the room's difficulty and encounters among them). Kept as the start of the session's
/// recording (<see cref="SessionTape"/>), which so says which adventure it was, and a replay makes the same game.
/// </summary>
/// <param name="Save">The save's bytes (the one the host chose), null for a new adventure.</param>
/// <param name="Roster">The host's roster (its town's), null: none.</param>
/// <param name="Seed">The generator's seed of the load and of the town.</param>
/// <param name="Gameplay">The game settings the walk is played with.</param>
/// <param name="Mouse">The mouse settings the walk is played with (the host's own look).</param>
// new: no original counterpart (the original's controller played its own installation's world files)
public sealed record SessionStart(byte[]? Save, byte[]? Roster, uint Seed, GameplaySettings Gameplay, MouseSettings Mouse)
{
    // the start's first byte: which adventure it is
    private const byte SaveKind = 0, NewKind = 1;

    /// <summary>A new adventure's rules and mods (the settings of new games); used when <see cref="Save"/> is null.</summary>
    public NewGames New { get; init; } = new(new GameSettings().Rules, []);

    /// <summary>The session plays a new adventure (the game's starting world), not a save.</summary>
    public bool IsNewAdventure => Save is null;

    // A save already includes both archives. A new adventure starts from loose files on the host.
    private byte[]? WorldArchive { get; init; }
    private byte[]? InnArchive { get; init; }

    /// <summary>A new host's pouch companion. Older recordings started without importing pouches.</summary>
    public byte[]? HostPouches { get; init; }

    /// <summary>
    /// The host's game: the save loaded with the settings' difficulty, or a new adventure (<see cref="NewGame.SessionWorld"/>); its town over the roster at the
    /// seed (<paramref name="town"/> opens it, the host's own: its roster file and shops; null: in memory over <see cref="Roster"/>), the settings' rule inputs set.
    /// </summary>
    /// <exception cref="WW.Content.ContentFormatException">The save cannot be loaded.</exception>
    public WalkGame Make(IGameFiles files, Func<IGameFiles, uint, TownGame>? town = null)
    {
        if (Save is null)
        {
            return MakeNew(files, town);
        }
        var start = LevelLoader.WithDifficulty(LevelLoader.LoadSave(Save, files, Seed), Gameplay.Difficulty);
        var game = start.Files ?? files;
        var walk = new WalkGame(start) { Home = town?.Invoke(game, Seed) ?? TownGame.Open(game, Roster, _ => { }, Seed) };
        new GameSettings { Gameplay = Gameplay, Mouse = Mouse }.ApplyTo(walk);
        walk.LevelStarts();
        return walk;
    }

    // a new adventure: START THE GAME's new game over the files as the mods of new games change them, its rules theirs, its world the game's starting one,
    // set aside until a player enters it by a gate (its level is made then, as a new game's gate makes it)
    private WalkGame MakeNew(IGameFiles files, Func<IGameFiles, uint, TownGame>? town)
    {
        var settings = new GameSettings { Gameplay = Gameplay, Mouse = Mouse, Rules = New.Rules };
        var mods = NewGame.ModsOf(files, New.Mods);
        var modded = files.Playing(mods);
        var folder = WorldArchive is null ? null : WorkingFiles.FromRecording(WorldArchive, InnArchive);
        var home = town?.Invoke(modded, Seed) ?? TownGame.Open(modded, Roster, _ => { }, Seed, folder);
        if (HostPouches is not null)
        {
            home.RestorePouches(HostPouches);
        }
        var game = NewGame.StartIn(home);
        game.Difficulty = () => Gameplay.Difficulty;
        game.PlaysNewGamesRules(() => settings, mods);
        var walk = game.SessionWorld();
        settings.ApplyTo(walk);
        return walk;
    }

    /// <summary>Capture the host's starting files before anyone plays the first turn.</summary>
    public byte[] Bytes(WorkingFiles? folder = null) => NetFrame.Written(w =>
    {
        w.Write(Save is null ? NewKind : SaveKind);
        if (Save is null)
        {
            w.Write(JsonSerializer.Serialize(New));
        }
        else
        {
            Messages.Bytes(w, Save);
        }
        Messages.Bytes(w, Roster);
        w.Write(Seed);
        w.Write(JsonSerializer.Serialize(Gameplay));
        w.Write(JsonSerializer.Serialize(Mouse));
        if (IsNewAdventure && (folder?.Pack(null) ?? WorldArchive) is { } archive)
        {
            Messages.Bytes(w, archive);
            Messages.Bytes(w, folder is null ? InnArchive : folder.Adventure);
            if (HostPouches is not null)
            {
                Messages.Bytes(w, HostPouches);
            }
        }
    });

    /// <summary>A start read back.</summary>
    /// <exception cref="InvalidDataException">The start names no adventure this build knows.</exception>
    public static SessionStart Read(byte[] bytes)
    {
        using var r = new BinaryReader(new MemoryStream(bytes), Encoding.UTF8);
        var kind = r.ReadByte();
        var (save, news) = kind switch
        {
            SaveKind => (r.ReadBytes(r.ReadInt32()), null),
            NewKind => ((byte[]?)null, JsonSerializer.Deserialize<NewGames>(r.ReadString())),
            _ => throw new InvalidDataException($"a session's start of kind {kind}: neither a save nor a new adventure"),
        };
        var roster = Messages.ReadBytes(r);
        var seed = r.ReadUInt32();
        var start = new SessionStart(save, roster, seed, JsonSerializer.Deserialize<GameplaySettings>(r.ReadString())!, JsonSerializer.Deserialize<MouseSettings>(r.ReadString())!);
        if (news is null)
        {
            return start;
        }
        start = start with { New = news };
        // Older headers ended after the mouse settings or after the two archives.
        if (r.BaseStream.Position < r.BaseStream.Length)
        {
            start = start with { WorldArchive = Messages.ReadBytes(r), InnArchive = Messages.ReadBytes(r) };
        }
        return r.BaseStream.Position == r.BaseStream.Length ? start : start with { HostPouches = Messages.ReadBytes(r) };
    }
}
