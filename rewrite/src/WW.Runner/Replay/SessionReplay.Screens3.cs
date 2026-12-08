using System.Globalization;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Walk;

namespace WW.Runner.Replay;

// new: the screens' replay: the talk's turns inside world frames (hook 8), the requests and the save/load screen between them (hooks 9 to 13), the
// keys a text request read (hook 14), each played through the product's game and compared where the original's line has it
public sealed partial class SessionReplay
{
    private const int TalkHook = 8, YesNoHook = 9, WarningHook = 10, TextHook = 11, SaveLoadHook = 13, KeyHook = 14;

    /// <summary>The talk's parts: the text typed, the word picked, the first line shown, the list's length and words, the member's words, the mode kept aside, the panel.</summary>
    public static string[] TalkParts => ["key", "word", "page", "list", "words", "kept", "panel"];

    /// <summary>A request's or the save/load screen's parts: which screen, the pick, the buttons' places (and values for the save/load screen), its state.</summary>
    public static string[] RequestParts => ["screen", "pick", "layout", "state"];

    private ILookup<int, RecordedScreenTurn> _requestTurns = Array.Empty<RecordedScreenTurn>().ToLookup(t => t.AfterFrame);
    private Dictionary<int, string> _talkKeys = [];
    private readonly HashSet<int> _playedAhead = [];
    private readonly InterfaceComparison _talkComparison = new(TalkParts);
    private readonly InterfaceComparison _requestComparison = new(RequestParts);
    private bool _loadedByProduct;

    /// <summary>Saves the product loaded itself through the hub's load option and the load screen (no seam: its load draws as the original's).</summary>
    public int ProductLoads { get; private set; }

    /// <summary>The player's saved games the replay's game reads and writes: the session's save folder, its writes kept in memory.</summary>
    public ISaveFolder? SaveFolder
    {
        get => _saveFolder;
        init
        {
            _saveFolder = value;
            _game.SaveFolder = value;
        }
    }

    private readonly ISaveFolder? _saveFolder;

    /// <summary>The talk's turns compared.</summary>
    public InterfaceComparison TalkComparison => _talkComparison;

    /// <summary>The requests' and the save/load screen's turns compared.</summary>
    public InterfaceComparison RequestComparison => _requestComparison;

    // the screen trace's lines: the requests' and the screen's by the world frame they follow, the talk's keys by the talk's frame
    private void ReadScreens3(IReadOnlyList<RecordedScreenTurn>? screenTurns)
    {
        var turns = screenTurns ?? [];
        _requestTurns = turns.Where(t => t.Hook is >= YesNoHook and <= KeyHook && !(t.Hook == KeyHook && t.Request("loop") == "8")).ToLookup(t => t.AfterFrame);
        // a talk key is read in the turn of the talk line that follows it
        _talkKeys = [];
        var keys = "";
        foreach (var t in turns)
        {
            if (t.Hook == KeyHook && t.Request("loop") == "8")
            {
                keys += (char)t.Number("mouse");
            }
            else if (t.Hook == TalkHook)
            {
                if (keys.Length > 0)
                {
                    _talkKeys[t.AfterFrame] = keys;
                }
                keys = "";
            }
        }
    }

    // a request's or the save/load screen's line after world frame `after` (the hub's turns are in the same order): a key joins the next turn's keys, a turn is
    // a frame of the product's game
    private void PlayRequestLine(int after, RecordedScreenTurn turn)
    {
        if (!_playedAhead.Add(turn.Turn))
        {
            return;
        }
        if (after == 0)
        {
            // before the walk's first frame (the load screen of the game's start): the product's game does not run there
            return;
        }
        if (turn.Hook == KeyHook)
        {
            _pendingKeys += (char)turn.Number("mouse");
            return;
        }
        PlayRequest(after, turn, _pendingKeys);
        _pendingKeys = "";
    }

    private string _pendingKeys = "";

    // the save mode's first turn runs the status frame behind it: the frame of line `frame`, with the screen's first line's pointer
    private bool PlaysSaveScreenFrame(int frame)
    {
        if (_game.SaveLoad is not { WorldFrameDue: true } || _requestTurns[frame].FirstOrDefault(t => t.Hook == SaveLoadHook) is not { } first)
        {
            return false;
        }
        _playedAhead.Add(first.Turn);
        PlayRequest(frame, first, "");
        return true;
    }

    // one turn of a request or of the save/load screen; RECORDED SEAM "screen pointer" as the hub's
    private void PlayRequest(int after, RecordedScreenTurn turn, string keys)
    {
        var input = _input.For(after, uint.Parse(turn.Values["ms"], CultureInfo.InvariantCulture), turn.TimeMs);
        var recorded = turn.Pointer;
        input = input with
        {
            PressedButtons = 0, MouseX = (short)recorded.X, MouseY = (short)recorded.Y, Pointer = (PointerButtons)(byte)recorded.Buttons, Typed = TypedKeys.Of(keys),
            HotKey = WalkHotKey.None,      // a key typed into a screen is the screen's: the hot keys are bound in the world's loop only
        };
        Count("screen pointer (the cursor and buttons a screen's turn read, from the screen trace)");
        var screen = _game.SaveLoad;
        void Compare(int hook, int pick, ScreenLayout layout, string state, bool values) => _requestComparison.Add(
            [hook.ToString(CultureInfo.InvariantCulture), pick.ToString(CultureInfo.InvariantCulture), Places(layout, values), state],
            [turn.Hook.ToString(CultureInfo.InvariantCulture), turn.Values["mouse"], Places(turn.Values["fields"], turn.Hook == SaveLoadHook), turn.Values["req"]], turn);
        if ((screen?.Question ?? _game.Question) is { } question)
        {
            question.InputRead = () => Compare(YesNoHook, InterfaceComparison.Signed((int)question.LastPick, recorded), question.Layout,
                $"answer={question.Pressed} timer={question.PressLeft} text={Under(question.Text, 160)}", false);
        }
        else if (screen?.Description is { } text)
        {
            text.InputRead = () => Compare(TextHook, InterfaceComparison.Signed((int)text.LastPick, recorded), text.Layout,
                $"text={Under(text.Text, 120)} answer={text.Answer} done={(text.Closed ? 1 : 0)} timer={text.PressLeft}", false);
        }
        else if (screen is not null)
        {
            screen.InputRead = () => Compare(SaveLoadHook, InterfaceComparison.Signed(screen.Layout.FieldAt(recorded.X, recorded.Y), recorded), screen.Layout,
                SaveLoadState(screen), true);
        }
        else
        {
            // the product is not in a request where the original is: the line is counted as differing and the frame is not played
            _requestComparison.Add(["none", "", "", ""], [turn.Hook.ToString(CultureInfo.InvariantCulture), turn.Values["mouse"], "", turn.Values["req"]], turn);
            return;
        }
        _game.Frame(input);
    }

