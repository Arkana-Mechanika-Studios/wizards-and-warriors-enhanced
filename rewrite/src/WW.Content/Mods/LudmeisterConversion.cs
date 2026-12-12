using System.Security.Cryptography;

namespace WW.Content.Mods;

/// <summary>
/// Ludmeister's mod v1.1 (2012) converted into a mod pack from the player's own copy of it: its three data files and the two tables of its program compared,
/// record by record and field by field, with the player's game folder (the GOG build), and its program's four formula changes written as rule parameters.
/// The pack holds only the fields the mod changes. The mod's no-CD and graphics patches have no use here. Nothing of the mod is in this program: without the
/// player's copy there is no pack.
/// </summary>
// new: not in the original
public static class LudmeisterConversion
{
    /// <summary>SHA-256 of the mod's <c>deep6.exe</c> (v1.1, 2,304,147 bytes): the copy converted must be this file.</summary>
    public const string ProgramSha256 = "497525af39b222e162de0a0b626fc124995d5b7eea4d5d3fe11e0f567778b3a4";

    /// <summary>The pack's id, which 1.0's saves of the mod name ("ludmeister 1.1").</summary>
    public const string Id = "ludmeister";

    /// <summary>The pack's version: the mod's.</summary>
    public const string Version = "1.1";

    /// <summary>The pack's name.</summary>
    public const string Name = "Ludmeister mod v1.1";

    private const string ProgramFile = "deep6.exe";

    // the tables the mod changes: its three data files and two tables of its program (_expBase, _skilltable)
    private static readonly IReadOnlyList<(ModTable Table, string File)> Compared =
    [
        (ModTables.Items, "data/items.json"), (ModTables.Monsters, "data/monsters.json"), (ModTables.TreasureLists, "data/treasure-lists.json"),
        (ModTables.Experience, ModContent.RulesFile), (ModTables.ClassSkills, ModContent.RulesFile),
    ];

    /// <summary>
    /// The mod's formula changes as rule parameters (cdmod.md section 3: SpellLevelGain_'s halvings made two decrements, PCLevelUp_+0x437's skill picks,
    /// ChooseSkill_+0x656's Quick Learner bonus 15, RollForRandomEncounter_'s three settings one step more often).
    /// </summary>
    private static readonly IReadOnlyList<ModSetting> Formulas =
    [
        new(ModContent.RulesFile, "spellLevel", "skill-less-2"),
        new(ModContent.RulesFile, "skillPicks", "intelligence-and-level"),
        new(ModContent.RulesFile, "quickLearnerBonus", 15L),
        .. Timers("few", 6144, 240000, 10000), .. Timers("normal", 4096, 180000, 6000), .. Timers("many", 2048, 144000, 4000),
    ];

    private static IEnumerable<ModSetting> Timers(string setting, long walk, long calmMs, long rollMs) =>
        ModContent.EncounterTimerNames.Zip([walk, calmMs, rollMs], (name, value) => new ModSetting(ModContent.RulesFile, $"encounters/{setting}/{name}", value));

    /// <summary>Whether a program file (by its SHA-256) is the mod's program: its refusal then says how the mod is played now (<c>notice.exe.refusedLudmeister</c>).</summary>
    public static bool IsProgram(string sha256) => sha256 == ProgramSha256;

    /// <summary>
    /// The pack's values (<see cref="ModSetting"/>, by file) of the mod in <paramref name="mod"/> over the game in <paramref name="game"/> (each a file's bytes by
    /// name, null when missing); null with the problems when the mod's copy or the game folder is not what it is to be.
    /// </summary>
    public static IReadOnlyList<ModSetting>? Convert(Func<string, byte[]?> game, Func<string, byte[]?> mod, List<string> problems)
    {
        var modProgram = mod(ProgramFile);
        var gameProgram = game(ProgramFile);
        if (modProgram is null || System.Convert.ToHexStringLower(SHA256.HashData(modProgram)) != ProgramSha256)
        {
            problems.Add(modProgram is null ? $"the mod's folder holds no {ProgramFile}"
                : $"the mod's {ProgramFile} is not Ludmeister's mod v1.1's (its SHA-256 is to be {ProgramSha256})");
        }
        if (gameProgram is null || ExeTables.ExeImage.Refusal(gameProgram) is not null)
        {
            problems.Add(gameProgram is null ? $"the game folder holds no {ProgramFile}" : $"the game folder's {ProgramFile} is not the GOG build's");
        }
        foreach (var file in Compared.Select(c => c.Table.File).Distinct().Where(f => f != ProgramFile))
        {
            if (game(file) is null || mod(file) is null)
            {
                problems.Add($"{(game(file) is null ? "the game folder" : "the mod's folder")} holds no {file}");
            }
        }
        if (problems.Count > 0)
        {
            return null;
        }
        var image = ExeTables.ExeImage.Open(gameProgram!);
        var settings = new List<ModSetting>();
        foreach (var (table, file) in Compared)
        {
            var (before, after, start) = table.Place == TablePlace.DataFile
                ? (game(table.File)!, mod(table.File)!, table.Stride)
                : (gameProgram!, modProgram!, image.FileOffset(table.Address, table.RecordOffset(table.First + table.Count - 1) + table.Fields.Max(f => f.Offset + f.Size)));
            if (table.Place == TablePlace.DataFile && before.Length != after.Length)
            {
                problems.Add($"the mod's {table.File} is {after.Length} bytes, the game's {before.Length}: a mod of this game changes records, it adds none");
                return null;
            }
            settings.AddRange(Differences(table, file, before, after, start));
        }
        settings.AddRange(Formulas);
        return settings;
    }

    // every field of every record of the table whose value differs, as a setting of the file
    private static List<ModSetting> Differences(ModTable table, string file, byte[] before, byte[] after, int start)
    {
        var settings = new List<ModSetting>();
        for (var record = table.First; record < table.First + table.Count; record++)
        {
            var at = start + table.RecordOffset(record);
            foreach (var field in table.Fields)
            {
                var (was, now) = (field.Read(before.AsSpan(at)), field.Read(after.AsSpan(at)));
                if (!was.Equals(now))
                {
                    settings.Add(new ModSetting(file, $"{table.Name}/{record}/{field.Name}", now));
                }
            }
        }
        return settings;
    }
}
