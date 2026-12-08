using WW.Core.Sound;

namespace WW.Core.Screens;

// new: the world interface's held portrait and held skull, and the mode ball's click
public sealed partial class WorldInterface
{
    /// <summary>The held portrait.</summary>
    public PartyDrag PartyDrag { get; } = new();

    /// <summary>The skull is clicked: the dialog window opens to ten lines and scrolls while the button is held.</summary>
    // orig: ScrollDialog_ (d6spoke.c)
    // the window opens to ten lines, then the loop runs while the button is held
    public void BeginDialogDrag(ScreenPointer pointer)
    {
        if (pointer.Clicked && pointer.Held)
        {
            DialogSize = 1;
            Drag.Begin(pointer.Y, trap: false);
        }
    }

    // a turn of a held portrait's or skull's loop; false when nothing is held
    // orig: DragPC_, ScrollDialog_ (d6spoke.c)
    // the loop's own frame, then the drop: nothing else in the interface runs meanwhile
    private bool HeldTurn(ScreenPointer pointer, int elapsedMs)
    {
        if (!PartyDrag.Active && !Drag.Active)
        {
            return false;
        }
        ViewClick = false;
        CountDown(_optionPress, elapsedMs);
        LastPointer = pointer;
        if (PartyDrag.Active && !PartyDrag.Move(pointer))
        {
            var to = PartyDrag.Drop(_party.Count);
            if (to != PartyDrag.From)
            {
                _seams.MoveMember(PartyDrag.From, to);
            }
        }
        else if (Drag.Active)
        {
            Drag.Move(pointer);
            DialogSize = Drag.Active ? DialogSize : 0;
        }
        Layout = WithOutlines(_layout.Build(this));
        return true;
    }

    // orig: PCPartyBox_ (d6pc.c)
    // the two outlines of a party box (100 x 80) at the panel's column while a portrait is held, shown and not fields
    private ScreenLayout WithOutlines(ScreenLayout built)
    {
        if (!PartyDrag.Active)
        {
            return built;
        }
        ScreenElement Outline(WorldCommand command, int top) => new((int)command, 0, new ScreenArea(PanelLeft, top, PanelLeft + PartyBoxWidth - 1, top + PartyDrag.BoxHeight - 1),
            ScreenElementKind.Text) { Inert = true };
        return new ScreenLayout([.. built.Elements, Outline(WorldCommand.DragTarget, PartyDrag.Box * PartyDrag.BoxHeight), Outline(WorldCommand.DragHolder, PartyDrag.Y)]);
    }

    private const int PanelLeft = 540, PartyBoxWidth = 100;

    // a mode ball's click: the mode when the member may take it, else the refusal
    private void ModeClick(WorldPick pick, bool clicked)
    {
        if (clicked)
        {
            var ok = pick.Argument != SpellBall || _party.HasSorcery(Steered);
            if (_party.Transformed(Steered))
            {
                ok = false;
            }
            if (ok)
            {
                // orig: MovementLoop_ (d6spoke.c); sfxHandle[23] when a mode ball is clicked and the member may take it
                _sounds?.Play(InterfaceSounds.Click);
                _seams.Mode(Steered, pick.Argument);
            }
            else
            {
                _seams.Refuse();
            }
        }
    }
}