    // the save/load screen's state as the trace writes it: the mode, the slot, the exit flag, what it gives back, each full slot's description
    private static string SaveLoadState(SaveLoadScreen s)
    {
        var text = $"mode={(s.Restore ? 1 : 0)} slot={s.State.Slot} exit={(s.Closed ? 1 : 0)} ret={s.Result}";
        for (var slot = 0; slot < SaveLoadScreen.Slots; slot++)
        {
            if (s.SlotHeaders[slot] is { } header)
            {
                text += $" s{slot}={Under(header.Description, 80)}";
            }
        }
        return text;
    }

    // a talk turn's state as the product has it when the turn reads its input, in the trace's terms
    private string[] TalkState(int member)
    {
        var lexicon = _game.World.Lexicon;
        var controls = _game.World.Controls;
        var talk = _game.Interface.Screen.Talk!;
        var words = _game.World.Inventory.Members[member]?.Words ?? [];
        return
        [
            Under(System.Text.Encoding.Latin1.GetString([.. lexicon.Typed]), 64), lexicon.Selected[member].ToString(CultureInfo.InvariantCulture),
            lexicon.First[member].ToString(CultureInfo.InvariantCulture), $"{lexicon.List.Count}:{string.Join(",", lexicon.List.Take(64))}", string.Join(",", words.Take(64)),
            $"{controls.KeptModes[member]},{controls.KeptData[member]},{controls.KeptTargets[member]}",
            $"{controls.PanelRefresh},{controls.PanelClear},{talk.LastHiLite}",
        ];
    }

    private static string[] TalkState(RecordedScreenTurn turn) =>
    [
        turn.Request("key") ?? "", turn.Request("lex0") ?? "", turn.Request("page") ?? "", $"{turn.Request("lexn")}:{turn.Request("list")}", turn.Request("words") ?? "",
        $"{turn.Request("tmode")},{turn.Request("tdata")},{turn.Request("ttarg")}", $"{turn.Request("refresh")},{turn.Request("clear")},{turn.Request("lasthi")}",
    ];

    // the talk's keys of the frame, and its comparison where the turn reads its input
    private FrameInput TalkTurn(FrameInput input, RecordedScreenTurn turn)
    {
        var member = turn.Number("aop");
        var talk = _game.Interface.Screen;
        var read = talk.InputRead;
        talk.InputRead = () =>
        {
            read?.Invoke();
            _talkComparison.Add(TalkState(member), TalkState(turn), turn);
        };
        return input with { Typed = TypedKeys.Of(_talkKeys.GetValueOrDefault(turn.AfterFrame)) };
    }

    // the talk's and the requests' comparisons for the summary
    private void Screens3Summary(System.Text.StringBuilder text)
    {
        foreach (var (name, comparison) in new[] { ("the talk", _talkComparison), ("the requests and the save/load screen", _requestComparison) })
        {
            if (comparison.Turns == 0)
            {
                continue;
            }
            text.AppendLine($"{name}: {comparison.Turns} turns compared");
            foreach (var report in comparison.Report())
            {
                text.AppendLine(report);
            }
        }
    }

    // RECORDED SEAM "a screen's turns": a screen the product does not have (the options, decision 1) ran its turns over the world after its status frame, each
    // pumping the clock; their number is the pause to the next line in turns of the frame's length, less the next frame's own
    private void PumpScreenPause(RecordedFrame line, uint ms)
    {
        if (line.Number >= _session.Frames.Count || ms == 0)
        {
            return;
        }
        var pause = _session.Frames[line.Number].TimeMs - line.TimeMs;
        _game.ScreenTurns((int)(pause / ms) - 1, ms);
        Count("a screen's turns (a screen not ported pumped the clock: the options)");
    }

    // the product loaded a save through its load screen: the replay's columns read the new world
    private void LoadedByProduct(WW.Core.Composition.WalkWorld world)
    {
        Hook(world);
        _loadedByProduct = true;
        ProductLoads++;
    }

    // a text as the trace writes it: cut, spaces made underscores
    private static string Under(string text, int most) => text.Length > most ? text[..most].Replace(' ', '_') : text.Replace(' ', '_');

    // a field table's places, with or without the values (a request's buttons keep stale values: SetMsgButtFields_ does not set them)
    private static string Places(ScreenLayout layout, bool values) =>
        string.Join(";", layout.Fields.Select(f => $"{f.Area.Left},{f.Area.Top},{f.Area.Right},{f.Area.Bottom}" + (values ? $",{f.Argument}" : "")));

    private static string Places(string fields, bool values) =>
        values ? fields : string.Join(";", fields.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(f => string.Join(",", f.Split(',').Take(4))));
}
