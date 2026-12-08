using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>The named commands of the save/load screen: the original's field values.</summary>
// orig: SR_DoMouseFieldInput_ (sr_game.c); its jump table's cases by the field's value
public enum SaveLoadCommand
{
    /// <summary>The save button (value 0): the selected slot is saved into.</summary>
    Save = 0,
    /// <summary>The resume button (value 1): the selected slot is loaded.</summary>
    Resume = 1,
    /// <summary>The exit button (value 2): the screen closes.</summary>
    Exit = 2,
    /// <summary>The delete button (value 3): never registered by the original; kept for a layout that shows it.</summary>
    Delete = 3,
    /// <summary>A slot (values 4 to 10, the slot 0 to 6): it is selected.</summary>
    Slot = 4,
}

/// <summary>A save slot's header as the slot list shows it: the description, the date, each member's name and state.</summary>
/// <param name="Description">The player's description.</param>
/// <param name="Date">The date the game was saved, as the game wrote it.</param>
/// <param name="Members">Each member's name and its state's text (as many as the party had).</param>
// orig: SegWrite_ReadSaveGameIHDI_ (segwrite.c); the slot record s_gameData (0x8284 bytes: valid, description, date, picture, six members)
public sealed record SaveSlot(string Description, string Date, IReadOnlyList<(string Name, string State)> Members)
{
    /// <summary>Read only, for the drawing: the slot's picture of the view, 136 x 111 pixels of RGB565 rows from the top; empty when the save has none.</summary>
    public IReadOnlyList<ushort> Picture { get; init; } = [];
}

/// <summary>What the save/load screen reads and writes outside its rules: the slots' files and the clock.</summary>
// orig: SaveRestore_Display_ (sr_game.c); its calls of segwrite.c and the C runtime
public interface ISaveLoadSeams
{
    /// <summary>A slot's header, or null where the slot holds no save.</summary>
    // orig: Load_GameData_ (sr_game.c) -> SegWrite_ReadSaveGameIHDI_ (segwrite.c) of "save\gameNN.sav"
    SaveSlot? Read(int slot);

    /// <summary>The game is saved into a slot with a description and a date: 0 done, -1 failed.</summary>
    // orig: SaveCurrentGame_ (segwrite.c)
    int Save(int slot, string description, string date);

    /// <summary>The date and time of now, as the slot list shows it (<see cref="SaveLoadTexts.Date"/> of the host's clock).</summary>
    // orig: SR_MakeDateString_ (sr_game.c): the C runtime's local time
    string Date();
}

/// <summary>The texts the save/load screen asks with and dates its saves with.</summary>
/// <param name="Overwrite">"Overwrite Existing Game?" (string 5078).</param>
/// <param name="DescriptionPrompt">"Savegame Description" (string 5079).</param>
/// <param name="DeleteQuestion">"Delete This Game?" (string 5080).</param>
/// <param name="DateFormats">The date's four formats: midnight's hour, noon's, the afternoon's and the morning's (strings 5074 to 5077).</param>
/// <param name="Months">The months' names, January first (strings 6900 to 6911).</param>
// orig: SR_HandleSave_, SR_HandleDelete_, SR_MakeDateString_ (sr_game.c); spokestr[n] is string 5000 + n
// orig: _jindexDEFSTR (d6string.c); the month's name is its entry 3 + the month, the strings from 6900
public sealed record SaveLoadTexts(string Overwrite, string DescriptionPrompt, string DeleteQuestion, IReadOnlyList<string> DateFormats, IReadOnlyList<string> Months)
{
    private const int Midnight = 0, Noon = 1, Afternoon = 2, Morning = 3, HalfDay = 12, Day = 24;
    private const int OverwriteText = 5078, PromptText = 5079, DeleteText = 5080, FirstDateFormat = 5074, DateFormatCount = 4, January = 6900, MonthCount = 12;

    /// <summary>A date as the slot list shows it: "November 15, 2026   3:16 AM".</summary>
    /// <param name="year">The year.</param>
    /// <param name="month">The month, 1 January.</param>
    /// <param name="day">The day of the month.</param>
    /// <param name="hour">The hour, 0 to 23.</param>
    /// <param name="minute">The minute.</param>
    // orig: SR_MakeDateString_ (sr_game.c); as the original behaves: the format by the hour (0 or 24 midnight's, 12 noon's, above 12 the afternoon's with the hour
    // less 12, else the morning's), then the month's name, the day, the year, the hour (not for midnight) and the minute
    public string Date(int year, int month, int day, int hour, int minute)
    {
        var name = Months[month - 1];
        return hour is Midnight or Day ? Text.CFormat.Sprintf(DateFormats[Midnight], name, day, year, minute)
            : hour == HalfDay ? Text.CFormat.Sprintf(DateFormats[Noon], name, day, year, hour, minute)
            : hour > HalfDay ? Text.CFormat.Sprintf(DateFormats[Afternoon], name, day, year, hour - HalfDay, minute)
            : Text.CFormat.Sprintf(DateFormats[Morning], name, day, year, hour, minute);
    }

