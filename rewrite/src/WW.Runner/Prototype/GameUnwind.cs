namespace WW.Runner.Prototype;

/// <summary>
/// PROTOTYPE. Quit: unwinds every screen on the game stack to the top loop, which ends the game. Idea from the user's Darklands
/// restoration (QuitGameException); written new here.
/// </summary>
/// <remarks>The original exits by flags instead and runs each loop's tail code on the way out: see the project's design notes</remarks>
// new: replaces the exit by flag of the original (gGameState = 15 in ExecSystemOption_, gEndDeep6 = 1 in CheckW95MsgOnly_)
public sealed class QuitGameException() : Exception("quit the game");

/// <summary>PROTOTYPE. Load: unwinds every screen to the top loop, which restores <see cref="Slot"/> and plays again.</summary>
/// <param name="slot">The save slot to load.</param>
// new: replaces the original's restart of the spoke after a restore (PlayDeep6_ state 9 calling Deep6Spoke_ with gSaveName)
public sealed class LoadGameException(int slot) : Exception($"load slot {slot}")
{
    /// <summary>The save slot to load.</summary>
    public int Slot { get; } = slot;
}
