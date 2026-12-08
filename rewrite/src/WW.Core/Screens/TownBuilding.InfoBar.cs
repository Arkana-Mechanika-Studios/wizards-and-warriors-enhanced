namespace WW.Core.Screens;

// Whether the info bar holds the loop's default line (the member's gold, a list's line) while the pointer rests on no field. The building loops draw it
// once (their edi flag: set at the start and by a portrait's or ball's hover, cleared when drawn), and the dialog window drawn whole (SetDialogWindow_'s
// redrawDialogFlag: the building's Init, a scroll of the dialog) paints the bottom bitmap over the bar in the same frame, after the line: on entering a
// building the bar stays empty until the pointer has been on a portrait or a ball (town 2's capture d1_dojo: the pointer resting on the dojo's wall).
// The loop's default line: drawn when esp+0x100 is 0 and edi is not, then DisplayDialogText_; the other buildings' loops alike (the info line spec).
// orig: Deep6BushiDojo_ (towndojo.c); InitDojo_ (towndojo.c) and each building's Init: InitDialogWindow_ (dialog.c)
// orig: SetDialogWindow_ (dialog.c), ClearDialogWindow_ (dialog.c)
// (the latter draws the bottom bitmap whole at 100, 374 while redrawDialogFlag is set: the info bar under it too)
public sealed partial class TownBuilding
{
    /// <summary>
    /// The info bar holds the screen's default line when the pointer is on no portrait, ball, list entry or patient; false from the building's first frame
    /// (its dialog window drawn whole over the bar) until the pointer has been on one of those, and again after the dialog's scroll.
    /// </summary>
    public bool DefaultLineShown { get; private set; }

    // the turn's field read: a field with a hover line of its own sets the loop's flag again, so the default line is drawn when the pointer leaves it
    // new: Tools 2
    private void ReadInfoBar(ScreenElement? field)
    {
        if (field?.Command is (int)BuildingCommand.Member or (int)BuildingCommand.Ball or (int)BuildingCommand.Item or (int)BuildingCommand.Patient)
        {
            DefaultLineShown = true;
        }
    }

    // the dialog window drawn whole by a scroll of the dialog (its SetDialogWindow_): the skull's click sets edi, the default line is drawn and then
    // painted over in the same frame
    // orig: ShopScrollDialog_ (townsmit.c)
    private void WipeInfoBar() => DefaultLineShown = false;
}
