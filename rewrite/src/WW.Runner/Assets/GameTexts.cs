using System.Text;
using WW.Content.ExeTables;
using WW.Content.Records;
using WW.Content.Scripts;
using WW.Content.Text;

namespace WW.Runner.Assets;

/// <summary>One text of the game's files by its key: where the original keeps it, and its English as the player's own files hold it.</summary>
/// <param name="Key">The key (<c>str:2785</c>, <c>npc:1/4</c>, <c>item:12.name</c>: <see cref="GameTexts"/> lists the groups).</param>
/// <param name="English">The text, one character a byte (Latin-1), as the game's drawing shows it (a name spelt right where the drawing spells it right).</param>
// new: not in the original; the language packs' keys
public readonly record struct GameText(string Key, string English);

/// <summary>
/// Every text of the game's files a language pack can translate, keyed by where the original keeps it, read from the player's own files (the program ships
/// none of them): the string table <c>str:N</c> (D6STRING.DAT, by number), the numbered messages <c>msg:N</c> (TEXTPAK.000), the members' lines
/// <c>talk:F/N</c> (pctalk/TALKPAK.00F, message N), the NPCs' script strings <c>npc:S/N</c> and keywords <c>kw:S/N</c> (NPCDATA.PAK, script S, string N),
/// the guildmasters' strings <c>gm:S/N</c> (GMDATA.PAK), the lexicons <c>lex:N</c> (NPCDATA.PAK's) and <c>gmlex:N</c> (GMDATA.PAK's), the item kinds'
/// names <c>item:N.name</c> and unidentified names <c>item:N.unid</c> (D6ITEM.DAT), the monsters' <c>mon:N.name</c> (D6MONS.DAT), the NPCs'
/// <c>npcname:N</c> (D6NPC.DAT), the guildmasters' <c>gmname:J</c> (deep6.exe's table) and the props' <c>prop:N.name</c> (D6PROP.DAT). A file that is
/// missing gives no texts. Only the drawing uses them: the game's logic never reads this table.
/// </summary>
// orig: LoadStrings_ (d6string.c), OpenTextMessages_ (textmsg.c), LoadPCTalkMessages_ (pctalk.c); what they read, listed
// orig: NPCLoadCode_ (npc.c), GMLoadCode_ (guild.c), LoadLexiKeys_ (npc.c), LoadNPCNames_ (jentry.c)
public static class GameTexts
{
    private const string ItemFile = "D6ITEM.DAT", MonsterFile = "D6MONS.DAT", NpcFile = "D6NPC.DAT", PropFile = "D6PROP.DAT", ExeFile = "deep6.exe";

    /// <summary>Whether <see cref="Read"/> reads texts from a game file (its path, any case).</summary>
    public static bool ReadsFrom(string path) =>
        new[] { TextReaders.StringFile, TextReaders.MessageFile, DialoguePak.NpcFile, DialoguePak.GuildFile, ItemFile, MonsterFile, NpcFile, PropFile, ExeFile }
            .Contains(path.Replace('\\', '/'), StringComparer.OrdinalIgnoreCase);

    /// <summary>A keyword the scripts' tables hold as an empty slot's mark, never shown.</summary>
    public const string BlankKeyword = "$BLANK$";

    /// <summary>Every text of the game's files there are, group by group in the order above, each group in its file's order.</summary>
    public static IReadOnlyList<GameText> Read(IGameFiles files)
    {
        var texts = new List<GameText>();
        if (files.Exists(TextReaders.StringFile))
        {
            var strings = TextReaders.ReadStrings(files.Read(TextReaders.StringFile));
            texts.AddRange(strings.Ids.Select(id => new GameText($"str:{id}", strings.Text(id))));
        }
        if (files.Exists(TextReaders.MessageFile))
        {
            var messages = TextReaders.ReadMessages(files.Read(TextReaders.MessageFile));
            texts.AddRange(messages.Heads.Select(h => new GameText($"msg:{h.Number}", messages.Message(h.Number))));
        }
        foreach (var (file, pak) in Walk.WalkStart.TalkPaks(files).OrderBy(p => p.Key))
        {
            texts.AddRange(pak.Heads.Select(h => new GameText($"talk:{file}/{h.Number}", pak.Message(h.Number))));
        }
        Scripts(files, DialoguePak.NpcFile, DialoguePak.NpcSlots, DialoguePak.Npcs, "npc", "lex", texts);
        Scripts(files, DialoguePak.GuildFile, DialoguePak.GuildSlots, DialoguePak.Guildmasters, "gm", "gmlex", texts);
        Names(files, texts);
        texts.RemoveAll(t => t.English.Length == 0);         // an empty slot is never drawn
        return texts;
    }

