using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace WW.Workshop;

/// <summary>A dialog's frame: its title, its words, its content and its buttons at the foot; closed with the answer of the button pressed.</summary>
// new: Darklands Restoration's QuestionDialog and NameDialog (the same author's, GPL-3.0; rewrite/PROVENANCE.md), as one frame
internal class WorkshopDialog : Window
{
    private readonly StackPanel _buttons = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };

    /// <summary>A dialog titled <paramref name="title"/> holding <paramref name="body"/>.</summary>
    protected WorkshopDialog(string title, Control body, double width = 520)
    {
        Title = title;
        Width = width;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Icon = WorkshopTheme.Icon();
        FontFamily = WorkshopTheme.UiFont;
        FontSize = 13;
        Background = WorkshopTheme.Brush(WorkshopTheme.Side);
        Foreground = WorkshopTheme.Brush(WorkshopTheme.Text);
        Content = new StackPanel { Margin = new Thickness(24, 20), Spacing = 16, Children = { WorkshopTheme.Heading(title, 17), body, _buttons } };
    }

    /// <summary>Adds a button that closes the dialog with <paramref name="answer"/> (the first added is the default, Enter).</summary>
    protected void Answer(string text, bool answer, bool primary = false)
    {
        void Click()
        {
            if (!answer || Accept())
            {
                Close(answer);
            }
        }
        var button = primary ? WorkshopTheme.Primary(text, Click) : WorkshopTheme.Plain(text, Click);
        button.IsDefault = primary;
        button.IsCancel = !answer;
        _buttons.Children.Add(button);
    }

    /// <summary>Adds a button at the end that runs <paramref name="click"/> (which may close the dialog).</summary>
    protected void AddButton(string text, Action click, bool primary = false) =>
        _buttons.Children.Add(primary ? WorkshopTheme.Primary(text, click) : WorkshopTheme.Plain(text, click));

    /// <summary>Whether the dialog may close with a yes (a dialog that checks what was given says why not, and stays).</summary>
    protected virtual bool Accept() => true;

    /// <summary>Adds a button that runs <paramref name="click"/> and leaves the dialog open.</summary>
    protected void Action(string text, Action click) => _buttons.Children.Insert(0, WorkshopTheme.Plain(text, click));
}

/// <summary>A question with two answers: yes (true) or no (false).</summary>
// new: Darklands Restoration's Darklands.Workshop.QuestionDialog
internal sealed class QuestionDialog : WorkshopDialog
{
    /// <summary>The question <paramref name="words"/>, answered <paramref name="yes"/> or <paramref name="no"/>.</summary>
    public QuestionDialog(string title, string words, string yes, string no)
        : base(title, WorkshopTheme.Note(words, 13))
    {
        Answer(no, false);
        Answer(yes, true, primary: true);
    }
}

/// <summary>A question with several answers besides Cancel: the number of the one chosen, or -1 (Cancel, or the dialog closed).</summary>
// new: not in Darklands Restoration's Workshop; the choices a new pack has when the game's program is not found
internal sealed class ChoiceDialog : WorkshopDialog
{
    private int _chosen = -1;

    /// <summary>The question <paramref name="words"/>, answered by one of <paramref name="choices"/> (the last one the primary) or Cancel.</summary>
    public ChoiceDialog(string title, string words, params string[] choices)
        : base(title, WorkshopTheme.Note(words, 13), 600)
    {
        Answer("Cancel", false);
        for (var i = 0; i < choices.Length; i++)
        {
            var chosen = i;
            AddButton(choices[i], () =>
            {
                _chosen = chosen;
                Close(true);
            }, primary: i == choices.Length - 1);
        }
    }

    /// <summary>The number of the answer chosen, or -1.</summary>
    public async Task<int> Ask(Window owner) => await ShowDialog<bool>(owner) ? _chosen : -1;
}

/// <summary>A text to give: a line, or several (the pack's notes for translators and AI); null when cancelled.</summary>
// new: Darklands Restoration's NameDialog and NotesDialog, as one
internal sealed class TextDialog : WorkshopDialog
{
    private readonly TextBox _box;

    private TextDialog(string title, string words, TextBox box)
        : base(title, new StackPanel { Spacing = 8, Children = { WorkshopTheme.Note(words, 13), box } })
    {
        _box = box;
        Answer("Cancel", false);
        Answer("OK", true, primary: true);
        Opened += (_, _) => _box.Focus();
    }

    /// <summary>The dialog with <paramref name="text"/> to change; several lines when <paramref name="lines"/>.</summary>
    public TextDialog(string title, string words, string? text, bool lines = false)
        : this(title, words, new TextBox { Text = text ?? "", AcceptsReturn = lines, TextWrapping = lines ? Avalonia.Media.TextWrapping.Wrap : Avalonia.Media.TextWrapping.NoWrap,
            MinHeight = lines ? 140 : 0 })
    {
    }

    /// <summary>The text given, or null when cancelled.</summary>
    public async Task<string?> Ask(Window owner) => await ShowDialog<bool>(owner) ? _box.Text ?? "" : null;
}
