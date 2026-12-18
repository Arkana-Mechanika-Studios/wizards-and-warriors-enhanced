using System.Text;
using Avalonia.Input.Platform;
using Avalonia.Platform.Storage;
using WW.Workshop.Text;

namespace WW.Workshop;

// new: Darklands Restoration's WorkshopWindow (its packs, check, play, export and import), for this program's packs
internal sealed partial class WorkshopWindow
{
    // a new pack in the game's packs folder (or where the translator says), opened
    internal async Task NewPack()
    {
        if (await PacksFolderForNew() is not { } packs || await new NewPackDialog(packs, _settings.Author).Ask(this) is not { } pack)
        {
            return;
        }
        try
        {
            TextProject.Create(pack.Folder, pack.Language, pack.Name, pack.Author, GameFiles());
            _settings.Author = pack.Author.Length > 0 ? pack.Author : _settings.Author;
            var font = pack.BuildFont ? FontNeeds.Build(GameFiles(), pack.Folder, pack.Language) : null;
            OpenPack(pack.Folder);
            if (font is not null)
            {
                Say(font);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Say("The pack cannot be made: " + e.Message);
        }
    }

    // where a new pack (or a sample's copy) goes: the game's packs folder; when the game's program is not found, the translator chooses its folder first,
    // or knowingly a folder of their own (the game does not look there); null: cancelled. Never the Workshop's own folder, where the game never looks.
    private async Task<string?> PacksFolderForNew()
    {
        if (_places.HasProgram)
        {
            return _places.LanguagesFolder;
        }
        var choice = await new ChoiceDialog("The game's program is not found",
            $"A new pack belongs in the game's {Path.Combine("packs", "languages")} folder (the only place the game looks for packs), but {GamePlay.ProgramFile} is not in "
            + $"the folder above the Workshop's ({Path.TrimEndingDirectorySeparator(_places.WorkshopFolder)}). Choose the game's program folder, or choose a "
            + "folder of your own for the pack: the game does not look there, so move the pack into its packs folder to play it.",
            "A folder of my own…", "Choose the game's program folder…").Ask(this);
        if (choice == 1)
        {
            return await ChooseProgram() ? _places.LanguagesFolder : null;
        }
        if (choice == 0)
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "The folder your new pack goes into (the game does not look there)" });
            return folders.Count > 0 ? folders[0].TryGetLocalPath() : null;
        }
        return null;
    }

    // the game's pictures with words: the pack's own ones, and the game's written into it to start from (v18a)
    private async Task Pictures()
    {
        if (_editor is null)
        {
            return;
        }
        await new PicturesDialog(_editor.Project, GameFiles(), _game is not null, Reveal).Ask(this);
    }

    // the narrated movies' subtitles: started from the timing template, their words written, a cue watched in the game (v18a)
    private async Task SubtitlesOfMovies()
    {
        if (_editor is null)
        {
            return;
        }
        await new SubtitlesDialog(_editor.Project, GameFiles(), _game is not null, WatchMovie).Ask(this);
    }

    // the game's program showing a movie from a time with the open pack (its subtitles); what to say
    private string? WatchMovie(string movie, int ms)
    {
        if (_editor is null || !_places.HasProgram)
        {
            return $"The game's program ({GamePlay.ProgramFile}) is not found: choose its folder (… › Play in game asks for it).";
        }
        var program = _places.GameProgram;
        var start = new System.Diagnostics.ProcessStartInfo(program) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(program) ?? "" };
        foreach (var argument in PackExtras.MovieArguments(_editor.Project.Folder, movie, ms, _game))
        {
            start.ArgumentList.Add(argument);
        }
        try
        {
            return _startProcess(start) ? $"The game shows {movie} from {WW.Localization.Subtitles.Shown(ms)} (a key or a click ends it)." : "The game did not start.";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return "The game did not start: " + e.Message;
        }
    }

    // the open pack's pixel fonts: built from the game's fonts, their charts shown
    private async Task FontPack()
    {
        if (_editor is null)
        {
            Say("Open a pack first: its pixel fonts are built into it.");
            return;
        }
        await new FontPackDialog(GameFiles(), _editor.Project.Folder, _editor.Project.Language, Reveal).Ask(this);
        Say(FontNeeds.HasPixelFonts(_editor.Project.Folder) ? "The pack's pixel fonts are in its pixel-fonts folder: the preview and the game draw with them."
            : "The pack has no pixel fonts: the letters the game's fonts lack are drawn in HD.");
        _editor.FontsChanged();
    }

    // a pack folder the translator picks
    private async Task BrowsePack()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Open a language pack's folder (the one with pack.json)" });
        if (folders.Count > 0 && folders[0].TryGetLocalPath() is { } folder)
        {
            if (File.Exists(Path.Combine(folder, TextProject.ManifestName)))
            {
                OpenPack(folder);
            }
            else
            {
                Say($"{folder} holds no pack.json: it is not a language pack's folder.");
            }
        }
    }

    // a sample copied into the game's packs folder, opened there
    private async Task StartFrom(string sample)
    {
        if (await PacksFolderForNew() is not { } packs)
        {
            return;
        }
        var name = await new TextDialog("Start from a sample", $"Your copy goes into {packs}. Its folder's name:",
            Path.GetFileName(sample).Replace("sample-", "my-", StringComparison.Ordinal)).Ask(this);
        if (string.IsNullOrWhiteSpace(name))
        {
            return;
        }
        var copy = Path.Combine(packs, name.Trim());
        try
        {
            PackList.Copy(sample, copy);
            OpenPack(copy);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Say("Not copied: " + e.Message);
        }
    }

    // the game with a pack (saved first): its saves in the pack's own folder, a sample's in the Workshop's settings folder
    internal async Task Play(string pack)
    {
        if (_editor is { } editor && editor.Project.Folder == pack && (editor.Project.Dirty || editor.Marks.Dirty))
        {
            Save();
        }
        if (!_places.HasProgram && !await ChooseProgram())
        {
            Say($"The game's program ({GamePlay.ProgramFile}) is not in the folder above the Workshop's: choose the game's program folder to play.");
            return;
        }
        var program = _places.GameProgram;
        if (GamePlay.Version(program) is { } version && WorkshopVersion.IsOlderGame(version))
        {
            Say(WorkshopVersion.OlderGameLine(version));
            await new QuestionDialog("The game is older than the Workshop", WorkshopVersion.OlderGameLine(version), "OK", "Close").ShowDialog<bool>(this);
            return;
        }
        var saves = _places.IsSample(pack)
            ? Path.Combine(Path.GetDirectoryName(_settings.File)!, "sample-saves", Path.GetFileName(Path.TrimEndingDirectorySeparator(pack)))
            : GamePlay.SavesOf(pack);
        try
        {
            Directory.CreateDirectory(saves);
            Say(_startProcess(GamePlay.Start(program, pack, _game, saves))
                ? $"The game started with {Path.GetFileName(Path.TrimEndingDirectorySeparator(pack))}; its saves are in {saves}."
                : "The game did not start.");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Say("The game did not start: " + e.Message);
        }
    }

    // the game's own pack check on the saved pack; each text gets its findings; the ones about the pack are shown
    internal async Task Check()
    {
        if (_editor is not { } editor)
        {
            return;
        }
        Save();
        var notes = new List<string>();
        IReadOnlyList<WW.Localization.LanguageCheck.Finding> findings;
        try
        {
            findings = editor.Project.Check(notes.Add);
        }
        catch (InvalidDataException e)
        {
            Say(e.Message);
            return;
        }
        editor.Refresh();
        ShowProblems(editor.Project.Entries.Count(e => e.State == TextState.Problem));
        var (errors, warnings) = (findings.Count(f => f.Error), findings.Count(f => !f.Error));
        Say($"Check: {errors:N0} errors, {warnings:N0} warnings" + (findings.Count > 0 ? ". F8 goes to the next text with a problem; the filter Problems lists them." : ": all clear."));
        var loose = findings.Where(f => editor.Project.EntryOf(f) is null).Select(f => f.ToString()).Concat(notes).ToList();
        if (loose.Count > 0)
        {
            await new QuestionDialog("The pack's own problems", string.Join("\n", loose.Take(30)) + (loose.Count > 30 ? "\n…" : ""), "OK", "Close").ShowDialog<bool>(this);
        }
    }

    // the whole-file export: a selection, a format, a file
    private async Task Export()
    {
        if (_editor is not { } editor || await new ExportDialog(editor.Group?.Title).Ask(this) is not { } choice)
        {
            return;
        }
        var entries = choice.Scope switch
        {
            0 => editor.Group?.Entries ?? [],
            1 => editor.Project.Entries.Where(e => !e.Done).ToList(),
            _ => editor.Project.Entries,
        };
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export texts",
            SuggestedFileName = $"{editor.Project.Language}-texts.{(choice.Format == "xliff" ? "xlf" : choice.Format)}",
        });
        if (file?.TryGetLocalPath() is not { } path)
        {
            return;
        }
        var items = TextExport.Items(editor.Project, entries, editor.Glossary);
        var text = choice.Format switch
        {
            "csv" => TextExport.Csv(editor.Project, items),
            "xliff" => TextXliff.Write(editor.Project, items),
            _ => TextExport.Json(editor.Project, items),
        };
        await File.WriteAllTextAsync(path, text, new UTF8Encoding(choice.Format == "csv"));
        Say($"Exported {items.Count:N0} texts to {path}.");
    }

    // the whole-file import: a file the export wrote, translated
    private async Task Import()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Import texts (JSON, CSV or XLIFF)", AllowMultiple = false });
        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            await ImportText(await File.ReadAllTextAsync(path), Path.GetExtension(path), path);
        }
    }

    // Copy for AI: this group's texts as a request on the clipboard (nothing is sent anywhere)
    private async Task CopyForAi()
    {
        if (_editor is not { Group: { } group } editor || Clipboard is not { } clipboard)
        {
            Say("Choose a group of texts first.");
            return;
        }
        await clipboard.SetTextAsync(TextExport.ForAi(editor.Project, TextExport.Items(editor.Project, group.Entries, editor.Glossary)));
        Say($"Copied {group.Entries.Count:N0} texts for AI: paste them into a chat, then copy its answer and choose Paste result.");
    }

    // Paste result: the AI's answer from the clipboard, imported
    private async Task PasteResult()
    {
        if (Clipboard is { } clipboard && await clipboard.TryGetTextAsync() is { Length: > 0 } answer)
        {
            await ImportText(answer, null, "the clipboard");
        }
        else
        {
            Say("The clipboard holds no text: copy the AI's answer first.");
        }
    }

    // an import's texts into the pack, then its summary
    private async Task ImportText(string text, string? extension, string source)
    {
        if (_editor is not { } editor)
        {
            return;
        }
        IReadOnlyList<ImportedText> texts;
        try
        {
            texts = TextImport.Read(text, extension);
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or System.Xml.XmlException)
        {
            Say($"Nothing imported from {source}: {e.Message}");
            return;
        }
        var result = TextImport.Apply(editor.Project, editor.Marks, texts);
        editor.Refresh();
        await new ImportSummaryWindow(editor.Project, editor.Marks, result, Path.GetFileName(source), editor.Select).ShowDialog<bool>(this);
        editor.Refresh();
        Say($"Imported {result.Imported.Count:N0} texts from {source}, each marked for review. Check runs the game's check on them.");
    }

    private async Task Glossary()
    {
        if (_editor is { } editor && await RowsDialog.EditGlossary(this, editor.Glossary, editor.Project.Folder))
        {
            editor.Refresh();
            Say("Glossary saved.");
        }
    }

    private async Task Variables()
    {
        if (_editor is { } editor && await RowsDialog.EditVariables(this, editor.Project) is { } said)
        {
            editor.Refresh();
            Say(said);
        }
    }

    // the pack's notes for translators and AI (pack.json "style")
    private async Task Notes()
    {
        if (_editor is not { } editor)
        {
            return;
        }
        var style = await new TextDialog("Notes for translators and AI",
            "The style an export's instructions ask for: the tone, how to address the party, words to keep. Saved in pack.json; the game does not read it.",
            editor.Project.Style ?? TextExport.DefaultStyle, lines: true).Ask(this);
        if (style is not null)
        {
            editor.Project.Style = style == TextExport.DefaultStyle ? null : style;
            Say("Notes changed: save to keep them.");
        }
    }

    // the game folder the editor reads (the game's texts and fonts) and Play in game passes
    private async Task ChooseGame()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "Your Wizards & Warriors folder (the one with deep6.exe)" });
        if (folders.Count == 0 || folders[0].TryGetLocalPath() is not { } folder)
        {
            return;
        }
        await UseGame(folder);
    }

    /// <summary>
    /// <paramref name="folder"/> as the game folder (remembered in the settings) when it holds the game: the open pack is read again with the game's texts
    /// (asking to save first), or the start page shown again. The tests call it without the folder picker.
    /// </summary>
    internal async Task UseGame(string folder)
    {
        if (WW.Host.Common.GameFolderSearch.GameFolderIn(folder) is not { } game)
        {
            Say($"{folder} holds no Wizards & Warriors (deep6.exe and its data files).");
            return;
        }
        _game = game;
        _settings.GameFolder = game;
        _settings.Save();
        if (_editor is { } editor && await SavedOrLeft())
        {
            OpenPack(editor.Project.Folder);
        }
        else if (_editor is null)
        {
            ShowStart();
        }
        Say($"Game folder: {game}.");
    }

    // the game's program folder the translator picks (no program found beside the Workshop); true when it holds the program
    private async Task<bool> ChooseProgram()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = $"The game's program folder (the one with {GamePlay.ProgramFile})" });
        return folders.Count > 0 && folders[0].TryGetLocalPath() is { } folder && UseProgram(folder);
    }

    /// <summary>
    /// <paramref name="folder"/> as the game's program folder (remembered in the settings) when it holds the program: packs are made and listed in its
    /// packs folder, Play in game starts it, and the game folder is searched from it when none is known. False (and said) when it holds no program.
    /// </summary>
    internal bool UseProgram(string folder)
    {
        if (!GamePlay.HoldsProgram(folder))
        {
            Say($"{folder} holds no {GamePlay.ProgramFile}: choose the folder of the game's program.");
            return false;
        }
        var full = Path.GetFullPath(folder);
        _places = _places with { ProgramFolder = full };
        _settings.ProgramFolder = full;
        _settings.Save();
        _game ??= _places.FindGame(full);
        if (_editor is null)
        {
            ShowStart();
        }
        Say($"The game's program: {_places.GameProgram}.");
        return true;
    }
}
