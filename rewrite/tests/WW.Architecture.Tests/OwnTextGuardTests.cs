using System.Text;
using System.Text.RegularExpressions;
using WW.Runner.Menus;

namespace WW.Architecture.Tests;

/// <summary>
/// The guard against new hard-coded player-visible English (Darklands Restoration's guard tests): in the
/// sources that draw our own words (the launcher, the settings and menus, the load notices, the host's menus), a string literal that reads as English words
/// is either the English of a key of <see cref="MenuTexts"/> (so a translation reaches it by its key), or a line for the log, a fault or a check (the
/// console, a report, an exception), or one of the few kept in <c>own-texts-allowed.txt</c> with why. A new sentence drawn for the player fails here until
/// it gets a key.
/// </summary>
// new: no original counterpart; Darklands Restoration's VisibleTextReportTests, made a failing guard
public sealed partial class OwnTextGuardTests
{
    // the sources that draw our own words (from rewrite/src); since 1.2.0 (v18a) also the multiplayer (the network's side, a player's window, the
    // session's seats, rooms and drops in the walk) and the movies with their subtitles
    private static readonly string[] Scanned =
    [
        "WW.Launcher", "WW.Runner/Menus", "WW.Runner/Mods", "WW.Core/Items/PouchLines.cs", "WW.Host.Common/MenuHost*.cs", "WW.Host.Common/LauncherHost.cs",
        "WW.Net", "WW.Host.Common/Net*.cs", "WW.Runner/Walk/WalkGame.Away.cs", "WW.Runner/Walk/WalkGame.Seats.cs", "WW.Runner/Walk/WalkGame.Room.cs",
        "WW.Runner/Walk/WalkGame.Towns.cs", "WW.Runner/Walk/WalkSeat.cs", "WW.Core/Composition/WalkWorld.Players.cs", "WW.Core/Composition/WalkWorld.Entering.cs",
        "WW.Host.Common/MovieRun.cs", "WW.Runner/Movies", "WW.Host.Common/Ui/MoviePainter.cs", "WW.Host.Common/Ui/Text/SubtitleLayout.cs",
    ];

    // a line whose literals go to the log, a fault or a check, not to the player's screen
    [GeneratedRegex(@"Console\.|[Rr]eport(\?\.Invoke)?\(|\bproblems\b|missing\.Add\(|throw |Exception\(|Fault|\.Note\(|nameof\(|texts\.Add\(\(")]
    private static partial Regex ForTheLog();

    // a string literal: plain, verbatim or interpolated (an interpolation's holes kept as written)
    [GeneratedRegex("""\$?@"(?<t>(?:[^"]|"")*)"|\$?"(?<t>(?:[^"\\\n]|\\.)*)"(?!")""")]
    private static partial Regex Literal();

    // words a player reads: two words of letters in a row, or one capitalised word alone
    [GeneratedRegex(@"[A-Za-z]{2,}[ ,'’]+[A-Za-z]{2,}|^[A-Z][a-z]{2,}[.!?]?$")]
    private static partial Regex Words();

    // not words: a path, a file's or an art's name, a flag, an id (kebab-case or dotted)
    [GeneratedRegex(@"[/\\]|^--|^[\w.-]+\.(ttf|png|json|txt|exe|log|zip|ftl)$|^[a-z0-9]+([-.][a-z0-9]+)+$")]
    private static partial Regex NotWords();

    // an interpolation's holes and the table's arguments, which are not words
    [GeneratedRegex(@"\{[^{}]*\}")]
    private static partial Regex Hole();

