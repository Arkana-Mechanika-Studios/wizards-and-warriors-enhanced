namespace WW.HostApi;

/// <summary>
/// A mode hot key that went down this frame, as the player's key map names it (<see cref="FrameInput.HotKey"/>): the steered member takes that mode as if its
/// mode ball were clicked.
/// </summary>
// new: replaces the console commands the original binds to F1 to F6 and Return (hotkey_fight and the others, KeyboardOptions_SetDefaults_, config.c)
public enum WalkHotKey : byte
{
    /// <summary>No hot key.</summary>
    None = 0,

    /// <summary>The fight mode (the original's F1, <c>hotkey_fight</c>).</summary>
    Fight,

    /// <summary>The spell mode (F2, <c>hotkey_spell</c>).</summary>
    Spell,

    /// <summary>The thief's mode (F3, <c>hotkey_thief</c>).</summary>
    Thief,

    /// <summary>The use mode (F4, <c>hotkey_use</c>).</summary>
    Use,

    /// <summary>The talk (Return, <c>hotkey_talk</c>).</summary>
    Talk,

    /// <summary>The carry mode (F5, <c>hotkey_drag</c>).</summary>
    Carry,

    /// <summary>The map (F6, <c>hotkey_orders</c>).</summary>
    Map,
}
