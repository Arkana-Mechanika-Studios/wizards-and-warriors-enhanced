using WW.Runner.Menus;

namespace WW.Launcher;

// new: the launcher's one screen: its state and input, after Darklands Restoration's LauncherScreen.cs; the drawing is in LauncherScreen.Render.cs
/// <summary>
/// The launcher's screen: pages as tabs, the rows of the page, and the Play and Quit buttons. Keyboard: Up and Down choose a row, Left and Right (or Enter) change it,
/// Tab and Shift+Tab change the page, Enter on a folder edits it (typed, pasted with Ctrl+V or dropped on the window), Escape quits. Mouse: a tab, a ‹ or ›, a value,
/// Browse… or a button is clicked. A row the command line fixes is shown with its flag and cannot be changed. A page with more rows than its room shows scrolls
/// (the keys and the wheel; the row in focus is always shown; a scroll mark beside the rows), its rows never squeezed below their letters' height.
/// </summary>
internal sealed partial class LauncherScreen
{
    // new: the kinds of control the screen draws
    /// <summary>What a control is.</summary>
    public enum Kind
    {
        /// <summary>No control.</summary>
        None,

        /// <summary>A page's tab (the index is the page).</summary>
        Tab,

        /// <summary>A row of the page (the index is the row).</summary>
        Row,

        /// <summary>The Play button.</summary>
        Play,

        /// <summary>The Save and quit button.</summary>
        Quit,

        /// <summary>The link "make a problem report" (only where the host offers one).</summary>
        Report,
    }

    // new: the parts of a control a click can hit
    /// <summary>The part of a control a click hit.</summary>
    public enum Part
    {
        /// <summary>The control itself (a row's value, a button, a tab).</summary>
        Body,

        /// <summary>A row's ‹: the previous value.</summary>
        Previous,

        /// <summary>A row's ›: the next value.</summary>
        Next,

        /// <summary>A folder row's Browse… button.</summary>
        Browse,
    }

    private readonly LauncherModel _model;
    private readonly LauncherContext _context;
    private readonly ILauncherSurface _surface;
    private List<(Rect Area, Kind Kind, int Index, Part Part)> _hotspots = [];
    private int _page;
    private (Kind Kind, int Index) _focus;
    private (Kind Kind, int Index, Part Part)? _pressed;
    private bool _editing;
    private string _editText = "";
    private bool _editFresh;
    private string? _message;
    private bool _messageIsProblem;
    private (Kind Kind, int Index, Part Part) _hover;
    private int _scroll;                                // the first row slot the page shows

    /// <summary>The slot of a page's "Advanced" heading among its rows.</summary>
    private const int AdvancedSlot = -1;

    /// <summary>Starts on the Files page, at Play when the game can start, else at the game folder; the reason's problem is the first message.</summary>
    public LauncherScreen(LauncherModel model, LauncherContext context, ILauncherSurface surface)
    {
        _model = model;
        _context = context;
        _surface = surface;
        _focus = model.CanPlay ? (Kind.Play, 0) : (Kind.Row, 0);
        // the problem and the notice the host gives are written in English from the table: shown in the launcher's words
        (_message, _messageIsProblem) = context.Problem is { Length: > 0 } problem ? (T.Shown(problem, LauncherTexts.ProblemSection), true)
            : context.Notice is { Length: > 0 } notice ? (T.Shown(notice, LauncherTexts.NoticeSection), false) : (null, false);
    }

    /// <summary>The page shown.</summary>
    public string Page => LauncherModel.Pages[_page];

    // the launcher's words in the language chosen now
    private MenuTexts T => _model.Texts;

    /// <summary>Whether a folder is being typed.</summary>
    public bool Editing => _editing;

    /// <summary>The control the keyboard is on.</summary>
    public (Kind Kind, int Index) Focus => _focus;

    /// <summary>The message line's text (what an action said, or why the game could not start), or null.</summary>
    public string? Message => _message;

    /// <summary>The number of rows on the page shown.</summary>
    public int RowCount => RowCountOf(_page);

