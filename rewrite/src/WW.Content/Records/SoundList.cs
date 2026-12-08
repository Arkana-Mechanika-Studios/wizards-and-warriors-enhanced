using System.Text;

namespace WW.Content.Records;

/// <summary>One line of MONSOUND.DAT: a sound id, its wave file name (without extension) and whether it is preloaded.</summary>
/// <param name="Id">Sound id (below 1024) used by monster sound records, props and switches.</param>
/// <param name="Name">Wave file base name.</param>
/// <param name="Resident">True for "R" entries that are preloaded; others load on demand.</param>
// orig: LoadMSoundFilenames_ (sndread.c)
public sealed record SoundEntry(int Id, string Name, bool Resident);

/// <summary>MONSOUND.DAT: the text list that maps sound ids to wave files.</summary>
/// <param name="DeclaredCount">The first number of the file; the shipped files declare the number of distinct ids (0 up to this minus 1).</param>
/// <param name="Entries">The entries up to the terminating -1 line, in file order (an id may appear twice; the original keeps the last).</param>
// orig: LoadMSoundFilenames_ (sndread.c)
public sealed record SoundList(int DeclaredCount, IReadOnlyList<SoundEntry> Entries)
{
    /// <summary>Parses the text file; a missing leading number raises <see cref="ContentFormatException"/>.</summary>
    public static SoundList Parse(ReadOnlyMemory<byte> file)
    {
        var declared = -1;
        var entries = new List<SoundEntry>();
        foreach (var raw in Encoding.ASCII.GetString(file.Span).Split('\n'))
        {
            var line = raw.Trim();
            if (declared < 0)
            {
                // comment lines start with '*'; the first number of the file is the declared count
                if (line.Length > 0 && char.IsAsciiDigit(line[0]))
                {
                    declared = ReadNumber(line, out _);
                }
                continue;
            }
            var entry = ParseEntry(line);
            if (entry is null)
            {
                continue; // comment, blank or banner line
            }
            if (entry.Id < 0)
            {
                break; // "-1" ends the list
            }
            entries.Add(entry);
        }
        return declared < 0 ? throw new ContentFormatException("MONSOUND.DAT: no declared count") : new SoundList(declared, entries);
    }

    /// <summary>Reads <c>id,"name"</c> optionally followed by <c>,R</c>; anything else (comments) gives null.</summary>
    private static SoundEntry? ParseEntry(string line)
    {
        if (line.Length == 0 || !(char.IsAsciiDigit(line[0]) || line[0] == '-'))
        {
            return null;
        }
        var id = ReadNumber(line, out var after);
        var rest = line[after..].TrimStart();
        if (!rest.StartsWith(',') || rest[1..].TrimStart() is not ['"', .. var quoted] || quoted.IndexOf('"') is not (>= 0 and var close))
        {
            return null;
        }
        var tail = quoted[(close + 1)..].TrimStart();
        var resident = tail.StartsWith(',') && tail[1..].TrimStart().StartsWith('R');
        return new SoundEntry(id, quoted[..close], resident);
    }

    /// <summary>Reads an optionally negative decimal number at the start of <paramref name="text"/>; <paramref name="end"/> is the index after it.</summary>
    private static int ReadNumber(string text, out int end)
    {
        var start = 0;
        end = text.StartsWith('-') ? 1 : 0;
        while (end < text.Length && char.IsAsciiDigit(text[end]))
        {
            end++;
        }
        return int.Parse(text[start..end]);
    }
}
