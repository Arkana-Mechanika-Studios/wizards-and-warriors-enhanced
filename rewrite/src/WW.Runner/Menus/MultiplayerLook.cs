namespace WW.Runner.Menus;

/// <summary>
/// The multiplayer screens' looks for a skin: the picture set each screen's frame carries (its backdrop) and the look of each text element (its argument),
/// so that a skin draws the wizard over the shipped <c>MPC.BMP</c>, the game room's panels and a notice in the game's request box. Our other menus keep set 0.
/// </summary>
// new: the original's wizard drew wolai/mpmain/multiplayer01.bmp (DrawCommonScreenElements_), not shipped; the shipped MPC.BMP is that picture by its places
public static class MultiplayerLook
{
    /// <summary>The wizard's pages (the multiplayer picture behind them).</summary>
    public const int WizardSet = 1;

    /// <summary>The game room.</summary>
    public const int RoomSet = 2;

    /// <summary>A wait or a warning (the game's request box over the multiplayer picture).</summary>
    public const int NoticeSet = 3;

    /// <summary>A page's or the room's title (over the right column).</summary>
    public const int Title = 0;

    /// <summary>A help block or a notice's line (the request's gold).</summary>
    public const int Help = 1;

    /// <summary>A line of a list or a value (the session's players, the chat's lines, a town's name).</summary>
    public const int Line = 2;

    /// <summary>A heading over a group of the room's buttons (Safeguard, Start town).</summary>
    public const int Heading = 3;

    /// <summary>A framed panel the room's parts stand in (no text).</summary>
    public const int Panel = 4;

    /// <summary>A player's name in the room.</summary>
    public const int Name = 5;

    /// <summary>A slider's track.</summary>
    public const int Track = 6;

    /// <summary>A player not ready yet (the shipped NOTREADY.BMP).</summary>
    public const int NotReady = 7;

    /// <summary>A player's state under its name (host, ready).</summary>
    public const int State = 8;

    /// <summary>The frame around a player's portrait (pressed: this player's own).</summary>
    public const int PortraitFrame = 9;
}