    private int RowCountOf(int page) =>
        LauncherModel.Pages[page] == LauncherModel.FilesPage ? LauncherModel.FileRows + 1 : _model.RowsOn(LauncherModel.Pages[page]).Count;

    // the settings row at an index of the page: the Files page's rules row after its folders, else the page's own
    private Runner.Menus.SettingRow? SettingRowAt(int index) =>
        Page != LauncherModel.FilesPage ? _model.RowsOn(Page)[index] : index == LauncherModel.FileRows ? LauncherModel.NewGameRules : null;

    /// <summary>Every drawn area of a part (none when the row has no such part).</summary>
    public IReadOnlyList<Rect> Areas(Kind kind, int index, Part part) => _hotspots.Where(h => h.Kind == kind && h.Index == index && h.Part == part).Select(h => h.Area).ToList();

    /// <summary>Where a control was drawn last (throws when it was not).</summary>
    public Rect Area(Kind kind, int index = 0, Part part = Part.Body) => _hotspots.First(h => h.Kind == kind && h.Index == index && h.Part == part).Area;

    /// <summary>Handles one input; returns the player's choice when the launcher should end.</summary>
    public LauncherChoice? Handle(LauncherInput input)
    {
        switch (input)
        {
            case CloseRequested:
                return LauncherChoice.Quit;
            case PathDropped dropped:
                Dropped(dropped.Path);
                return null;
            case PointerMoved moved:
                var over = _hotspots.LastOrDefault(h => h.Area.Contains(moved.X, moved.Y));
                _hover = (over.Kind, over.Index, over.Part);
                return null;
            case PointerPressed press:
                return Pressed(press.X, press.Y);
            case PointerReleased released:
                return Released(released.X, released.Y);
            case WheelTurned wheel:
                Scroll(-wheel.Steps);
                return null;
            case TextTyped typed when _editing:
                _editText = (_editFresh ? "" : _editText) + typed.Text;
                _editFresh = false;
                return null;
            case KeyPressed key when _editing:
                EditKey(key);
                return null;
            case KeyPressed key:
                return Key(key);
            default:
                return null;
        }
    }

    // a button acts when it is let go over itself; a tab, row, ‹ or › at once
    private LauncherChoice? Pressed(int x, int y)
    {
        var hit = _hotspots.LastOrDefault(h => h.Area.Contains(x, y));
        if (hit.Kind == Kind.None)
        {
            StopEditing(apply: true);
            return null;
        }
        if (_editing && !(hit.Kind == Kind.Row && hit.Index == _focus.Index && hit.Part == Part.Body))
        {
            StopEditing(apply: true);
        }
        if (hit.Kind is Kind.Play or Kind.Quit or Kind.Report || hit.Part == Part.Browse)
        {
            _pressed = (hit.Kind, hit.Index, hit.Part);
            _focus = (hit.Kind, hit.Index);
            return null;
        }
        if (hit.Kind == Kind.Tab)
        {
            ShowPage(hit.Index);
            return null;
        }
        if (_editing && hit.Index == _focus.Index)
        {
            return null;
        }
        _focus = (Kind.Row, hit.Index);
        return hit.Part switch
        {
            Part.Previous => Change(-1),
            Part.Next => Change(1),
            _ => IsFolderRow(hit.Index) ? Edit() : Change(1),
        };
    }

    private LauncherChoice? Released(int x, int y)
    {
        var pressed = _pressed;
        _pressed = null;
        var under = _hotspots.LastOrDefault(h => h.Area.Contains(x, y));
        return pressed is { } p && under.Kind == p.Kind && under.Index == p.Index && under.Part == p.Part ? Activate(p.Kind, p.Index) : null;
    }

