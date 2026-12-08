namespace WW.Launcher;

// new: when the host shows the launcher, after the reasons in Darklands Restoration's Program.cs (setup or Shift: asked; no game folder: not found; no settings file: first run)
/// <summary>Whether the launcher shows before the game starts, and why. A pure decision: the host reads the facts.</summary>
public static class LauncherPlan
{
    /// <summary>
    /// The reason to show the launcher, or null to start the game at once. Asked (<c>--setup</c>, Shift held) comes first, then a game folder that is
    /// missing or holds no game, then a first start (no settings file); <c>--no-launcher</c> (tests and tools) shows it never.
    /// </summary>
    public static LauncherReason? Reason(bool noLauncher, bool setupAsked, bool shiftHeld, bool gameFolderHoldsGame, bool settingsFileExisted)
    {
        if (noLauncher)
        {
            return null;
        }
        if (setupAsked || shiftHeld)
        {
            return LauncherReason.Asked;
        }
        if (!gameFolderHoldsGame)
        {
            return LauncherReason.GameNotFound;
        }
        return settingsFileExisted ? null : LauncherReason.FirstRun;
    }
}
