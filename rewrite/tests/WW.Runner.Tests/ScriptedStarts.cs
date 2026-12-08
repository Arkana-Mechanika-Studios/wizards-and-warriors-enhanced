using WW.Runner.Walk;

namespace WW.Runner.Tests;

/// <summary>The walk's start as the window tests' scripts were written for.</summary>
// new: test helper
internal static class ScriptedStarts
{
    /// <summary>
    /// The start with no member ready to fight, as the walk began before it read the save's ready modes (the fixture save has all six in the
    /// fight mode, 21, as the original restores them). These tests' scripts press the fight key to enter the fight mode, so they keep that start.
    /// </summary>
    public static WalkStart WithoutSavedReadyModes(this WalkStart start) => start with { Game = start.Game with { Ready = null } };
}
