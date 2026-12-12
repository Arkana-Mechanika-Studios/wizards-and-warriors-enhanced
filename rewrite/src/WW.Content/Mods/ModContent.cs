using System.Globalization;
using WW.Core.RuleSets;

namespace WW.Content.Mods;

/// <summary>One value a mod's file sets: the file, the value's path in it (its keys joined by '/') and the value (a whole number or a string).</summary>
/// <param name="File">The pack's file ("data/items.json", "rules.json").</param>
/// <param name="Path">The keys from the file's top ("items/163/price", "skillPicks", "encounters/few/walk").</param>
/// <param name="Value">A whole number (<see cref="long"/>) or a string; anything else is refused.</param>
// new: not in the original; a mod's files as values, read by the host from their JSON
public sealed record ModSetting(string File, string Path, object Value);

/// <summary>One field of one record a mod changes, and its new value.</summary>
/// <param name="Table">The table.</param>
/// <param name="Record">The record's number.</param>
/// <param name="Field">The field.</param>
/// <param name="Value">The value (<see cref="ModField.Check"/> accepts it).</param>
// new: not in the original
public sealed record FieldChange(ModTable Table, int Record, ModField Field, object Value)
{
    /// <summary>The change's key, which two mods may not both set: "items/163/name".</summary>
    public string Key => $"{Table.Name}/{Record.ToString(CultureInfo.InvariantCulture)}/{Field.Name}";
}

/// <summary>
/// A mod's content: its rule parameters and its data changes by record and field, compiled from its files' values (<see cref="Compile"/>), with the keys it
/// sets (what a clash between two mods is found by). The game's files are changed as they are read (<see cref="Apply"/>).
/// </summary>
/// <param name="Rules">The rule parameters it sets.</param>
/// <param name="Changes">Its data changes, each field once.</param>
/// <param name="Keys">Every key it sets: the changes' and the rule parameters' ("skillPicks", "encounters/few").</param>
// new: not in the original
public sealed record ModContent(ModRules Rules, IReadOnlyList<FieldChange> Changes, IReadOnlyList<string> Keys)
{
    /// <summary>The rules file of a mod.</summary>
    public const string RulesFile = "rules.json";

    /// <summary>The words of the formula choices in <c>rules.json</c>.</summary>
    public static IReadOnlyDictionary<string, SpellLevelRule> SpellLevels { get; } = new Dictionary<string, SpellLevelRule>
    {
        ["half-skill"] = SpellLevelRule.HalfSkill, ["skill-less-2"] = SpellLevelRule.SkillLessTwo,
    };

    /// <summary>The words of the skill picks' formulas in <c>rules.json</c>.</summary>
    public static IReadOnlyDictionary<string, SkillPicksRule> SkillPickRules { get; } = new Dictionary<string, SkillPicksRule>
    {
        ["level-or-intelligence"] = SkillPicksRule.LevelOrIntelligence, ["intelligence-and-level"] = SkillPicksRule.IntelligenceAndLevel,
    };

    /// <summary>The names of the random monsters' settings, in the settings' order (few 0, normal 1, many 2).</summary>
    public static IReadOnlyList<string> EncounterSettings { get; } = ["few", "normal", "many"];

    /// <summary>The names of a setting's three timers.</summary>
    public static IReadOnlyList<string> EncounterTimerNames { get; } = ["walk", "calmMs", "rollMs"];

    private const int MostQuickLearnerBonus = 1000;

    /// <summary>No content.</summary>
    public static ModContent None { get; } = new(ModRules.None, [], []);

    /// <summary>
    /// The mod's pictures and models by key (<see cref="ModAssets"/>: <c>textures/itemicon/i_2hand.png</c>, <c>models/monster/viper.mdl</c>), each read when it
    /// is asked for; none for a mod without. Two mods that bring one asset clash unless its bytes are the same.
    /// </summary>
    public IReadOnlyDictionary<string, Func<byte[]>> Assets { get; init; } = new Dictionary<string, Func<byte[]>>();

