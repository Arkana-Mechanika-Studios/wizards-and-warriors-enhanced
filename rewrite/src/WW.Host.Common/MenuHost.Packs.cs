using WW.Runner.Assets;
using WW.Runner.Menus;
using WW.Runner.Mods;

namespace WW.Host.Common;

/// <summary>The packs a run plays: the language pack its texts are drawn in and the mods games may play (none of either in a scripted run).</summary>
// new: the packs of 1.1
internal sealed partial class MenuHost
{
    private readonly IReadOnlyList<(string Id, string Name)>? _languages;    // the language packs installed, for the settings' Language row (none in a scripted run)

    // the language pack (--language-pack, else the setting): read once, over the game's own texts; the mods installed beside the program, which
    // games may play; the mods chosen for new games must combine (a clash stops the start with a message naming the mods and fields). A scripted run reads
    // no pack, but the mods of the packs folder its --packs DIR names (the tests' recordings of modded sessions)
    // new: the project's design notes and "Choosing the mods"
    private (Languages.LanguageOverlay? Language, ModShelf Mods, IReadOnlyList<(string Id, string Name)>? Languages, Packs.PackCatalog Catalog) PacksOf(GameSettings settings,
        string settingsPath, string? languagePack, string? packsFolder)
    {
        if (_scripted)
        {
            var scripted = packsFolder is null ? Packs.PackCatalog.None : Packs.PackCatalog.Find([packsFolder], ProductVersion.Text);
            return (null, Packs.ModPacks.Shelf(scripted).Checked(GameFiles), null, scripted);
        }
        var language = Languages.LanguageChoice.Load(languagePack ?? settings.Packs.Language, settingsPath, GameFiles, Console.WriteLine);
        var catalog = Packs.PackCatalog.Find(Packs.PackCatalog.Roots(AppContext.BaseDirectory, settingsPath), ProductVersion.Text);
        // a mod's model that lacks a table of the game's model it replaces is refused here
        var mods = Packs.ModPacks.Shelf(catalog).Checked(Directory.Exists(settings.Paths.GameFolder) ? new DirectoryGameFiles(settings.Paths.GameFolder) : null);
        Packs.ModPacks.RefuseClashes(mods, settings.Packs);
        return (language, mods, Languages.LanguageChoice.Installed(catalog), catalog);
    }

    /// <summary>
    /// The game's files with the look mods the settings tick (<see cref="ModShelf.Looks"/>: pictures only), which every screen draws with, from the main menu
    /// on, whether or not a game exists (the main menu, creation, the inn, the load screen; a game's own files play them too). No rule mod: a game's rules are
    /// its own.
    /// </summary>
    // new: v14c (issue #1: a look mod showed nothing on the creation screens, drawn over the plain game files)
    private IGameFiles LookFiles => ModdedGameFiles.Over(GameFiles, _mods).Playing(_mods.Looks(_settings.Packs.Mods));

    // the settings the games are played with: a scripted run's keep the original's mouse (GameSettings.ForScriptedRun) and, of the packs, only the look mods
    // the settings tick among those its --packs DIR holds (pictures: no hash of the rules changes with them; v14c); the file keeps the player's
    private GameSettings Played(GameSettings settings) => !_scripted ? settings
        : settings.ForScriptedRun() with { Packs = new PackSettings { Mods = [.. _mods.Looks(settings.Packs.Mods).Select(m => m.Id)] } };

    // the packs read for this run (the mods' packs, by which the recording names the mods played)
    private readonly Packs.PackCatalog _catalog;

    // the packs the session plays, for its recording: the language pack it draws in, and the mods the
    // game of these files plays (a walk's, at its start and when a report is made: a load in the walk may change them); each hashed when a report needs it
    private void NotePacks(Runner.Assets.IGameFiles? files)
    {
        if (_language is { Pack: { Manifest: { } manifest } pack })
        {
            _recorder.PackPlayed(Recording.RecordedPack.LanguageKind, manifest.Id, () => Packs.PackRecords.Describe(pack, null));
        }
        foreach (var mod in files?.Played ?? [])
        {
            if (_catalog.Usable(Packs.PackKind.Mod).FirstOrDefault(p => p.Manifest!.Id == mod.Id) is { } modPack)
            {
                _recorder.PackPlayed(mod.IsLook ? Recording.RecordedPack.LookKind : Recording.RecordedPack.ModKind, mod.Id, () => Packs.PackRecords.Describe(modPack, mod));
            }
        }
    }

    // the journal's entries laid out in the pack's words (none without a pack or a skin: the English, as the original), measured by the drawing in front
    // new: the project's design notes
    private Func<string, bool, int, IReadOnlyList<string>>? PackJournal() => _language is not null && _menuDrawing.Skin is not null ? PackJournalLines : null;

    // with a language pack: a text's width on the options book's page of ours as the drawing shows it (the book lays its page out for the pack's words)
    private Func<string, int>? PackBookWidth() => _language is not null && (_session?.Drawing.Skin ?? _menuDrawing.Skin) is { } skin ? skin.BookTextWidth : null;

    // the pack's lines of a journal paragraph from the skin of the walk's drawing, else the menus'
    private IReadOnlyList<string> PackJournalLines(string english, bool heading, int width) =>
        (_session?.Drawing.Skin ?? _menuDrawing.Skin)?.Lines(english, heading, width) ?? [english];

    /// <summary>The log of what still showed English with the language pack (beside the run's log, <see cref="RunLog.UntranslatedSuffix"/>), or null: none is written.</summary>
    public string? UntranslatedLog { get; init; }

    // at the end of the run: what still showed English with the pack, for its translator
    // new: Darklands Restoration's missing-key log, for this program's draw side
    private void WriteUntranslated()
    {
        if (UntranslatedLog is not { } path || _language?.Untranslated() is not { } text)
        {
            return;
        }
        try
        {
            File.WriteAllText(path, text);
            Console.WriteLine($"text: what still showed English with the language pack is listed in {path}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"text: {path} could not be written ({e.Message})");
        }
    }
}
