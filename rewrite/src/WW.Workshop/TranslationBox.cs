using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using WW.Workshop.Text;

namespace WW.Workshop;

/// <summary>A chip in a text: where it starts, how long it is as written, and its part.</summary>
/// <param name="Start">Its first character's place in the text.</param>
/// <param name="Length">Its length as written.</param>
/// <param name="Token">The part it is (its kind and text).</param>
// new: a chip's place in the translation box
internal readonly record struct ChipSpan(int Start, int Length, TextToken Token)
{
    /// <summary>The place just after it.</summary>
    public int End => Start + Length;
}

/// <summary>
/// The translation box: a text editor (AvaloniaEdit) whose breaks and Fluent placeables show as coloured chips (breaks grey, arguments green, pack variables
/// and choices blue, literals gold). A chip of one line is one inline piece: the cursor steps over it, typing never lands inside it, Backspace and Delete
/// take it whole, and a selection that cuts one leaves it whole. A choice (<c>{ $n -&gt; … }</c>) holds the translator's words: it is coloured, not made
/// one piece. What the box holds is the pack's text exactly as written.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.TranslationBox (the same author's, GPL-3.0; rewrite/PROVENANCE.md): its editor, colours and focus
// border; the chips as inline pieces that cannot be broken are added here (its hot keys and Tab rows are not this game's)
internal sealed class TranslationBox : Border
{
    private readonly TextEditor _editor = new()
    {
        FontFamily = WorkshopTheme.UiFont,
        FontSize = 14,
        WordWrap = true,
        ShowLineNumbers = false,
        Background = WorkshopTheme.Brush(WorkshopTheme.Surface),
        Foreground = WorkshopTheme.Brush(WorkshopTheme.Text),
        Padding = new Thickness(10, 8),
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
    };

    private readonly ChipGuard _guard;
    private bool _readOnly;