    private LauncherChoice? Key(KeyPressed key)
    {
        switch (key.Key)
        {
            case LauncherKey.Up:
                MoveFocus(-1);
                return null;
            case LauncherKey.Down:
                MoveFocus(1);
                return null;
            case LauncherKey.Tab:
                ShowPage((_page + (key.Shift ? -1 : 1) + LauncherModel.Pages.Count) % LauncherModel.Pages.Count);
                return null;
            case LauncherKey.Left when _focus.Kind == Kind.Row:
                return Change(-1);
            case LauncherKey.Right when _focus.Kind == Kind.Row:
                return Change(1);
            case LauncherKey.Left or LauncherKey.Right:
                MoveFocus(key.Key == LauncherKey.Left ? -1 : 1);
                return null;
            case LauncherKey.Enter:
                return Activate(_focus.Kind, _focus.Index);
            case LauncherKey.Escape:
                return LauncherChoice.Quit;
            case LauncherKey.Paste when _focus.Kind == Kind.Row && IsFolderRow(_focus.Index):
                Edit();
                _editText = CleanPath(_surface.Clipboard());
                _editFresh = false;
                return null;
            default:
                return null;
        }
    }

    // a button, or the Enter key on a row: a folder row opens the folder dialog, another row steps
    private LauncherChoice? Activate(Kind kind, int index)
    {
        _message = null;
        switch (kind)
        {
            case Kind.Quit:
                return LauncherChoice.Quit;
            case Kind.Play when _model.CanPlay && _model.ModClashes is { Count: > 0 } clashes:
                ShowPage(LauncherModel.Pages.Count - 1);
                Say(ClashLine(clashes, T), problem: true);
                return null;
            case Kind.Play when _model.CanPlay:
                return LauncherChoice.Play;
            case Kind.Play:
                ShowPage(0);
                Say(T["launcher.notice.chooseGameFirst"], problem: true);
                return null;
            case Kind.Report when _context.ReportProblem is { } report:
                Say(report(), problem: false);
                return null;
            case Kind.Row when IsFolderRow(index):
                Browse(index);
                return null;
            case Kind.Row:
                return Change(1);
            default:
                return null;
        }
    }

    // ‹ or › on the row in focus: a settings row steps, the game folder cycles through the folders found, the saves folder returns to its default
    private LauncherChoice? Change(int step)
    {
        _message = null;
        var index = _focus.Index;
        if (SettingRowAt(index) is not { } row)
        {
            ChangeFolderRow(index, step);
            return null;
        }
        if (!_model.Step(row, step) && _model.FixedBy(row.Label) is { } by)
        {
            Say(T.Of("launcher.notice.rowFixed", row.NameIn(T), by), problem: false);
        }
        else if (Page == LauncherModel.ModsPage && _model.ModClashes is { Count: > 0 } clashes)
        {
            Say(ClashLine(clashes, T), problem: true);
        }
        return null;
    }

    /// <summary>The message of mods chosen that clash: the game does not start with them.</summary>
    internal static string ClashLine(IReadOnlyList<LauncherModClash> clashes, MenuTexts texts) =>
        texts.Of("launcher.notice.modsClash", string.Join("; ", clashes.Select(c => c.Text)));

    private void ChangeFolderRow(int index, int step)
    {
        switch (index)
        {
            case 0 when _model.FixedBy(SettingNames.GameFolder) is { } by:
                Say(T.Of("launcher.notice.gameFolderFixed", by), problem: false);
                break;
            case 0:
                _model.CycleFoundFolder(step);
                break;
            case 1 when _model.FixedBy(SettingNames.SaveFolder) is { } by:
                Say(T.Of("launcher.notice.saveFolderFixed", by), problem: false);
                break;
            case 1:
                _model.SetSaveFolder(null);
                break;
            case 2 when _model.FixedBy(SettingNames.SavesKept) is { } by:
                Say(T.Of("launcher.notice.savesKeptFixed", by), problem: false);
                break;
            case 2:
                _model.ToggleSavesKept();
                break;
            default:
                Say(T["launcher.notice.settingsFilePlace"], problem: false);
                break;
        }
    }

    private bool IsFolderRow(int index) => Page == LauncherModel.FilesPage && index < 2;

    private void ShowPage(int page)
    {
        StopEditing(apply: true);
        _page = page;
        _focus = (Kind.Row, 0);
        _message = null;
        _scroll = 0;
    }

    /// <summary>The first row slot shown (the page's rows and its heading, from the top): 0 unless the page scrolls.</summary>
    public int ScrollTop => _scroll;