    /// <summary>The texts from the string table.</summary>
    public static SaveLoadTexts From(Text.StringTable strings) => new(
        strings.Text(OverwriteText), strings.Text(PromptText), strings.Text(DeleteText), [.. Enumerable.Range(FirstDateFormat, DateFormatCount).Select(strings.Text)],
        [.. Enumerable.Range(January, MonthCount).Select(strings.Text)]);
}

/// <summary>The save/load screen's places: its buttons and the seven slots. A replacement layout implements it.</summary>
// new: the door between the screen's rules and its places; the original's places are ClassicSaveLoadLayout
public interface ISaveLoadLayout
{
    /// <summary>The screen's elements as it stands (the save or the resume button by the mode, the slots with their headers).</summary>
    ScreenLayout Build(SaveLoadScreen screen);

    /// <summary>The command and argument under the pointer (a slot's number for <see cref="SaveLoadCommand.Slot"/>), null over nothing.</summary>
    (SaveLoadCommand Command, int Argument)? Pick(ScreenPointer pointer);
}

/// <summary>The original's save/load screen: the exit and save (or resume) buttons at the bottom, the seven slots down the middle.</summary>
// orig: SR_SetMFields_Save_, SR_SetMFields_Restore_ (sr_game.c); s_slotxy: the slots' corners; the buttons' size is the
// pictures' (icquitu.bmp, icsaveu.bmp: 29 x 29), taken from the recorded field table
// tests: SaveLoadScreenTests, the replays (screen trace hook 13)
public sealed class ClassicSaveLoadLayout : ISaveLoadLayout
{
    private const int ButtonY = 338, ButtonSize = 29, ExitX = 105, SaveX = 330, SlotX = 108, SlotWidth = 245, SlotHeight = 36;
    private static ReadOnlySpan<int> SlotY => [32, 75, 118, 161, 204, 247, 291];
    private ScreenLayout _built = ScreenLayout.Empty;

    /// <inheritdoc/>
    public ScreenLayout Build(SaveLoadScreen screen)
    {
        var e = new List<ScreenElement> { Field((int)SaveLoadCommand.Exit, Button(ExitX), "exit", screen.Press[(int)SaveLoadCommand.Exit] > 0) };
        var action = screen.Restore ? SaveLoadCommand.Resume : SaveLoadCommand.Save;
        e.Add(Field((int)action, Button(SaveX), screen.Restore ? "resume" : "save", screen.Press[(int)action] > 0));
        for (var slot = 0; slot < SaveLoadScreen.Slots; slot++)
        {
            var header = screen.SlotHeaders[slot];
            var text = header is null ? "" : $"{header.Description}~{header.Date}";
            e.Add(Field((int)SaveLoadCommand.Slot + slot, new(SlotX, SlotY[slot], SlotX + SlotWidth, SlotY[slot] + SlotHeight), text, slot == screen.State.Slot));
        }
        _built = new ScreenLayout(e);
        return _built;
    }

    /// <inheritdoc/>
    public (SaveLoadCommand Command, int Argument)? Pick(ScreenPointer pointer)
    {
        if (_built.Field(_built.FieldAt(pointer.X, pointer.Y)) is not { } field)
        {
            return null;
        }
        return field.Argument >= (int)SaveLoadCommand.Slot ? (SaveLoadCommand.Slot, field.Argument - (int)SaveLoadCommand.Slot) : ((SaveLoadCommand)field.Argument, 0);
    }

    private static ScreenArea Button(int x) => new(x, ButtonY, x + ButtonSize, ButtonY + ButtonSize);

    // a field: its argument is the original's value; its command is the value plus 1 (a command 0 is no field)
    private static ScreenElement Field(int value, ScreenArea area, string text, bool pressed) => new(value + 1, value, area, ScreenElementKind.Button, text, pressed);
}

