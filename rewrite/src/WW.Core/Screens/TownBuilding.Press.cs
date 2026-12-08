using WW.Core.Sound;

namespace WW.Core.Screens;

// A building's list fields shown pressed for a moment after their click: a page arrow that turned the page (PressARROWButt_: its DOWN picture, 200 ms, then
// UP), a guild's role or training entry (PressROLEREQButt_: the field lit, 200 ms, then plain); and the press's click of a list's entry.
// orig: PressARROWButt_, DrawARROWButt_, UpdateARROWButt_, PressROLEREQButt_ (townsmit.c)
public sealed partial class TownBuilding
{
    private ScreenLayout _built = ScreenLayout.Empty;
    private (BuildingCommand Command, int Argument, int LeftMs)? _press;
    private bool _itemDone;                 // this turn's list entry was acted on (ItemPressed with true)

    /// <summary>A list's entry was acted on (bought, sold, repaired, identified, deposited, withdrawn, chosen or enchanted): the press's click, true passed on.</summary>
    // orig: PressITEMREQButt_ (townsmit.c); its sfxHandle[23]; the buy and sell loops call it only when the item's operation answered non-zero
    public bool ItemPressed(bool done = true)
    {
        if (done)
        {
            _sounds?.Play(InterfaceSounds.Click);
        }
        _itemDone |= done;
        return done;
    }

    // the turn's click on an arrow that turned the page, or on a guild's list entry that was acted on (the guilds' loops press it only then), shows that
    // field pressed for PressMs; the time runs down each turn
    private void Pressing(ScreenPointer pointer, int pageBefore, int elapsedMs)
    {
        var done = _itemDone;
        _itemDone = false;
        _press = _press is { } p && p.LeftMs > elapsedMs ? p with { LeftMs = p.LeftMs - elapsedMs } : null;
        if (!pointer.Clicked || _built.Field(LastField) is not { } field)
        {
            return;
        }
        var command = (BuildingCommand)field.Command;
        var pressed = (command == BuildingCommand.Arrow && Page != pageBefore)
            || (command == BuildingCommand.Item && done && Rules is GuildRolesScreen or GuildTrainingScreen);
        _press = pressed ? (command, field.Argument, PressMs) : _press;
    }

    // the layout with the field pressed a moment ago shown pressed
    private ScreenLayout Shown(ScreenLayout layout)
    {
        if (Dialog.Active)
        {
            return new ScreenLayout([.. layout.Elements.Select(e => e.Command == (int)BuildingCommand.DialogSkull
                ? e with { Area = ClassicInterface.Skull(1, Dialog.Pixels), Inert = true } : e with { Inert = true })]);
        }
        return _press is not { } p ? layout : new ScreenLayout([.. layout.Elements.Select(e => e.Command == (int)p.Command && e.Argument == p.Argument ? e with { Pressed = true } : e)]);
    }
}
