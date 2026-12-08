namespace WW.Runner.Walk;

/// <summary>
/// The player's saved games as the host keeps them: seven slots of bytes, and the host's clock for a save's date. The game reads and writes no file
/// of its own; a host gives it this (a folder of <c>gameNN.sav</c> files, or memory in a test).
/// </summary>
// new: replaces the original's fopen of "save\gameNN.sav" (SaveCurrentGame_, SegWrite_ReadSaveGameIHDI_, segwrite.c) and its local time (SR_MakeDateString_, sr_game.c)
public interface ISaveFolder
{
    /// <summary>The bytes of a slot's save (0 to 6), or null where the slot is empty.</summary>
    byte[]? Read(int slot);

    /// <summary>A slot's save is written whole.</summary>
    void Write(int slot, byte[] bytes);

    /// <summary>The local date and time of now.</summary>
    DateTime Now { get; }
}