    /// <summary>
    /// The content of a mod's files' values; each problem (an unknown table, record, field or parameter, a value out of range, a key set twice) is added to
    /// <paramref name="problems"/>, and a mod with any is not to be used.
    /// </summary>
    public static ModContent Compile(IEnumerable<ModSetting> settings, List<string> problems)
    {
        var rules = ModRules.None;
        var changes = new List<FieldChange>();
        var timers = new Dictionary<string, long>();
        var where = new Dictionary<string, string>();
        foreach (var setting in settings)
        {
            var path = setting.Path.Split('/');
            var inRules = string.Equals(setting.File, RulesFile, StringComparison.OrdinalIgnoreCase);
            string? problem;
            if (ModTables.Find(path[0]) is { } table)
            {
                FieldChange? change = null;
                problem = table.InRules != inRules ? $"the table {table.Name} belongs in {(table.InRules ? RulesFile : "a file under data/")}"
                    : Change(table, path, setting.Value, out change);
                if (change is not null)
                {
                    changes.Add(change);
                }
            }
            else if (!inRules)
            {
                problem = $"there is no table {path[0]} (the tables: {string.Join(", ", ModTables.All.Where(t => !t.InRules).Select(t => t.Name))})";
            }
            else if (path[0] == "encounters")
            {
                problem = path.Length == 3 && EncounterSettings.Contains(path[1]) && EncounterTimerNames.Contains(path[2])
                    ? setting.Value is long n and > 0 and <= int.MaxValue ? null : "is to be a whole number from 1 up"
                    : $"is not a timer (encounters/{{{string.Join("|", EncounterSettings)}}}/{{{string.Join("|", EncounterTimerNames)}}})";
                if (problem is null)
                {
                    timers[setting.Path] = (long)setting.Value;
                }
            }
            else
            {
                problem = Parameter(path, setting.Value, ref rules);
            }
            if (problem is not null)
            {
                problems.Add($"{setting.File}: {setting.Path} {problem}");
            }
            else if (!where.TryAdd(setting.Path, setting.File))
            {
                problems.Add($"{setting.File}: {setting.Path} is set twice (also in {where[setting.Path]})");
            }
        }
        rules = rules with { Encounters = Encounters(timers, problems) };
        var keys = changes.Select(c => c.Key).Concat(Set(rules)).Distinct().ToList();
        return new ModContent(rules, changes, keys);
    }

    // a table's change: the path is table/record/field, the record one of the table's, the field one of its fields and the value one it holds
    private static string? Change(ModTable table, string[] path, object value, out FieldChange? change)
    {
        change = null;
        if (path.Length != 3)
        {
            return $"is not a field of a record ({table.Name}/<record>/<field>)";
        }
        if (!int.TryParse(path[1], NumberStyles.None, CultureInfo.InvariantCulture, out var record) || record < table.First || record >= table.First + table.Count)
        {
            return $"names no record of {table.Name} (they are {table.First} to {table.First + table.Count - 1}; a mod changes records, it adds none)";
        }
        if (table.Field(path[2]) is not { } field)
        {
            return $"names no field of {table.Name}";
        }
        if (field.Check(value) is { } problem)
        {
            return problem;
        }
        change = new FieldChange(table, record, field, value);
        return null;
    }