    /// <summary>
    /// The page's row slots (each row's index, <see cref="AdvancedSlot"/> for the "Advanced" heading before the first launcher-only row), the height of a
    /// slot and how many show (design pixels). The rows share the room down to the label face's line with a little air (its ascent and descent: the
    /// tallest accented capital and the deepest descender of any language's text, Й and у); more rows than that room holds show as many as fit, and the
    /// page scrolls.
    /// </summary>
    // new: v14e (issue #1: the Display page's 12 and 13 rows squeezed, a Cyrillic row's descenders touched the next)
    private (List<int> Slots, int Height, int Shown) SlotLayout()
    {
        if (Page == LauncherModel.FilesPage)
        {
            return ([.. Enumerable.Range(0, RowCount)], SettingsRow, RowCount);    // three tall rows and one: they always fit
        }
        var rows = _model.RowsOn(Page);
        var advancedAt = rows.ToList().FindIndex(r => r.Place == RowPlace.Advanced);
        List<int> slots = [.. Enumerable.Range(0, RowCount).SelectMany(i => i == advancedAt ? new[] { AdvancedSlot, i } : [i])];
        var room = RowsBottom - RowsTop;
        var least = FaceAt(Assets.Strong, LabelSize).LineHeight + 4;
        var height = Math.Min(SettingsRow, room / Math.Max(1, slots.Count));
        if (height >= least)
        {
            return (slots, height, slots.Count);
        }
        var shown = Math.Max(1, room / least);
        return (slots, room / shown, shown);
    }

