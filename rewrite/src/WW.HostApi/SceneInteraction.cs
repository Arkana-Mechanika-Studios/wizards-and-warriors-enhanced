namespace WW.HostApi;

/// <summary>Context actions available in strategic view without choosing another tool.</summary>
// new: Keep a drawing host independent of the game's object tags and order codes.
public enum SceneAction : byte
{
    /// <summary>Keep the original click, including tools and doors.</summary>
    None,
    /// <summary>Take an item.</summary>
    Take,
    /// <summary>Inspect a chest.</summary>
    Open,
    /// <summary>Use a switch.</summary>
    Switch,
    /// <summary>Drink from a fountain.</summary>
    Drink,
    /// <summary>Open a conversation with this NPC.</summary>
    Talk,
    /// <summary>Strike this enemy if a weapon fits, otherwise approach within melee reach.</summary>
    Attack,
}

/// <summary>A local approach distance, the game's touch test and the lifetime of the displayed target.</summary>
// new: A reused scene id must never inherit an unfinished interaction.
public readonly record struct SceneInteraction(SceneAction Action, bool Ready, ushort Reach, uint Revision);