    // a dialogue file's lexicon (its first slot) and each script's strings (an NPC's keywords too; a guildmaster's response table is never read)
    private static void Scripts(IGameFiles files, string file, int slots, int count, string group, string lexicon, List<GameText> texts)
    {
        if (!files.Exists(file))
        {
            return;
        }
        var all = DialoguePak.Slots(files.Read(file), slots, file);
        var words = LexiconReader.Read(all[0], file);
        texts.AddRange(Enumerable.Range(0, words.Count).Select(n => new GameText($"{lexicon}:{n}", Latin1(words.Key(n)))).Where(t => t.English != BlankKeyword));
        for (var s = 0; s < count; s++)
        {
            var script = group == "npc" ? DialoguePak.Npc(all, s) : DialoguePak.Guildmaster(all, s);
            texts.AddRange(Enumerable.Range(0, script.Strings.Count).Select(n => new GameText($"{group}:{s}/{n}", Latin1(script.Strings[n]))));
            if (group == "npc")
            {
                texts.AddRange(Enumerable.Range(0, script.Keywords.Count).Select(n => new GameText($"kw:{s}/{n}", Latin1(script.Keywords[n])))
                    .Where(t => t.English != BlankKeyword));
            }
        }
    }

    // the records' names: items (name and unidentified name), monsters, NPCs, guildmasters, props; spelt as the drawing spells them (NameFixes)
    private static void Names(IGameFiles files, List<GameText> texts)
    {
        if (files.Exists(ItemFile))
        {
            var items = ItemDatabase.Parse(files.Read(ItemFile)).Records;
            var byId = items.ToDictionary(r => r.Id, r => r.Name);
            foreach (var r in items)
            {
                texts.Add(new($"item:{r.Id}.name", NameFixes.Item(r.Id, n => byId.GetValueOrDefault(n, ""))));
                texts.Add(new($"item:{r.Id}.unid", r.UnidentifiedName));
            }
        }
        if (files.Exists(MonsterFile))
        {
            texts.AddRange(MonsterDatabase.Parse(files.Read(MonsterFile)).Records.Select(r => new GameText($"mon:{r.Id}.name", NameFixes.Monster(r.Id, r.Name))));
        }
        var npcs = files.Exists(NpcFile) ? NpcDatabase.Parse(files.Read(NpcFile)) : null;
        texts.AddRange(npcs?.Records.Select(r => new GameText($"npcname:{r.Id}", r.Name)) ?? []);
        if (files.Exists(ExeFile))
        {
            var names = Screens.JournalSource.Names(null, ExeImage.Open(files.Read(ExeFile)));
            texts.AddRange(Enumerable.Range(0, DialoguePak.Guildmasters).Select(j => new GameText($"gmname:{j}", names[GuildNameSlot + j])));
        }
        if (files.Exists(PropFile))
        {
            texts.AddRange(PropDatabase.Parse(files.Read(PropFile)).Records.Select(r => new GameText($"prop:{r.Id}.name", r.Name)));
        }
    }

    // the journal's name slots: 1 to 160 the NPC records', 161 + j guildmaster j's (JournalSource.Names)
    private const int GuildNameSlot = 161;

    private static string Latin1(byte[] bytes) => Encoding.Latin1.GetString(bytes);
}
