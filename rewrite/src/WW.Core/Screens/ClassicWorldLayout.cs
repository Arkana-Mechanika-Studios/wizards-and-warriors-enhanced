using WW.Core.Text;

namespace WW.Core.Screens;

/// <summary>
/// The original's layout of the world's main screen around the 3D view: the party panel on the right, the options bar at the bottom left, the dialog window's
/// answer lines, the mode balls, the step buttons and the dialog's scroll buttons on the left panel, the repeat buttons of the use mode, the skull. The fields
/// come out in the order and at the places <c>MovementLoop_</c> registers them, which the session replay compares with the original's field table every turn.
/// </summary>
/// <param name="panelFont">The panel's small font (D6FNT47.FNT, font 8): the answers' and the keywords' widths (Font_StrWidth_ over its glyph widths).</param>
/// <param name="newWordFont">The font of a keyword not yet picked (D6FNT53.FNT, font 11); null: the panel's font.</param>
// orig: MovementLoop_ (d6spoke.c); the fields its callees register, in their order: PCUpdateCheck_, OptionMenu_ (d6pc.c),
// orig: ReplyReq_ (d6spoke.c) -> SetReplyButts_ (npc.c), SetModeButtons_, SetRepeatButtons_
// orig: SetDialogSkull_ (d6spoke.c), MoveArrows_ (d6spoke.c) after the answers
// orig: InputKeyStr_ (d6spoke.c)
// orig: LexiReq_ (d6spoke.c), SetLexiButts_ (npc.c)
// the talk registers the same fields with LexiReq_ -> SetLexiButts_ in the answers' place
// orig: DisarmTrapReq_ (d6spoke.c); the trap screen's three buttons in the answers' place
// tests: SessionReplayTests, WorldInterfaceTests
public sealed class ClassicWorldLayout(FontMetrics panelFont, FontMetrics? newWordFont = null) : IWorldLayout
{
    private ScreenLayout _built = ScreenLayout.Empty;

    private static IReadOnlyList<string> ModeNames { get; } = ["fight", "spell", "steal", "use", "talk", "guard", "special", "map"];

    /// <inheritdoc/>
    public ScreenLayout Build(WorldInterface ui)
    {
        var e = new List<ScreenElement>();
        var party = ui.Party;
        for (var place = 0; place < party.Count; place++)
        {
            if (party.InPlay(party.Member(place)))
            {
                e.Add(new((int)WorldCommand.DragMember, place, ClassicInterface.NameBar(place), ScreenElementKind.NameBar));
            }
        }
        for (var place = 0; place < party.Count; place++)
        {
            var member = party.Member(place);
            if (party.InPlay(member))
            {
                e.Add(new((int)WorldCommand.Member, place, ClassicInterface.Portrait(place), ScreenElementKind.Portrait, "", member == ui.Steered));
            }
        }
        for (var slot = 0; slot < WorldInterface.OptionValues.Length; slot++)
        {
            e.Add(new((int)WorldCommand.Option, WorldInterface.OptionValues[slot], ClassicInterface.Option(slot), ScreenElementKind.Button, "", ui.OptionPressed(slot)));
        }
        if (ui.Answers is { } answers)
        {
            Answers(e, answers);
        }
        else if (ui.Talk is { Open: true } talk)
        {
            Keywords(e, talk);
        }
        else if (ui.Trap is { Open: true } trap)
        {
            e.AddRange(Enumerable.Range(0, TrapRequest.Buttons).Select(b => new ScreenElement((int)WorldCommand.TrapButton, b, ClassicInterface.TrapButton(b), ScreenElementKind.Button, "", trap.Pressed(b))));
        }
        ui.Arrows.Register(e, ui.Trap is { Open: true }, ui.DialogSize, ui.Pitch(ui.Steered), ui.ArrowPressed);
        for (var ball = 0; ball < ClassicInterface.ModeBalls.Count; ball++)
        {
            var mode = ClassicInterface.ModeBalls[ball].Mode;
            e.Add(new((int)WorldCommand.Mode, mode, ClassicInterface.ModeBall(ball), ScreenElementKind.Button, ModeNames[mode]));
        }
        for (var button = 0; button < 2; button++)
        {
            // orig: UpdatePCPREVNEXT_ (d6spoke.c); the host's own previous and next member buttons and pressed art
            e.Add(new((int)WorldCommand.StepMember, button, ClassicInterface.Step(button), ScreenElementKind.Button, button == 0 ? "<" : ">", ui.StepPress[button] > 0));
        }
        for (var button = 0; button < 2; button++)
        {
            // orig: SetSCROLLField_ (d6spoke.c); the host's own registration and painting of the scroll controls
            e.Add(new((int)WorldCommand.Scroll, button, ClassicInterface.Scroll(button), ScreenElementKind.Button, "", ui.ScrollPress[button] > 0));
        }
        if (ui.ReadyMode(ui.Steered) is WorldInterface.UseMode or WorldInterface.UseAllMode or WorldInterface.ShopMode)
        {
            for (var button = 0; button < 2; button++)
            {
                e.Add(new((int)WorldCommand.Repeat, button, ClassicInterface.Repeat(button), ScreenElementKind.Button));
            }
        }
        e.Add(new((int)WorldCommand.DialogSkull, 0, ClassicInterface.Skull(ui.DialogSize, ui.DialogScroll), ScreenElementKind.Button));
        _built = new ScreenLayout(e);
        return _built;
    }

