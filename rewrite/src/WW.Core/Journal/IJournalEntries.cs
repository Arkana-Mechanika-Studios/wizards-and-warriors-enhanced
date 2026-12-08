namespace WW.Core.Journal;

/// <summary>The journal entries a guild master's talk writes (the files' rules are Content's: WW.Content.Journal.JournalEntries).</summary>
// orig: PCJournalEntry_ (jentry.c), MakeGMJournalEntry_ (guild.c) seams of the guild's talk
public interface IJournalEntries
{
    /// <summary>A journal entry for the member: a text given is cached under the talker and the key; a line's number (not -1) writes a record of it.</summary>
    void Entry(int member, int talker, int key, int line, byte[]? text);

    /// <summary>A guild master's line in the journal while its script has the journal on (every local member's for the guild master 21 or with the flag for all).</summary>
    void GuildmasterEntry(bool on, bool all, int guildmaster, int talker, int line, byte[]? text, IEnumerable<int> locals);
}