    // a formula choice or a number of rules.json, set on rules; why not, or null
    private static string? Parameter(string[] path, object value, ref ModRules rules)
    {
        switch (path.Length == 1 ? path[0] : "")
        {
            case "spellLevel":
                if (value is string a && SpellLevels.TryGetValue(a, out var spellLevel))
                {
                    rules = rules with { SpellLevel = spellLevel };
                    return null;
                }
                return $"is to be one of {string.Join(", ", SpellLevels.Keys.Select(k => $"\"{k}\""))}";
            case "skillPicks":
                if (value is string b && SkillPickRules.TryGetValue(b, out var picks))
                {
                    rules = rules with { SkillPicks = picks };
                    return null;
                }
                return $"is to be one of {string.Join(", ", SkillPickRules.Keys.Select(k => $"\"{k}\""))}";
            case "quickLearnerBonus":
                if (value is long bonus and >= 0 and <= MostQuickLearnerBonus)
                {
                    rules = rules with { QuickLearnerBonus = (int)bonus };
                    return null;
                }
                return $"is to be a whole number from 0 to {MostQuickLearnerBonus}";
            default:
                return "is not a rule parameter (spellLevel, skillPicks, quickLearnerBonus, encounters, and the tables experience and classSkills)";
        }
    }

    // the encounters' timers of each setting a mod sets: all three of a setting, or none
    private static EncounterTimers?[] Encounters(Dictionary<string, long> timers, List<string> problems)
    {
        var settings = new EncounterTimers?[ModRules.EncounterSettings];
        for (var s = 0; s < settings.Length; s++)
        {
            var values = EncounterTimerNames.Select(t => timers.GetValueOrDefault($"encounters/{EncounterSettings[s]}/{t}")).ToArray();
            if (values.All(v => v > 0))
            {
                settings[s] = new EncounterTimers((int)values[0], (int)values[1], (int)values[2]);
            }
            else if (values.Any(v => v > 0))
            {
                problems.Add($"{RulesFile}: encounters/{EncounterSettings[s]} sets some of its timers, not all three ({string.Join(", ", EncounterTimerNames)})");
            }
        }
        return settings;
    }

    // the keys of the rule parameters set
    private static List<string> Set(ModRules rules)
    {
        var keys = new List<string>();
        if (rules.SpellLevel is not null)
        {
            keys.Add("spellLevel");
        }
        if (rules.SkillPicks is not null)
        {
            keys.Add("skillPicks");
        }
        if (rules.QuickLearnerBonus is not null)
        {
            keys.Add("quickLearnerBonus");
        }
        keys.AddRange(Enumerable.Range(0, ModRules.EncounterSettings).Where(s => rules.Encounters[s] is not null).Select(s => $"encounters/{EncounterSettings[s]}"));
        return keys;
    }

    /// <summary>The value the mod sets at a key: a field's (a whole number or a text), or a rule parameter's; null when it sets none there.</summary>
    public object? ValueOf(string key) => key switch
    {
        "spellLevel" => Rules.SpellLevel,
        "skillPicks" => Rules.SkillPicks,
        "quickLearnerBonus" => Rules.QuickLearnerBonus,
        _ when key.StartsWith("encounters/", StringComparison.Ordinal) => Rules.Encounters[EncounterSettings.ToList().IndexOf(key["encounters/".Length..])],
        _ => Changes.FirstOrDefault(c => c.Key == key)?.Value,
    };

    /// <summary>
    /// The clashes of mods played together: each key two of them set to different values, as a sentence naming both mods and the field ("Ludmeister mod v1.1
    /// and Other both change items 163 name"); none: they combine. Two mods that set a key to the same value combine (<see cref="Overlaps"/>).
    /// </summary>
    public static IReadOnlyList<string> Clashes(IReadOnlyList<(string Name, ModContent Content)> mods) => Pairs(mods, same: false, "both change");

    /// <summary>The keys two mods both set to the same value, as a sentence for each pair ("A and B both set items 163 name to the same value"): they combine.</summary>
    public static IReadOnlyList<string> Overlaps(IReadOnlyList<(string Name, ModContent Content)> mods) => Pairs(mods, same: true, "both set");

    // each pair of mods with the keys both set, to different values (same: false) or to the same (same: true), as a sentence
    private static List<string> Pairs(IReadOnlyList<(string Name, ModContent Content)> mods, bool same, string verb)
    {
        var sentences = new List<string>();
        for (var a = 0; a < mods.Count; a++)
        {
            for (var b = a + 1; b < mods.Count; b++)
            {
                var (first, second) = (mods[a].Content, mods[b].Content);
                var both = first.Keys.Intersect(second.Keys).Where(k => Equals(first.ValueOf(k), second.ValueOf(k)) == same)
                    .Concat(first.Assets.Keys.Intersect(second.Assets.Keys).Order(StringComparer.Ordinal)
                        .Where(k => first.Assets[k]().AsSpan().SequenceEqual(second.Assets[k]()) == same)).ToList();
                if (both.Count > 0)
                {
                    sentences.Add($"{mods[a].Name} and {mods[b].Name} {verb} {Listed(both)}{(same ? " to the same value" : "")}");
                }
            }
        }
        return sentences;
    }

    // keys as the player reads them, the first few: "items 163 name, items 164 name and 3 more"; a picture or a model as its file in the pack
    private static string Listed(IReadOnlyList<string> keys)
    {
        const int Shown = 5;
        var named = string.Join(", ", keys.Take(Shown).Select(k => ModAssets.IsAsset(k) ? k : k.Replace('/', ' ')));
        return keys.Count > Shown ? $"{named} and {keys.Count - Shown} more" : named;
    }

    /// <summary>
    /// The game file <paramref name="file"/>'s bytes with the changes of <paramref name="mods"/> (by name) laid in: a copy, or the bytes themselves when no mod
    /// changes the file.
    /// </summary>
    /// <exception cref="ContentFormatException">A data file holds fewer records than a change names, or a program's table lies outside its data.</exception>
    public static byte[] Apply(string file, byte[] bytes, IReadOnlyList<(string Name, ModContent Content)> mods)
    {
        var changes = mods.SelectMany(m => m.Content.Changes.Where(c => string.Equals(c.Table.File, file, StringComparison.OrdinalIgnoreCase)).Select(c => (m.Name, c))).ToList();
        if (changes.Count == 0)
        {
            return bytes;
        }
        var copy = (byte[])bytes.Clone();
        var image = changes.Any(c => c.c.Table.Place == TablePlace.Program) ? ExeTables.ExeImage.Open(bytes) : null;
        foreach (var (name, change) in changes)
        {
            var table = change.Table;
            int at;
            if (table.Place == TablePlace.DataFile)
            {
                var count = bytes.Length >= 4 ? BitConverter.ToInt32(bytes, 0) : 0;
                if (change.Record > count || (long)(count + 1) * table.Stride != bytes.Length)
                {
                    throw new ContentFormatException($"{name} changes {table.Name} record {change.Record}, but {file} holds {count} records of {table.Stride} bytes");
                }
                at = table.Stride + table.RecordOffset(change.Record);
            }
            else
            {
                at = image!.FileOffset(table.AddressOf(change.Record), table.Fields.Max(f => f.Offset + f.Size));
            }
            change.Field.Write(copy.AsSpan(at), change.Value);
        }
        return copy;
    }
}
