using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using WW.Core.RuleSets;
using Xunit;

namespace WW.Architecture.Tests;

/// <summary>
/// The two lists made from the rules register (<see cref="RuleSwitches"/>), never edited by hand: the register for the project (
/// every switch with its id, title, kind, what Fixed changes and where the code asks it) and the public list shipped with the program
/// (rewrite/packaging/the project's design notes: what Fixed changes, what is fixed in both modes, what is the design and why). The test fails when a list is not what the
/// table makes; <c>WW_WRITE_RULES_LISTS=1</c> writes them.
/// </summary>
// new: the generator of the rules lists
public sealed partial class RulesRegisterTests
{
    private const string WriteVariable = "WW_WRITE_RULES_LISTS";

    [GeneratedRegex(@"\bRuleSwitches\.(?<name>[A-Z]\w+)\b")]
    private static partial Regex SwitchUse();

    [Fact]
    public void TheRegisterAndThePublicListAreWhatTheTableMakes()
    {
        var uses = Uses();
        var stale = new List<string>();
        // the paths are built from their parts: the public export rewrites a written-out path of the private docs
        foreach (var (relative, text, privateCheckoutOnly) in new[]
                 {
                     (Path.Combine("docs", "rules-register.md"), Register(uses), true),
                     (Path.Combine("packaging", "docs", "FIXED.md"), PublicList(uses), false),
                     (Path.Combine("public", "docs", "FIXED.md"), PublicList(uses), true),    // the public repository's docs/ (PublicDocsTests there)
                 })
        {
            if (RepoPaths.IsPublicTree && privateCheckoutOnly)
            {
                continue;                                                   // the public tree has no rewrite/docs, and its docs/ is at the top
            }
            var path = Path.Combine(RepoPaths.RewriteRoot, relative);
            if (Environment.GetEnvironmentVariable(WriteVariable) == "1")
            {
                File.WriteAllText(path, text);
            }
            else if (!File.Exists(path) || File.ReadAllText(path).ReplaceLineEndings("\n") != text)
            {
                stale.Add(relative);
            }
        }
        Assert.True(stale.Count == 0, $"not what RuleSwitches makes (run the test with {WriteVariable}=1): " + string.Join(", ", stale));
    }

    [Fact]
    public void EveryUsedSwitchIsInTheTable()
    {
        var names = Fields().Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        var unknown = Sources().SelectMany(s => SwitchUse().Matches(s.Text).Select(m => m.Groups["name"].Value))
            .Where(n => n is not ("All" or "Notes" or "IndexOf" or "Find") && !names.Contains(n)).Distinct().ToList();
        Assert.Empty(unknown);
        Assert.Equal(RuleSwitches.All.Count, Fields().Count);
    }

    // the switch fields, by name
    private static List<FieldInfo> Fields() =>
        [.. typeof(RuleSwitches).GetFields(BindingFlags.Public | BindingFlags.Static).Where(f => f.FieldType == typeof(RuleSwitch))];

    // the files of the product code that ask each switch (the register's own left out), by id: files, not lines, so an edit elsewhere in them
    // leaves the lists as they are
    private static Dictionary<string, List<string>> Uses()
    {
        var byName = Fields().ToDictionary(f => f.Name, f => ((RuleSwitch)f.GetValue(null)!).Id, StringComparer.Ordinal);
        var uses = RuleSwitches.All.ToDictionary(s => s.Id, _ => new List<string>(), StringComparer.Ordinal);
        foreach (var (file, text) in Sources())
        {
            foreach (Match m in SwitchUse().Matches(text))
            {
                if (byName.TryGetValue(m.Groups["name"].Value, out var id) && !uses[id].Contains(file))
                {
                    uses[id].Add(file);
                }
            }
        }
        return uses;
    }

    private static IEnumerable<(string File, string Text)> Sources() =>
        RepoPaths.ProductSources()
            .Select(f => (File: Path.GetRelativePath(RepoPaths.RewriteRoot, f).Replace('\\', '/'), Text: File.ReadAllText(f).ReplaceLineEndings("\n")))
            .Where(s => !s.File.EndsWith("RuleSets/RuleSwitches.cs", StringComparison.Ordinal))
            .OrderBy(s => s.File, StringComparer.Ordinal);

    private static string KindName(RuleKind kind) => kind switch
    {
        RuleKind.DataProtecting => "data-protecting (Classic and Fixed)",
        RuleKind.Gameplay => "gameplay (Fixed)",
        RuleKind.Mod => "a mod's (with the mod, Classic and Fixed)",
        _ => "text and display (Fixed)",
    };