    // the scroll keeps the row in focus shown (the heading over it too, when it is the page's first launcher-only row), within the page's slots
    private void KeepFocusInView()
    {
        var (slots, _, shown) = SlotLayout();
        var at = _focus.Kind == Kind.Row ? slots.IndexOf(_focus.Index) : -1;
        if (at >= 0 && at < _scroll)
        {
            _scroll = at > 0 && slots[at - 1] == AdvancedSlot ? at - 1 : at;
        }
        else if (at >= _scroll + shown)
        {
            _scroll = at - shown + 1;
        }
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, slots.Count - shown));
    }

    // the wheel scrolls the rows by a slot a step; the focus stays on a row shown (the nearest one when the scroll took it out of sight)
    private void Scroll(int step)
    {
        var (slots, _, shown) = SlotLayout();
        _scroll = Math.Clamp(_scroll + step, 0, Math.Max(0, slots.Count - shown));
        if (_focus.Kind != Kind.Row || _editing)
        {
            return;
        }
        var visible = slots.Skip(_scroll).Take(shown).Where(r => r != AdvancedSlot).ToList();
        if (visible.Count > 0 && !visible.Contains(_focus.Index))
        {
            _focus = (Kind.Row, _focus.Index < visible[0] ? visible[0] : visible[^1]);
        }
    }

    // Up and Down go through the page's rows, then Play, then Save and quit
    private void MoveFocus(int step)
    {
        var order = Enumerable.Range(0, RowCount).Select(i => (Kind.Row, i)).Append((Kind.Play, 0)).Append((Kind.Quit, 0)).ToList();
        if (_context.ReportProblem is not null)
        {
            order.Add((Kind.Report, 0));
        }
        var at = Math.Max(0, order.IndexOf(_focus));
        _focus = order[(at + step + order.Count) % order.Count];
    }

    private void Say(string text, bool problem) => (_message, _messageIsProblem) = (text, problem);

    // Enter or a click on a folder row's value: the folder is typed
    private LauncherChoice? Edit()
    {
        var fixedBy = _model.FixedBy(_focus.Index == 0 ? SettingNames.GameFolder : SettingNames.SaveFolder);
        if (fixedBy is not null)
        {
            Say(T.Of("launcher.notice.folderFixed", fixedBy), problem: false);
            return null;
        }
        _editing = true;
        _editText = _focus.Index == 0 ? _model.GameFolder ?? "" : _model.SaveFolder ?? "";
        _editFresh = true;
        _surface.TextInput(true);
        return null;
    }

    // the system's folder dialog; with none, the folder is typed, pasted or dropped instead
    private void Browse(int index)
    {
        _focus = (Kind.Row, index);
        if (_model.FixedBy(index == 0 ? SettingNames.GameFolder : SettingNames.SaveFolder) is { } by)
        {
            Say(T.Of("launcher.notice.folderFixed", by), problem: false);
            return;
        }
        var current = index == 0 ? _model.GameFolder : _model.SaveFolderShown;
        var title = T[index == 0 ? "launcher.dialog.gameFolder" : "launcher.dialog.saveFolder"];
        if (_surface.PickFolder is not { } pick)
        {
            Edit();
            Say(T["launcher.notice.typeFolder"], problem: false);
            return;
        }
        string? picked;
        try
        {
            picked = pick(title, current ?? "");
        }
        catch (NotSupportedException e)
        {
            Edit();
            Say(T.Of("launcher.notice.noFolderDialog", e.Message), problem: false);
            return;
        }
        if (picked is not null)
        {
            SetFolder(index, picked);
        }
    }

    // a folder dropped on the window is the game folder (the saves folder when its row is the one in focus)
    private void Dropped(string path)
    {
        StopEditing(apply: false);
        var folder = path;
        var saves = Page == LauncherModel.FilesPage && _focus is { Kind: Kind.Row, Index: 1 };
        _page = 0;
        SetFolder(saves ? 1 : 0, folder);
    }

    private void SetFolder(int index, string chosen)
    {
        var folder = FolderOf(chosen);
        if (_model.FixedBy(index == 0 ? SettingNames.GameFolder : SettingNames.SaveFolder) is { } by)
        {
            Say(T.Of("launcher.notice.folderFixed", by), problem: false);
            return;
        }
        if (index == 1)
        {
            if (!_model.SetSaveFolder(folder))
            {
                Say(T["launcher.notice.savesNotInGame"], problem: true);
            }
            return;
        }
        _model.SetGameFolder(folder);
        if (_model.ExeRefusal is { } refusal)
        {
            Say(refusal(T), problem: true);
        }
        else if (!_model.CanPlay)
        {
            Say(T.Of("launcher.notice.noGameIn", folder, GameFolders.RequiredFiles[0]), problem: true);
        }
    }

    private void StopEditing(bool apply)
    {
        if (!_editing)
        {
            return;
        }
        _editing = false;
        _surface.TextInput(false);
        if (apply && CleanPath(_editText) is { Length: > 0 } typed)
        {
            SetFolder(_focus.Index, typed);
        }
        else if (apply && _focus.Index == 1)
        {
            _model.SetSaveFolder(null);
        }
    }

    private void EditKey(KeyPressed key)
    {
        switch (key.Key)
        {
            case LauncherKey.Enter or LauncherKey.Tab:
                StopEditing(apply: true);
                break;
            case LauncherKey.Escape:
                StopEditing(apply: false);
                break;
            case LauncherKey.Backspace when _editText.Length > 0:
                _editText = _editFresh ? "" : _editText[..^1];
                break;
            case LauncherKey.Paste:
                _editText = (_editFresh ? "" : _editText) + CleanPath(_surface.Clipboard());
                break;
        }
        _editFresh = false;
    }

    /// <summary>A path as pasted or typed: its first line only, with the spaces and the quotes Windows' "Copy as path" puts around it taken off.</summary>
    internal static string CleanPath(string? text) => (text ?? "").Split('\n', 2)[0].Trim().Trim('"').Trim();

    /// <summary>
    /// The folder a chosen, typed, pasted or dropped path means: a path to a file (deep6.exe, say) is the folder holding it, and a trailing separator
    /// ("D:\GOG\W&amp;W\") is dropped (a drive's root keeps its own).
    /// </summary>
    internal static string FolderOf(string path)
    {
        var folder = File.Exists(path) ? Path.GetDirectoryName(path) ?? path : path;
        return Path.GetPathRoot(folder) == folder ? folder : Path.TrimEndingDirectorySeparator(folder);
    }
}
