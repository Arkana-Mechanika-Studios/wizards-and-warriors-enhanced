using WW.Core.RuleSets;

namespace WW.Runner.Menus;

/// <summary>What the settings' "Rules for this game" asks of the game being played (<see cref="SettingsMenu"/>).</summary>
// new: not in the original; the rules of a running game
public interface IGameRules
{
    /// <summary>The rules the game plays with now.</summary>
    GameRules Rules { get; }

    /// <summary>Why the rules cannot be switched now (a fight, no free save slot, outside the world), or null when they can; in a translation's words (null: English).</summary>
    string? RulesRefusal(MenuTexts? texts = null);

    /// <summary>
    /// Switches the game to <paramref name="preset"/>: a copy of the game as it is kept first (<c>saves/rules-copies</c>), then the game is saved with the new
    /// rules as a new slot and goes on from it. Returns the line for the player (where it was saved, or why it was not switched), in a translation's words
    /// (null: English).
    /// </summary>
    string SwitchRules(RulePreset preset, MenuTexts? texts = null);
}
