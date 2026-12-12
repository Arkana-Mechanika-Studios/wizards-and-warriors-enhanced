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
/// table makes; <c>WW_WRITE_RULES_LISTS=1</c> writes them. The public bug register (BUGS.md, shipped and published) is made from the same table: every switch and
/// row but a mod's, grouped by its verdict in a player's words.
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
                     (Path.Combine("packaging", "docs", "BUGS.md"), BugRegister(uses), false),
                     (Path.Combine("public", "docs", "BUGS.md"), BugRegister(uses), true),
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
        RuleKind.Mod => "a mod's slip (Fixed)",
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
            .Append("A data-protecting switch is on in Classic and Fixed; a gameplay or text switch is on in Fixed only; a mod's switch guards a slip of a mod's\n")
            .Append("own formula: on in Fixed only, it changes something only while the game plays that formula.\n")
            .Append("\"To do\": no code asks the switch yet.\n\n")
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
            var group = n.Group switch
            {
                NoteGroup.FixedInBoth => "fixed in both", NoteGroup.Design => "the design", NoteGroup.Mod => "a mod's", NoteGroup.NotReproduced => "not reproduced",
                NoteGroup.HostOnly => "host-only", _ => "open",
            };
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
        b.Append("\n## Mod guards\n\n")
            .Append("A mod (such as Ludmeister's mod v1.1, converted from your copy: [SETTINGS.md](SETTINGS.md)) may choose formulas from a fixed list. Classic plays\n")
            .Append("a mod's formula exactly as the mod has it, slips included; Fixed guards these slips. They change nothing in a game without such a mod.\n\n");
        Switches(RuleSwitches.All.Where(s => s.Kind == RuleKind.Mod), "Classic", "Fixed");
        Notes(NoteGroup.Mod);
        return b.ToString();
    }

    // the public bug register: every report checked, by its verdict (the Fixed rules, both rule sets, the design, not reproduced, the original's host), each
    // with the id FIXED.md gives it where FIXED.md lists it; no mod's rows (they are no bugs)
    private static string BugRegister(Dictionary<string, List<string>> uses)
    {
        var b = new StringBuilder();
        string Planned(bool done) => done ? "" : " *(planned: not in this version yet)*";
        IEnumerable<RuleNote> Notes(NoteGroup group) => RuleSwitches.Notes.Where(n => n.Group == group);
        var fixedOnly = RuleSwitches.All.Where(s => s.Kind is RuleKind.Gameplay or RuleKind.Text).ToList();
        var both = RuleSwitches.All.Where(s => s.Kind == RuleKind.DataProtecting).ToList();
        var (inBoth, design, notReproduced, hostOnly, open) = (both.Count + Notes(NoteGroup.FixedInBoth).Count(), Notes(NoteGroup.Design).Count(),
            Notes(NoteGroup.NotReproduced).Count(), Notes(NoteGroup.HostOnly).Count(), Notes(NoteGroup.Open).Count());
        b.Append("# The bug register\n\n")
            .Append("Every bug of Wizards & Warriors players have reported that we know of (in forums, FAQs, the original's patch notes and players' lists), and the\n")
            .Append("ones we found ourselves that a player can notice, each checked against the original game, with what this program does about it. It is made\n")
            .Append("from the program's own table of the rules, as [FIXED.md](FIXED.md) is; the id after an entry is the one FIXED.md gives it: name it when you\n")
            .Append("report a problem with a fix. Found one that is not here, or met one marked not reproduced? [REPORTING.md](REPORTING.md) says how to send a\n")
            .Append("save or a short video. What else differs from the original is in [KNOWN-DIFFERENCES.md](KNOWN-DIFFERENCES.md).\n\n")
            .Append($"{fixedOnly.Count + inBoth + design + notReproduced + hostOnly + open} entries: {fixedOnly.Count} fixed by the Fixed rules, {inBoth} fixed in both ")
            .Append($"rule sets, {design} the game's design, {notReproduced} not reproduced, {hostOnly} about the original program, not the game")
            .Append(open > 0 ? $", {open} not decided yet.\n\n" : ".\n\n")
            .Append("## Fixed by the Fixed rules\n\n")
            .Append("New games play the Fixed rules by default; the Classic rules keep the original's behaviour ([FIXED.md](FIXED.md) says how to choose).\n\n");
        foreach (var s in fixedOnly)
        {
            b.Append($"- **{s.Title}** ({s.Id}){Planned(uses[s.Id].Count > 0)}: {s.Fixed}.\n");
        }
        b.Append("\n## Fixed in both rule sets\n\n")
            .Append("These protect your saved games, keep the game running or were fixed by the original's own patch; Classic has them too.\n\n");
        foreach (var s in both)
        {
            b.Append($"- **{s.Title}** ({s.Id}){Planned(uses[s.Id].Count > 0)}: {s.Fixed}.\n");
        }
        foreach (var n in Notes(NoteGroup.FixedInBoth))
        {
            b.Append($"- **{n.Title}** ({n.Ids}){Planned(n.Done)}: {n.Text}.\n");
        }
        b.Append("\n## The game's design, kept in both rule sets\n\n")
            .Append("Reported as bugs, these are how the game is made, and stay.\n\n");
        foreach (var n in Notes(NoteGroup.Design))
        {
            b.Append($"- **{n.Title}** ({n.Ids}): {n.Text}.\n");
        }
        if (open > 0)
        {
            b.Append("\n## Not decided yet\n\n");
            foreach (var n in Notes(NoteGroup.Open))
            {
                b.Append($"- **{n.Title}** ({n.Ids}): {n.Text}.\n");
            }
        }
        b.Append("\n## Not reproduced\n\n")
            .Append("We tried these in the original game and in this program and could not make them happen. If you meet one, please send a save made just\n")
            .Append("before it or a short video ([REPORTING.md](REPORTING.md) also shows how to mark the spot in the game).\n\n");
        foreach (var n in Notes(NoteGroup.NotReproduced))
        {
            b.Append($"- **{n.Title}**: {n.Text}.\n");
        }
        b.Append("\n## The original program, not the game\n\n")
            .Append("These came from the original program's own screen, renderer, mouse or set-up on today's machines. This program has its own, so they\n")
            .Append("do not happen here.\n\n");
        foreach (var n in Notes(NoteGroup.HostOnly))
        {
            b.Append($"- **{n.Title}**: {n.Text}.\n");
        }
        return b.ToString();
    }
}