    // orig: SetReplyButts_ (npc.c); C: the original numbers them from the reply's scroll (_PCReply +8), which the walk keeps at 0
    private void Answers(List<ScreenElement> e, IReadOnlyList<string> answers)
    {
        const int MostLines = 8;
        for (var line = 0; line < answers.Count && line < MostLines; line++)
        {
            var text = answers[line];
            text = text[..panelFont.StrMax(text, 0, ClassicInterface.AnswerWidth)];
            var width = panelFont.StrWidth(text);
            e.Add(new((int)WorldCommand.Answer, line, ClassicInterface.Answer(line, width), ScreenElementKind.Text, text));
        }
    }

    // the talk's keyword lines, at most eight, each as wide as its text in its font cut to 76 pixels (a word not yet picked in the bold font); their
    // value is the word's number
    // orig: SetLexiButts_ (npc.c); SetMField_(11, 348 + 9 * line, 11 + width + 2, 356 + 9 * line), the text cut by Font_StrMax_(font, 76), font 11
    // for a word below 0, else 8
    private void Keywords(List<ScreenElement> e, TalkRequest talk)
    {
        var lines = talk.Lines;
        for (var line = 0; line < lines.Count; line++)
        {
            var text = System.Text.Encoding.Latin1.GetString(talk.Lexicon.Text(lines[line]));
            var font = lines[line] < 0 ? newWordFont ?? panelFont : panelFont;
            text = text[..font.StrMax(text, 0, ClassicInterface.AnswerWidth)];
            var width = font.StrWidth(text);
            e.Add(new((int)WorldCommand.Keyword, MemberLexicon.KeyOf(lines[line]), ClassicInterface.Answer(line, width), ScreenElementKind.Text, text) { Variant = lines[line] < 0 ? ScreenElement.SecondLook : -1 });
        }
    }

    /// <inheritdoc/>
    public WorldPick Pick(ScreenPointer pointer)
    {
        var number = _built.FieldAt(pointer.X, pointer.Y);
        return _built.Field(number) is { } field ? new WorldPick((WorldCommand)field.Command, field.Argument, number) : default;
    }

    /// <inheritdoc/>
    // orig: MovementLoop_ (d6spoke.c); the test that clears the target: x below 100 or from 540, y below 0 or from 374
    public bool InView(ScreenPointer pointer) =>
        pointer.X >= ClassicInterface.ViewLeft && pointer.X < ClassicInterface.ViewRight && pointer.Y >= 0 && pointer.Y < ClassicInterface.ViewBottom;
}