/// <summary>What the save/load screen keeps between its openings: the slot last selected (<c>s_curSlot</c>, a static of sr_game.c).</summary>
// orig: _s_curSlot (sr_game.c)
public sealed class SaveLoadState
{
    /// <summary>The selected slot, 0 to 6.</summary>
    public int Slot { get; set; }
}

/// <summary>
/// The save/load screen: the seven slots with their headers; in the save mode a slot is selected and saved into (an existing save is overwritten
/// only after a yes, and a description is asked), in the restore mode a slot is selected and resumed. The yes/no and the description are requests opened inside
/// the click: while one is open, the screen's turns are the request's, and the click's rest runs when it closes. The world runs one frame behind the save screen
/// at its first turn, then stands still (single play).
/// </summary>
// orig: SaveRestore_Display_, SR_DoMouseFieldInput_, SRButtons_Update_, SR_HandleButton_ (sr_game.c)
// orig: SR_HandleSave_, SR_HandleResume_, SR_HandleDelete_, SR_GetDescription_
// orig: Load_GameData_ (sr_game.c)
// as the original behaves
//. Its keys are read and dropped (SR_HandleKeys_ is a bare ret); the drawing (SR_Draw_*) is the host's
// tests: SaveLoadScreenTests, the replays (screen trace hooks 9, 11, 13)
public sealed class SaveLoadScreen
{
    /// <summary>The number of slots.</summary>
    public const int Slots = 7;

    /// <summary>How long a button shows pressed (ms).</summary>
    public const int PressMs = 200;

    /// <summary>The longest description (SR_GetDescription_'s request).</summary>
    public const int DescriptionLength = 0x1C;

    private const int Buttons = 11;
    private readonly ISaveLoadSeams _seams;
    private readonly ISaveLoadLayout _layout;
    private readonly IRequestLayout _requests;
    private readonly SaveLoadTexts _texts;
    private readonly SoundCues? _sounds;
    private Action? _afterRequest;

    /// <summary>The screen opened in a mode, with the slots' headers read.</summary>
    /// <param name="restore">The restore mode (the town's load), else the save mode.</param>
    /// <param name="state">What the screen keeps between openings.</param>
    /// <param name="seams">The slots' files and the clock.</param>
    /// <param name="layout">Where its buttons and slots are.</param>
    /// <param name="requests">Where the requests' buttons are.</param>
    /// <param name="texts">The questions' texts.</param>
    /// <param name="sounds">Where the interface sounds go; none for a screen without sound.</param>
    public SaveLoadScreen(bool restore, SaveLoadState state, ISaveLoadSeams seams, ISaveLoadLayout layout, IRequestLayout requests, SaveLoadTexts texts,
        SoundCues? sounds = null)
    {
        Restore = restore;
        State = state;
        _seams = seams;
        _layout = layout;
        _requests = requests;
        _texts = texts;
        _sounds = sounds;
        for (var slot = 0; slot < Slots; slot++)
        {
            SlotHeaders[slot] = seams.Read(slot);
        }
    }

    /// <summary>The restore mode (<c>s_mode</c> 1), else the save mode (0).</summary>
    public bool Restore { get; }

    /// <summary>What the screen keeps between openings (the selected slot).</summary>
    public SaveLoadState State { get; }

    /// <summary>Each slot's header, null for an empty slot (<c>s_gameData</c>).</summary>
    public SaveSlot?[] SlotHeaders { get; } = new SaveSlot?[Slots];

    /// <summary>Each button's press time left (<c>SROpPress</c>), by its value.</summary>
    public int[] Press { get; } = new int[Buttons];

    /// <summary>What the screen gives back (<c>s_retval</c>): 0 a game was saved or one is to be loaded, else 1 (-1 a save failed).</summary>
    public int Result { get; private set; } = 1;

    /// <summary>The slot to load (<c>gSaveName</c>'s number) after a resume, else -1.</summary>
    public int Chosen { get; private set; } = -1;

    /// <summary>The screen has closed (<c>s_exitFlag</c>).</summary>
    public bool Closed { get; private set; }

    /// <summary>The world's frame runs before this turn (the save mode's first turn).</summary>
    public bool WorldFrameDue => !Restore && _turns == 0;

    /// <summary>The yes/no request open inside a click, or null.</summary>
    public ButtonRequest? Question { get; private set; }

