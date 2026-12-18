using WW.Core.Screens;
using static WW.Runner.Menus.MultiplayerWords;

namespace WW.Runner.Menus;

// new: The session wizard's text fields and choices share the right-hand panel.
public sealed partial class SessionWizard
{
    // a query page's box (its text, a password's as asterisks, and the caret) and the remembered entries under it
    private void Query(List<ScreenElement> elements)
    {
        var password = Page is WizardPage.HostPassword or WizardPage.JoinPassword or WizardPage.RecoveryCode;
        var masked = password ? new string('\u2022', _box.Length) : _box;
        if (Page == WizardPage.RecoveryCode) masked = $"{new string('•', Math.Min(8, _box.Length))} {_box.Count(char.IsAsciiHexDigit)}/32";
        // a password's box argument 1 (a skin writes its asterisks larger)
        if (Page == WizardPage.SessionName && masked.Length > 23) masked = "..." + masked[^20..];
        elements.Add(Button(MenuCommand.None, password ? 1 : 0, ColumnLeft, BoxTop, ColumnRight, BoxTop + RowStep - 2, masked + "_", pressed: true) with { Kind = ScreenElementKind.NameBar });
        var remembered = Remembered(Page);
        for (var i = 0; i < remembered.Count; i++)
        {
            var top = BoxTop + ((i + 1) * RowStep) + 6;
            elements.Add(Button(MenuCommand.Pick, i, ColumnLeft, top, ColumnRight, top + RowStep - 2, Page == WizardPage.SessionName ? RowLabel(remembered[i]) : remembered[i]));
        }
    }

    // a list page's entries in their frame (the session list's frame holds its six rows), INFO on the session list; the help of the entry selected (or the
    // search's line while the list is empty), null when the page's own help stays
    private string? List(List<ScreenElement> elements)
    {
        var entries = Entries();
        var selected = Page == WizardPage.Sessions ? _chosen : _selected;
        var rows = Page == WizardPage.Sessions ? MostSessions : entries.Count;
        var step = Page is WizardPage.Saves or WizardPage.Campaigns ? SaveRowStep : RowStep;
        elements.Add(Text(ColumnLeft - 2, BoxTop - 2, ColumnRight + 2, BoxTop + (rows * step), "", MultiplayerLook.Panel));
        for (var i = 0; i < entries.Count; i++)
        {
            var top = BoxTop + (i * step);
            var text = entries[i].Text;
            if (Page == WizardPage.Sessions) text = RowLabel(text);
            elements.Add(Button(MenuCommand.Pick, i, ColumnLeft, top, ColumnRight, top + step - 2, text, i == selected));
        }
        if (Page == WizardPage.Sessions && Chosen is not null)
        {
            elements.Add(Button(MenuCommand.Info, 0, 300, 350, 383, 368, _words.Game(6112)));
        }
        return selected >= 0 && selected < entries.Count ? entries[selected].Help : Page == WizardPage.Sessions ? _words["mp.wizard.searching"] : null;
    }
}