    // a table cell: no line break, no bar
    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);

    private static string Register(Dictionary<string, List<string>> uses)
    {
        var b = new StringBuilder();
        b.Append("# The rules register\n\n")
            .Append("Generated from `rewrite/src/WW.Core/RuleSets/RuleSwitches.cs` by `RulesRegisterTests` (WW.Architecture.Tests): do not edit; change the table and\n")
            .Append($"run the test with `{WriteVariable}=1`. What the switches are and how a game keeps them: [classic-fixed.md](classic-fixed.md).\n\n")
            .Append("A data-protecting switch is on in Classic and Fixed; a gameplay or text switch is on in Fixed only; a mod's switch is on while the game plays\n")
            .Append("that mod (Ludmeister's mod v1.1: the game folder's deep6.exe is the mod's), with Classic or Fixed. \"To do\": no code asks the switch yet.\n\n")
            .Append($"{RuleSwitches.All.Count} switches: {RuleSwitches.All.Count(s => uses[s.Id].Count > 0)} in the code, {RuleSwitches.All.Count(s => uses[s.Id].Count == 0)} to do.\n\n")
            .Append("| Id | Title | Kind | Classic (the original) | Fixed | Decided | Code |\n")
            .Append("|---|---|---|---|---|---|---|\n");
        foreach (var s in RuleSwitches.All)
        {
            var code = uses[s.Id].Count == 0 ? "to do" : string.Join("<br>", uses[s.Id].Select(u => $"`{u}`"));
            b.Append($"| {s.Id} | {Cell(s.Title)} | {KindName(s.Kind)} | {Cell(s.Classic)} | {Cell(s.Fixed)} | {Cell(s.Decided)} | {code} |\n");
        }
        b.Append("\n## Rows without a switch\n\n")
            .Append("| Ids | Title | Where it stands | What the program does, and why | Done |\n")
            .Append("|---|---|---|---|---|\n");
        foreach (var n in RuleSwitches.Notes)
        {
            var group = n.Group switch { NoteGroup.FixedInBoth => "fixed in both", NoteGroup.Design => "the design", NoteGroup.Mod => "a mod's", _ => "open" };
            b.Append($"| {n.Ids} | {Cell(n.Title)} | {group} | {Cell(n.Text)} | {(n.Done ? "yes" : "to do")} |\n");
        }
        return b.ToString();
    }

    private static string PublicList(Dictionary<string, List<string>> uses)
    {
        var b = new StringBuilder();
        string Planned(bool done) => done ? "" : " *(planned: not in this version yet)*";
        void Switches(IEnumerable<RuleSwitch> switches, string before = "The original", string after = "Now")
        {
            foreach (var s in switches)
            {
                b.Append($"- **{s.Title}** ({s.Id}){Planned(uses[s.Id].Count > 0)}\n")
                    .Append($"  - {before}: {s.Classic}.\n")
                    .Append($"  - {after}: {s.Fixed}.\n");
            }
        }
        void Notes(NoteGroup group)
        {
            foreach (var n in RuleSwitches.Notes.Where(n => n.Group == group))
            {
                b.Append($"- **{n.Title}** ({n.Ids}){Planned(n.Done)}: {n.Text}.\n");
            }
        }
        b.Append("# The Fixed rules\n\n")
            .Append("New games play with the **Fixed** rules by default: the original game with its gameplay bugs fixed. **Classic** keeps the original's\n")
            .Append("rules, bugs included. Both fix the bugs that damage saved games or stop the game.\n\n")
            .Append("Choose the rules of new games with \"Rules for new games\" on the launcher's Files page or the game's settings' Gameplay page, or in the\n")
            .Append("settings file (`rules`: `\"fixed\"` or\n")
            .Append("`\"classic\"`; [SETTINGS.md](SETTINGS.md)). A saved game keeps the rules it was started with; a game saved by the original or by an\n")
            .Append("earlier version plays Classic. \"Rules for this game\" on the same page switches the game being played: a copy is kept first. Saved games stay\n")
            .Append("in the original's format either way.\n\n")
            .Append("This list is made from the program's own table of the rules; each entry gives its id: name it when you report a problem with a fix.\n\n")
            .Append("## What Fixed changes\n\n");
        Switches(RuleSwitches.All.Where(s => s.Kind == RuleKind.Gameplay));
        b.Append("\n### Text and display\n\n");
        Switches(RuleSwitches.All.Where(s => s.Kind == RuleKind.Text));
        b.Append("\n## Fixed in both modes\n\n")
            .Append("These protect your saved games or keep the game running; Classic has them too.\n\n");
        Switches(RuleSwitches.All.Where(s => s.Kind == RuleKind.DataProtecting));
        Notes(NoteGroup.FixedInBoth);
        b.Append("\n## The design, kept in both modes\n\n")
            .Append("Reported as bugs, these are how the game is made, and stay.\n\n");
        Notes(NoteGroup.Design);
        if (RuleSwitches.Notes.Any(n => n.Group == NoteGroup.Open))   // none left at 1.0: the heading goes with them
        {
            b.Append("\n## Not decided yet\n\n");
            Notes(NoteGroup.Open);
        }
        b.Append("\n## Ludmeister's mod\n\n")
            .Append("When the game folder holds Ludmeister's mod v1.1 (its deep6.exe, D6ITEM.dat, D6MONS.DAT and D6TRLIST.DAT, as the mod's readme says), new games\n")
            .Append("play the mod: its items, monsters, treasure, experience and skill tables come from its files, and the formulas its program changes are\n")
            .Append("these rules, with Classic or Fixed alike. A saved game keeps whether it was started with the mod ([SETTINGS.md](SETTINGS.md)).\n\n");
        Switches(RuleSwitches.All.Where(s => s.Kind == RuleKind.Mod), "Without the mod", "With the mod");
        Notes(NoteGroup.Mod);
        return b.ToString();
    }
}
