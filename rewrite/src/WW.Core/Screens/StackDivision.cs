using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>The inventory's two stacks while the division window is open.</summary>
// orig: DivvyItem_ (pcinvent.c)
public sealed class StackDivision
{
    private const int Travel = 71, ArrowPress = 300, ButtonPress = 1000, CloseDelay = 300;
    private readonly InventoryItem _source, _copy;
    private readonly short _kind;
    private readonly int _total;
    private readonly int[] _press = new int[4];
    private int? _dragOffset;
    private int _closing;

    /// <summary>Opens the division by copying the whole item into the free slot, clearing its equipped bit, and placing the skull halfway along the rail.</summary>
    // orig: DivvyItem_ (pcinvent.c); initial copy and quantities
    public StackDivision(InventoryItem source, InventoryItem copy)
    {
        _source = source;
        _copy = copy;
        _kind = source.Id;
        _total = source.Charges;
        copy.CopyFrom(source);
        copy.Flags &= unchecked((byte)~InventoryItem.Equipped);
        SetThumb(Travel / 2);
        source.Charges = Left;
        copy.Charges = Right;
    }

    /// <summary>The skull's offset along the track.</summary>
    public int Thumb { get; private set; }
    /// <summary>The count shown on the left.</summary>
    public int Left { get; private set; }
    /// <summary>The count shown on the right.</summary>
    public int Right => _total - Left;
    /// <summary>The arrow, OK and cancel press timers.</summary>
    public IReadOnlyList<int> Press => _press;

    /// <summary>Advances the four button timers and reports whether any expired.</summary>
    // orig: UpdateDivvy_ (pcinvent.c)
    public static bool UpdateButtons(int[] timers, int elapsedMs)
    {
        var expired = false;
        for (var i = 0; i < timers.Length; i++)
        {
            if (timers[i] != 0)
            {
                expired |= timers[i] <= elapsedMs;
                timers[i] = timers[i] > elapsedMs ? timers[i] - elapsedMs : 0;
            }
        }
        return expired;
    }

    /// <summary>Runs a turn of the modal window. Returns true when the closing press finishes.</summary>
    // orig: DivvyItem_ (pcinvent.c); button jump table
    public bool Turn(ScreenPointer pointer, int field, int elapsedMs, SoundCues? sounds)
    {
        if (_dragOffset is { } offset)
        {
            if (pointer.Held)
            {
                SetThumb(pointer.X + offset);
            }
            else
            {
                _dragOffset = null;
            }
            return false;
        }
        UpdateButtons(_press, elapsedMs);
        if (_closing > 0)
        {
            _closing -= elapsedMs;
            return _closing <= 0;
        }
        if (!pointer.Clicked)
        {
            return false;
        }
        switch (field)
        {
            case 0 when Right > 0:
            case 1 when Left > 0:
                sounds?.Play(InterfaceSounds.Click);
                Left += field == 0 ? 1 : -1;
                Thumb = Travel - Left * Travel / _total;
                _press[field] = ArrowPress;
                break;
            case 2:
                _dragOffset = Thumb - pointer.X;
                SetThumb(Thumb);
                break;
            case 3:
            case 4:
                sounds?.Play(InterfaceSounds.Click);
                Finish(cancel: field == 4);
                _press[field - 1] = ButtonPress;
                _closing = CloseDelay;
                break;
        }
        return false;
    }

    private void Finish(bool cancel)
    {
        // A gift can arrive while the window is open. Keep the chosen amount on the right and leave any new items on the left.
        // If a slot changed hands or the combined stack no longer fits, keep both live slots intact.
        var total = (long)_source.Charges + _copy.Charges;
        if (_source.Id != _kind || _copy.Id != _kind || (total != _total && total > Inventory.StackLimit))
        {
            return;
        }
        if (!cancel)
        {
            // OK writes the count even at an end of the rail, where the copy's kind is then cleared.
            _copy.Charges = Right;
        }
        if (cancel || Left == 0 || Right == 0 || Right >= total)
        {
            _source.Charges = (int)total;
            _copy.Id = 0;
        }
        else
        {
            _source.Charges = (int)total - Right;
        }
    }

    // orig: DragDivvySkull_ (pcinvent.c); held mouse, signed multiplication and division
    private void SetThumb(int offset)
    {
        Thumb = Math.Clamp(offset, 0, Travel);
        Left = Math.Clamp(_total - (_total + 1) * Thumb / Travel, 0, _total);
    }
}