    /// <summary>A box to type in, or one only to read (the English) when <paramref name="readOnly"/>.</summary>
    public TranslationBox(bool readOnly = false)
    {
        _guard = new ChipGuard(_editor.Document);
        Child = _editor;
        Background = WorkshopTheme.Brush(WorkshopTheme.Surface);
        BorderBrush = WorkshopTheme.Brush(readOnly ? WorkshopTheme.Surface : WorkshopTheme.Line2);
        BorderThickness = new Thickness(1);
        CornerRadius = new CornerRadius(6);
        ClipToBounds = true;
        _editor.TextArea.TextView.LineTransformers.Add(new ChipColours());
        _editor.TextArea.TextView.ElementGenerators.Add(new ChipElements());
        _editor.TextArea.SelectionBrush = WorkshopTheme.Brush(WorkshopTheme.Alpha(WorkshopTheme.Accent, 0x70));
        _editor.TextArea.SelectionCornerRadius = 2;
        _editor.TextArea.Caret.CaretBrush = WorkshopTheme.Brush(WorkshopTheme.Text);
        _editor.TextChanged += (_, _) => TextChanged?.Invoke(this, EventArgs.Empty);
        // the cursor never rests inside a chip: it goes to the chip's nearer edge
        _editor.TextArea.Caret.PositionChanged += (_, _) => Snap();
        ReadOnly = readOnly;
        // the editor's text area marks its focus events handled: heard here all the same
        AddHandler(GotFocusEvent, (_, _) => Focused(true), RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(LostFocusEvent, (_, _) => Focused(false), RoutingStrategies.Bubble, handledEventsToo: true);
    }

    /// <summary>The text changed (typed, or set).</summary>
    public event EventHandler? TextChanged;

    /// <summary>The text exactly as written.</summary>
    public string Text
    {
        get => _editor.Text;
        set => _editor.Text = value ?? "";
    }

    /// <summary>Where the cursor is (never inside a chip).</summary>
    public int CaretIndex
    {
        get => _editor.CaretOffset;
        set
        {
            _editor.CaretOffset = Math.Clamp(value, 0, _editor.Document.TextLength);
            Snap();
        }
    }

    /// <summary>Whether the box is only to read (the English): no cursor typing, no border of its own.</summary>
    public bool ReadOnly
    {
        get => _readOnly;
        set
        {
            _readOnly = value;
            _editor.IsReadOnly = value;
            if (!value)
            {
                // after IsReadOnly, which sets a provider of its own
                _editor.TextArea.ReadOnlySectionProvider = _guard;
            }
        }
    }

    /// <summary>What may be typed or deleted where (the tests ask it).</summary>
    internal IReadOnlySectionProvider Guard => _guard;

    /// <summary>The chips of the text as it is.</summary>
    internal IReadOnlyList<ChipSpan> Chips => ChipsOf(Text);

    /// <summary>Puts the cursor in the box.</summary>
    public void FocusText() => _editor.TextArea.Focus();

    /// <summary>Puts <paramref name="chip"/> at the cursor (over the selection), the cursor after it.</summary>
    public void Insert(string chip)
    {
        ArgumentNullException.ThrowIfNull(chip);
        var selection = _editor.TextArea.Selection;
        if (!selection.IsEmpty)
        {
            selection.ReplaceSelectionWithText(chip);
            return;
        }
        var at = _editor.CaretOffset;
        _editor.Document.Insert(at, chip);
        _editor.CaretOffset = at + chip.Length;
    }

    /// <summary>
    /// The chips of <paramref name="text"/> that are one piece: every break and placeable of one line but a choice (its forms are the translator's
    /// words), with their places.
    /// </summary>
    public static IReadOnlyList<ChipSpan> ChipsOf(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var chips = new List<ChipSpan>();
        var at = 0;
        foreach (var token in TextTokens.Split(text))
        {
            if (token.Kind != TokenKind.Words && !token.Text.Contains('\n', StringComparison.Ordinal) && !IsChoice(token))
            {
                chips.Add(new ChipSpan(at, token.Text.Length, token));
            }
            at += token.Text.Length;
        }
        return chips;
    }

    /// <summary>The colour of a chip.</summary>
    public static Color ColourOf(TextToken token)
    {
        var inner = token.Text.Length > 1 ? token.Text[1..].TrimStart() : "";
        return token.Kind == TokenKind.Tag ? WorkshopTheme.ChipBreak
            : inner.StartsWith('"') ? WorkshopTheme.ChipLiteral
            : inner.StartsWith('-') || IsChoice(token) ? WorkshopTheme.ChipOption
            : WorkshopTheme.ChipName;
    }

    /// <summary>A chip's label: an argument or a variable by its name (<c>$arg0</c>, <c>-hero</c>), a literal quoted, a break as written.</summary>
    public static string LabelOf(TextToken token) =>
        token.Kind == TokenKind.Placeable && !IsChoice(token) ? token.Text.Trim('{', '}').Trim() : token.Text;

    /// <summary>A chip drawn: its label in its colour on a tint of it, rounded; the whole chip as written in its tip.</summary>
    public static Border ChipFace(TextToken token, double size = 12.5)
    {
        var colour = ColourOf(token);
        var face = new Border
        {
            Background = WorkshopTheme.Brush(WorkshopTheme.Alpha(colour, 0x22)),
            BorderBrush = WorkshopTheme.Brush(WorkshopTheme.Alpha(colour, 0x66)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(4),
            Padding = new Thickness(5, 0),
            Margin = new Thickness(1, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock { Text = LabelOf(token), FontSize = size, FontWeight = FontWeight.Medium, Foreground = WorkshopTheme.Brush(colour) },
        };
        ToolTip.SetTip(face, token.Text);
        return face;
    }

    // a choice: { $n -> [one] … *[other] … }
    private static bool IsChoice(TextToken token) => token.Kind == TokenKind.Placeable && token.Text.Contains("->", StringComparison.Ordinal);

    // the chip of one piece that offset falls strictly inside (its line's chips), or null
    private static ChipSpan? Inside(TextDocument document, int offset)
    {
        if (offset <= 0 || offset >= document.TextLength)
        {
            return null;
        }
        var line = document.GetLineByOffset(offset);
        foreach (var chip in ChipsOf(document.GetText(line)))
        {
            if (line.Offset + chip.Start < offset && offset < line.Offset + chip.End)
            {
                return chip with { Start = line.Offset + chip.Start };
            }
        }
        return null;
    }

    // the cursor inside a chip: to its nearer edge
    private void Snap()
    {
        var offset = _editor.CaretOffset;
        if (Inside(_editor.Document, offset) is { } chip)
        {
            _editor.CaretOffset = offset - chip.Start <= chip.End - offset ? chip.Start : chip.End;
        }
    }

    // the border in the accent while the cursor is in the box
    private void Focused(bool focused)
    {
        if (!_readOnly)
        {
            BorderBrush = WorkshopTheme.Brush(focused ? WorkshopTheme.Accent : WorkshopTheme.Line2);
        }
    }

    // nothing typed inside a chip; a deletion that cuts a chip leaves it whole
    // new: Darklands Restoration's TranslationBox guard (the same author's, GPL-3.0; rewrite/PROVENANCE.md)
    private sealed class ChipGuard(TextDocument document) : IReadOnlySectionProvider
    {
        public bool CanInsert(int offset) => Inside(document, offset) is null;

        public IEnumerable<ISegment> GetDeletableSegments(ISegment segment)
        {
            var start = Inside(document, segment.Offset) is { } first ? first.End : segment.Offset;
            var end = Inside(document, segment.EndOffset) is { } last ? last.Start : segment.EndOffset;
            return end > start ? [new TextSegment { StartOffset = start, EndOffset = end }] : [];
        }
    }

    // each line's chips in their colours (a choice too, which is not one piece; the pieces are drawn by ChipElements)
    // new: Darklands Restoration's TranslationBox colouring
    private sealed class ChipColours : DocumentColorizingTransformer
    {
        protected override void ColorizeLine(DocumentLine line)
        {
            var at = line.Offset;
            foreach (var token in TextTokens.Split(CurrentContext.Document.GetText(line)))
            {
                if (token.Kind != TokenKind.Words)
                {
                    var brush = WorkshopTheme.Brush(ColourOf(token));
                    ChangeLinePart(at, at + token.Text.Length, element => element.TextRunProperties.SetForegroundBrush(brush));
                }
                at += token.Text.Length;
            }
        }
    }

    // each chip of one piece drawn as its face: one element the cursor steps over
    // new: Darklands Restoration's TranslationBox chip elements
    private sealed class ChipElements : VisualLineElementGenerator
    {
        public override int GetFirstInterestedOffset(int startOffset) => Next(startOffset) is { } chip ? chip.Start : -1;

        public override VisualLineElement? ConstructElement(int offset) =>
            Next(offset) is { } chip && chip.Start == offset ? new InlineObjectElement(chip.Length, ChipFace(chip.Token)) : null;

        // the first chip of the line at or after offset (document places), or null
        private ChipSpan? Next(int offset)
        {
            var document = CurrentContext.Document;
            var line = document.GetLineByOffset(offset);
            foreach (var chip in ChipsOf(document.GetText(line)))
            {
                if (line.Offset + chip.Start >= offset)
                {
                    return chip with { Start = line.Offset + chip.Start };
                }
            }
            return null;
        }
    }
}
