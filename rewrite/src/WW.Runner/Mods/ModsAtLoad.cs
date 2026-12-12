using WW.Content;
using WW.Content.Mods;
using WW.Content.Saves;
using WW.Runner.Assets;
using WW.Runner.Menus;

namespace WW.Runner.Mods;

/// <summary>
/// The mods a game loaded from a save plays, and the files it plays over. A save with a record of the program's own plays the mods it names (by id), found
/// among the installed ones: a save's mods win over the settings'. One not installed (or refused) is left out with a sentence, and one installed in another
/// version plays that version, with a sentence; the save keeps naming every mod it named (<see cref="SavedMods.MarksOf"/>). A save file with no record (the
/// original's, 0.9.0's) plays no mod; a save made in memory (a new game's entry, a level change) plays the mods of the files it was made over.
/// Look mods (<see cref="InstalledMod.IsLook"/>: pictures only) are apart: those the files play (the settings' ticked ones) play over every game, and a save
/// never names one; a save of 1.1.0 or 1.1.1 that names a look mod plays it where it is installed (ticked or not) and its next save no longer names it.
/// </summary>
// new: not in the original
public static class ModsAtLoad
{
    /// <summary>
    /// The save with its rules' mods and its notice settled, <paramref name="folder"/> as those mods change it, and the stock files of the shops to restock: a
    /// mod that joins the game at this load (the save names it as waiting: not installed when saved) gives its shops its first stocks once, so their files go.
    /// </summary>
    /// <exception cref="ContentFormatException">The save's mods clash (two of them change one field to different values): the game is not loaded.</exception>
    public static (SaveGame Save, IGameFiles Files, IReadOnlyList<string> Restock) Settle(SaveGame save, IGameFiles folder)
    {
        var notices = new List<TextReason>();
        var restock = new List<string>();
        // the look mods the files play over every game (the settings' ticked ones), and those a save names (1.1.0 and 1.1.1 named them)
        var looks = folder.Played.Where(m => m.IsLook).ToList();
        var markedLooks = new HashSet<string>(StringComparer.Ordinal);
        IReadOnlyList<InstalledMod> mods;
        if (save.KeepsOwnRecord)
        {
            var found = new List<InstalledMod>();
            foreach (var mark in save.ModMarks)
            {
                if (folder.Shelf.Find(mark.Id) is not { } mod)
                {
                    notices.Add(new("notice.modMissing", mark.ToString(), folder.Shelf.Missing(mark.Id)));
                    continue;
                }
                if (mod.IsLook)
                {
                    markedLooks.Add(mod.Id);
                    looks.AddRange(looks.Contains(mod) ? [] : [mod]);
                    continue;
                }
                found.Add(mod);
                if (mark.Waiting)
                {
                    restock.AddRange(ModTables.StockFilesOf(mod.Content.Changes));
                }
                if (mod.Mod.Version != mark.Version)
                {
                    notices.Add(new("notice.modVersion", mark.ToString(), mod.Mod.Version));
                }
            }
            if (ModShelf.Clashes([.. found, .. looks]) is { Count: > 0 } clashes)
            {
                throw new ContentFormatException("This game's mods cannot be played together: " + string.Join("; ", clashes) + ".");
            }
            mods = found;
        }
        else
        {
            mods = save.FromFile ? [] : [.. folder.Played.Where(m => !m.IsLook)];
        }
        // the game's rules name its own mods only, and a save no look mod (its mark goes: the game plays it while it is installed and ticked)
        return (save with
            {
                GameRules = save.GameRules.WithMods([.. mods.Select(m => m.Mod)]), RulesNotices = [.. save.RulesNotices, .. notices],
                ModMarks = [.. save.ModMarks.Where(m => !markedLooks.Contains(m.Id))],
            }, folder.Playing([.. mods, .. looks]), [.. restock.Distinct()]);
    }

    /// <summary>What parts the sentences of a load's notice: each is a line of its own (the host translates and shows each).</summary>
    public const char NoticeBreak = '\n';

    // what the game record kept, lost with it
    private const string GameRecordLost = "what the game record kept (the pouches' contents, waiting skill picks, spare training rounds) is lost.";

    // why the game folder's program is refused (WW.Content's ExeImage.Refusal): the file, the part that differs, its SHA-256 and the GOG build's
    private const string ExeRefused = "{0}: {1} differs from the GOG build's. Only the GOG build, or a copy of it with only its text and data edited, "
        + "is supported (SHA-256 {2}; the GOG build's {3}).";

    /// <summary>The notices' words (<see cref="MenuTexts"/>' <c>notice.</c> keys), with their English.</summary>
    internal static IEnumerable<(string Key, string English)> Texts() =>
    [
        ("notice.modMissing", "This game was saved with the mod {0}, which {1}: it plays without it, and a save still names it."),
        ("notice.modVersion", "This game was saved with the mod {0}; version {1} is installed and plays."),
        ("notice.modNotUsed", "is not used ({0})"),
        ("notice.modNotInstalled", "is not installed (packs/mods)"),
        ("notice.rulesUnread", "The rules record of this save could not be read ({0}): the game plays Classic."),
        ("notice.gameRecordUnread", "The game record of this save could not be read ({0}): the game plays Classic, without mods; " + GameRecordLost),
        ("notice.bothRecordsUnread", "The rules record of this save could not be read ({0}; and its game record: {1}): the game plays Classic, without mods; " + GameRecordLost),
        ("notice.record.noMarker", "no record's marker"),
        ("notice.record.format", "format {0}, this version reads {1}"),
        ("notice.record.formats", "format {0}, this version reads 1 to {1}"),
        ("notice.record.length", "its length is not a record's"),
        ("notice.record.check", "its check does not match: the file is damaged"),
        ("notice.record.preset", "preset {0}, which this version does not know"),
        ("notice.record.bytes", "its bytes are not a record's: the file is damaged"),
        ("notice.record.sections", "its sections are not a record's: the file is damaged"),
        ("notice.exe.refused", ExeRefused),
        ("notice.exe.refusedLudmeister", ExeRefused + " This is the program of Ludmeister's mod v1.1, which this version plays as a mod pack: put the GOG build's "
            + "deep6.exe back in the game folder and convert your copy of the mod with --convert-ludmeister (SETTINGS.md)."),
        ("notice.exe.size", "its size ({0} bytes, the GOG build's {1})"),
        ("notice.exe.part.headers", "the PE headers"),
        ("notice.exe.part.code", "the code (BEGTEXT)"),
        ("notice.exe.part.imports", "the import table (.idata)"),
        ("notice.exe.part.relocations", "the relocations (.reloc)"),
        ("notice.exe.part.resources", "the resources (.rsrc)"),
        ("notice.exe.part.debug", "the debug information"),
        ("notice.marksUnreported.title", "Glitch marks not reported"),
        ("notice.marksUnreported.text", "You made {0} glitch mark(s) that are not in a problem report yet. They are kept in {1} and go in your next report. "
            + "Make the report now?"),
    ];
}
