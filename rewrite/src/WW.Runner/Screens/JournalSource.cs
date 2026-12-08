using System.Text;
using WW.Content.ExeTables;
using WW.Content.Records;
using WW.Content.Saves;
using WW.Core.Screens;
using WW.Core.Scripts;

namespace WW.Runner.Screens;

/// <summary>
/// A member's journal for the book: its file (<c>JOURNAL.nnn</c> of its roster slot, from the working files), each record's text and its string of the NPC's
/// (NPCDATA.PAK slot 161 + key) or guild master's (GMDATA.PAK slot 33 + key - 160) table, and the keys' names.
/// </summary>
// orig: JournalPage_, LoadJOURNALNPCStrings_, LoadJOURNALGMStrings_, LoadNPCNames_ (jentry.c)
internal sealed class JournalSource(JournalFile? file, IReadOnlyList<DialogueScript> npcs, IReadOnlyList<DialogueScript> guildmasters, IReadOnlyList<string> names)
    : IJournalSource
{
    private const int GuildKeys = 160, MostParagraphs = 256;

    /// <inheritdoc/>
    public bool Has(int key) => file?.Has(key) == true;

    /// <inheritdoc/>
    /// <remarks>A key above 160 reads the guild master's table, any other the NPC's (160 itself the NPC table's, as the original's test).</remarks>
    public IReadOnlyList<string> Paragraphs(int key)
    {
        var strings = key > GuildKeys ? guildmasters.ElementAtOrDefault(key - GuildKeys)?.Strings : npcs.ElementAtOrDefault(key)?.Strings;
        var paragraphs = new List<string>();
        foreach (var (message, text) in file?.Records(key) ?? [])
        {
            if (text.Length > 0)
            {
                paragraphs.Add(text);
            }
            paragraphs.Add(strings is not null && message >= 0 && message < strings.Count ? Encoding.Latin1.GetString(strings[message]) : "");
            if (paragraphs.Count >= MostParagraphs)
            {
                break;
            }
        }
        return paragraphs.Take(MostParagraphs).ToList();
    }

    /// <inheritdoc/>
    public string Name(int key) => key >= 0 && key < names.Count ? names[key] : "";

    /// <summary>The journal's set-up in a town: the member's file of its roster slot in the working files, the pak strings, the names, the fonts (read once).</summary>
    public static JournalSetup Setup(Assets.IGameFiles files, Func<Walk.WorkingFiles> folder, Core.Text.StringTable strings, Func<int, int> rosterSlot)
    {
        var (npcs, guildmasters, names, fonts) = Load(files);
        IJournalSource Source(int member)
        {
            var slot = rosterSlot(member);
            var bytes = slot >= 0 ? folder().Files.File(JournalFile.FileName(slot)) : null;
            return new JournalSource(bytes is { Length: >= JournalFile.HeaderBytes } ? JournalFile.Parse(bytes) : null, npcs, guildmasters, names);
        }
        return new JournalSetup(Source, fonts, [.. Enumerable.Range(7500, 4).Select(strings.Text)]);
    }

    // the pak strings, the names and the fonts from the game's files
    private static (IReadOnlyList<DialogueScript>, IReadOnlyList<DialogueScript>, IReadOnlyList<string>, JournalFonts?) Load(Assets.IGameFiles files)
    {
        IReadOnlyList<DialogueScript> Scripts(string file, int slots, int count, Func<IReadOnlyList<byte[]>, int, DialogueScript> script) =>
            files.Exists(file) ? [.. Enumerable.Range(0, count).Select(n => script(Content.Scripts.DialoguePak.Slots(files.Read(file), slots, file), n))] : [];
        Core.Text.FontMetrics? Font(string file) => files.Exists(file) ? Content.Text.TextReaders.ReadFont(files.Read(file), file) : null;
        var text = Font(Content.Text.TextReaders.PanelFontFile);
        var heading = Font(Content.Text.TextReaders.HeadingFontFile);
        var names = Names(files.Exists("D6NPC.DAT") ? NpcDatabase.Parse(files.Read("D6NPC.DAT")) : null, files.Exists("deep6.exe") ? ExeImage.Open(files.Read("deep6.exe")) : null);
        return (Scripts(Content.Scripts.DialoguePak.NpcFile, Content.Scripts.DialoguePak.NpcSlots, Content.Scripts.DialoguePak.Npcs, Content.Scripts.DialoguePak.Npc),
            Scripts(Content.Scripts.DialoguePak.GuildFile, Content.Scripts.DialoguePak.GuildSlots, Content.Scripts.DialoguePak.Guildmasters, Content.Scripts.DialoguePak.Guildmaster),
            names, text is not null && heading is not null ? new JournalFonts(text, heading) : null);
    }

    /// <summary>The keys' names: slot n + 1 the NPC record n's (D6NPC.DAT), slot 161 + j the guild master j's (the EXE's table of 26-byte names).</summary>
    // orig: LoadNPCNames_ (jentry.c); the guild masters' names
    public static IReadOnlyList<string> Names(RecordTable<NpcRecord>? npcs, ExeImage? exe)
    {
        const uint GuildNames = 0x5ED456;
        const int NameBytes = 26, Guildmasters = 32, Slots = 193;
        var names = new string[Slots];
        Array.Fill(names, "");
        foreach (var r in npcs?.Records ?? [])
        {
            if (r.Id is > 0 and < GuildKeys)
            {
                names[r.Id] = r.Name;
            }
        }
        for (var j = 0; exe is not null && j < Guildmasters; j++)
        {
            var bytes = exe.Bytes(GuildNames + (uint)(NameBytes * j), NameBytes);
            var end = bytes.IndexOf((byte)0);
            names[GuildKeys + 1 + j] = Encoding.Latin1.GetString(end < 0 ? bytes : bytes[..end]);
        }
        return names;
    }
}