    /// <summary>No source that draws our words holds English words that are no key's English, no log line and not allowed by name.</summary>
    [Fact]
    public void NoNewHardCodedPlayerVisibleText()
    {
        var english = MenuTexts.EnglishTable.Values.ToHashSet(StringComparer.Ordinal);
        var allowed = Allowed();
        var found = new List<string>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in Files())
        {
            var relative = Path.GetRelativePath(Path.Combine(RepoPaths.RewriteRoot, "src"), file).Replace('\\', '/');
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var code = Code(lines[i]);
                if (code.TrimStart().StartsWith('[') || ForTheLog().IsMatch(code))
                {
                    continue;
                }
                foreach (Match m in Literal().Matches(code))
                {
                    var text = m.Groups["t"].Value;
                    if (!Words().IsMatch(Hole().Replace(text, "")) || NotWords().IsMatch(text) || Keyed(english, Unescaped(text)))
                    {
                        continue;
                    }
                    var entry = $"{relative} | {text}";
                    var whole = $"{relative} | *";
                    if (allowed.Contains(entry) || allowed.Contains(whole))
                    {
                        used.Add(allowed.Contains(entry) ? entry : whole);
                        continue;
                    }
                    found.Add($"{relative}:{i + 1}: \"{text}\"");
                }
            }
        }
        Assert.True(found.Count == 0, "English drawn for the player without a key (give it one in MenuTexts' table, or say why in own-texts-allowed.txt):\n"
            + string.Join("\n", found));
        Assert.True(used.SetEquals(allowed), "own-texts-allowed.txt names texts no longer there:\n" + string.Join("\n", allowed.Except(used)));
    }

    /// <summary>The guard sees a new sentence: a literal that reads as words is found, a key's English and a log line are not.</summary>
    [Fact]
    public void TheGuardSeesANewSentence()
    {
        // the multiplayer's and the movies' sources are scanned (v18a: what 1.2.0 added draws only keyed words)
        Assert.Contains("WW.Net", Scanned);
        Assert.Contains("WW.Host.Common/Net*.cs", Scanned);
        Assert.Contains("WW.Host.Common/Ui/Text/SubtitleLayout.cs", Scanned);
        Assert.Matches(Words(), "Press any key to go on");
        Assert.Matches(Words(), "Continue");
        Assert.DoesNotMatch(Words(), "settings.row.windowSize.name");
        Assert.DoesNotMatch(Words(), Hole().Replace("{0} ms", ""));
        Assert.Matches(ForTheLog(), """Console.WriteLine("the game is saved");""");
        Assert.Equal("Say(\"Hello there\");", Code("""Say("Hello there"); // a greeting""").TrimEnd());
        Assert.Equal("var url = \"http://x\";", Code("""var url = "http://x"; """).TrimEnd());
    }

    // a key's English, or a long piece of one (an English written in parts joined with +; a short word may be in a key's English and still be another text)
    private static bool Keyed(HashSet<string> english, string text) =>
        english.Contains(text) || (text.Length >= PieceLength && english.Any(e => e.Contains(text, StringComparison.Ordinal)));

    // the shortest literal taken as a piece of a key's English
    private const int PieceLength = 20;

    // a literal's text as the program holds it (the escapes a table's English uses: a quote, a backslash)
    private static string Unescaped(string text) => text.Replace("\\\"", "\"", StringComparison.Ordinal).Replace(@"\\", @"\", StringComparison.Ordinal);

    // the line's code: up to a comment ("//" outside a string)
    private static string Code(string line)
    {
        var inString = false;
        for (var i = 0; i < line.Length - 1; i++)
        {
            if (line[i] == '"' && (i == 0 || line[i - 1] != '\\'))
            {
                inString = !inString;
            }
            else if (!inString && line[i] == '/' && line[i + 1] == '/')
            {
                return line[..i];
            }
        }
        return line;
    }

    // the files scanned: each folder's sources (build output left out), or the files a pattern names
    private static IEnumerable<string> Files()
    {
        var src = Path.Combine(RepoPaths.RewriteRoot, "src");
        foreach (var place in Scanned)
        {
            var path = Path.Combine(src, place.Replace('/', Path.DirectorySeparatorChar));
            var files = Directory.Exists(path)
                ? Directory.EnumerateFiles(path, "*.cs", SearchOption.AllDirectories)
                : Directory.EnumerateFiles(Path.GetDirectoryName(path)!, Path.GetFileName(path));
            foreach (var file in files.Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)).Order(StringComparer.Ordinal))
            {
                yield return file;
            }
        }
    }

    // the allowed texts: "path | literal" lines (path from rewrite/src; "path | *" a file none of whose texts is drawn), "#" comments saying why
    private static HashSet<string> Allowed() =>
        File.ReadAllLines(Path.Combine(RepoPaths.RewriteRoot, "tests", "WW.Architecture.Tests", "own-texts-allowed.txt"), Encoding.UTF8)
            .Where(l => l.Length > 0 && !l.StartsWith('#')).ToHashSet(StringComparer.Ordinal);
}