    /// <summary>The text request open inside a click (the description), or null.</summary>
    public TextRequest? Description { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>Called once a turn of the screen itself where the original's screen trace writes its line (the pointer read); null in a game.</summary>
    // new: an observer, no work of the original's
    public Action? InputRead { get; set; }

    private int _turns;

    /// <summary>
    /// One turn: of the request open inside a click, else of the screen (its fields registered, the pointer read, the press timers run down, a click carried
    /// out). The world frame of <see cref="WorldFrameDue"/> is the caller's, before it.
    /// </summary>
    /// <param name="pointer">The pointer as the turn reads it.</param>
    /// <param name="elapsedMs">The frame's milliseconds.</param>
    /// <param name="keys">The keys typed (the description's request reads them; the screen drops them).</param>
    public void Turn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte> keys)
    {
        if (Question is { } question)
        {
            question.Turn(pointer, elapsedMs);
            if (question.Closed)
            {
                Continue();
            }
            return;
        }
        if (Description is { } description)
        {
            description.Turn(pointer, elapsedMs, keys);
            if (description.Closed)
            {
                Continue();
            }
            return;
        }
        _turns++;
        Layout = _layout.Build(this);
        var pick = _layout.Pick(pointer);
        InputRead?.Invoke();
        // SRButtons_Update_: the presses run down
        for (var b = 0; b < Buttons; b++)
        {
            Press[b] = Press[b] > elapsedMs ? Press[b] - elapsedMs : 0;
        }
        if (pointer.Clicked && pick is { } p)
        {
            Click(p.Command, p.Argument);
        }
    }

    // the request inside the click closed: the click's rest
    private void Continue()
    {
        var then = _afterRequest;
        _afterRequest = null;
        then?.Invoke();
    }

    // SR_DoMouseFieldInput_'s cases; SR_HandleButton_ presses the button (a slot's press is 0)
    private void Click(SaveLoadCommand command, int argument)
    {
        // orig: SR_HandleButton_ (sr_game.c); sfxHandle[23] for every field the click reaches (a button or a slot)
        _sounds?.Play(InterfaceSounds.Click);
        switch (command)
        {
            case SaveLoadCommand.Save:
                Press[(int)command] = PressMs;
                SaveSelected();
                break;
            case SaveLoadCommand.Resume:
                Press[(int)command] = PressMs;
                Closed = ResumeSelected();
                break;
            case SaveLoadCommand.Exit:
                Press[(int)command] = PressMs;
                Closed = true;
                break;
            case SaveLoadCommand.Delete:
                Press[(int)command] = PressMs;
                // STAND-IN(SR_HandleDelete_): SR_HandleDelete_'s file removal: the original never registers the delete button; a layout that shows it is asked
                // and nothing is
                // removed
                Ask(_texts.DeleteQuestion, () => { });
                break;
            case SaveLoadCommand.Slot:
                Press[(int)SaveLoadCommand.Slot + argument] = 0;
                State.Slot = argument;
                break;
        }
    }

    // SR_HandleSave_: a full slot is overwritten only after a yes; then the description is asked (an empty slot's starts empty, a full one's from its own); with
    // OK and a text, the game is saved with the date of now, and the slot's header read again from the file written
    private void SaveSelected()
    {
        var slot = State.Slot;
        if (SlotHeaders[slot] is { } header)
        {
            Ask(_texts.Overwrite, () =>
            {
                if (Question!.Answer != 0)
                {
                    Question = null;
                    Describe(slot, header.Description);
                }
            });
            return;
        }
        Describe(slot, "");
    }

    private void Describe(int slot, string start)
    {
        Question = null;
        // orig: SR_GetDescription_ (sr_game.c); sfxHandle[25] when the description's window is drawn
        _sounds?.Play(InterfaceSounds.Ready);
        Description = new TextRequest(_texts.DescriptionPrompt, start, DescriptionLength, _requests, sounds: _sounds);
        _afterRequest = () =>
        {
            var request = Description!;
            Description = null;
            if (request.Answer != 1 || request.Text.Length == 0)
            {
                return;
            }
            Result = _seams.Save(slot, request.Text, _seams.Date());
            SlotHeaders[slot] = _seams.Read(slot);
        };
    }

    // SR_HandleResume_: a full slot is chosen to be loaded (the caller loads it) and the screen closes
    private bool ResumeSelected()
    {
        if (SlotHeaders[State.Slot] is null)
        {
            return false;
        }
        Chosen = State.Slot;
        Result = 0;
        return true;
    }

    private void Ask(string text, Action then)
    {
        Question = new ButtonRequest(text, _requests, _sounds);
        _afterRequest = () =>
        {
            then();
            if (Description is null)
            {
                Question = null;
            }
        };
    }
}
