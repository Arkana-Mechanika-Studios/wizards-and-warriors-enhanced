using WW.Core.RuleSets;

namespace WW.Content.Saves;

/// <summary>
/// The mod a save's game plays, against the mod the game folder holds. A save with a record of the program's own (<see cref="RulesRecord"/>,
/// <see cref="ExtrasRecord"/>) keeps its mod, or its lack of one: a game keeps its rules, as it keeps Classic or Fixed. A save with no record (the original's own,
/// or a plain Classic game's) plays the mod the folder holds, as the original's program in that folder would. A save and a folder that disagree are told to the
/// player once, at the load: the game still loads.
/// </summary>
// new: not in the original; the mods a game records
public static class SavedMods
{
    /// <summary>The rules a save file records: its rules record's preset with the first mod its extras record names that this version knows.</summary>
    public static GameRules RulesOf(ReadOnlySpan<byte> file)
    {
        var (rules, marks, _) = Records(file);
        return Rules(rules.Rules, marks);
    }

    /// <summary>What a save file's gap records: its rules record, the mods its extras record names, and whether it holds any record of the program's.</summary>
    public static (SavedRules Rules, IReadOnlyList<ModMark> Mods, bool Any) Records(ReadOnlySpan<byte> file)
    {
        var (at, length) = SaveFile.GapOf(file);
        var gap = file.Slice(at, length);
        return (RulesRecord.Read(SaveGap.Rules(gap)), ExtrasRecord.Mods(SaveGap.Extras(gap)), length > 0);
    }

    /// <summary>The rules of a preset's record with the first known mod of the marks (none: no mod).</summary>
    public static GameRules Rules(GameRules preset, IReadOnlyList<ModMark> marks) => preset.WithMod(marks.Select(m => m.Known).FirstOrDefault(k => k is not null));

    /// <summary>
    /// The save as it is to be played in a folder holding <paramref name="folderMod"/> (none: null): its rules settled (see the class) and, where the save and the
    /// folder disagree or the save names a mod this version does not know, a sentence added to its <see cref="SaveGame.RulesNotice"/>.
    /// </summary>
    public static SaveGame Settle(SaveGame save, GameMod? folderMod)
    {
        if (!save.KeepsOwnRecord)
        {
            return save with { GameRules = save.GameRules.WithMod(folderMod) };
        }
        var mod = save.GameRules.Mod;
        var notice = save.ModMarks.FirstOrDefault(m => m.Known is null) is { } unknown
            ? $"This game was saved with a mod this version does not know ({unknown}): it plays without it."
            : mod is not null && !mod.Is(folderMod)
            ? $"This game was started with {mod.Name}, but the game folder's deep6.exe is not the mod's: the game keeps the mod's rules; its experience and skill tables and its items are the game folder's."
            : mod is null && folderMod is not null
            ? $"This game was started without {folderMod.Name}, which the game folder holds: the game keeps its rules, without the mod's; its experience and skill tables and its items are the game folder's."
            : null;
        return notice is null ? save : save with { RulesNotice = save.RulesNotice is { } before ? $"{before} {notice}" : notice };
    }
}
