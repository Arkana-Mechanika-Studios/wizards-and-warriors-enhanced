namespace WW.HostApi;

/// <summary>
/// Which view the host's pick (<see cref="FrameInput.PickedObjectId"/>) was made in. <see cref="Classic"/> is the original's: what the game's own camera (the party's view)
/// has under the cursor. <see cref="Tactical"/> is a <b>registered difference from the original</b> (the user's decision of 2026-11-14):
/// in the host's overhead and behind-and-above views a click picks what is under the cursor in the view shown, so those views can be played. The rules read the pick
/// the same way whatever its source; a replay feeds the original's recorded pick, and the party's view always picks the classic way.
/// </summary>
// new: no original counterpart; the original picks in its draw routines only, from its one camera (gTargetId: drawTri_, the BSP span routines, Card_FindSelectedModel_)
public enum PickSource : byte
{
    /// <summary>The game's own camera, as the original picks.</summary>
    Classic = 0,

    /// <summary>The host's tactical view (overhead, or behind and above the party).</summary>
    Tactical = 1,
}
