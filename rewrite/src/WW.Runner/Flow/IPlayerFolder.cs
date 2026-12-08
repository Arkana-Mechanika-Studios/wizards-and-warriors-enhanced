using WW.Runner.Walk;

namespace WW.Runner.Flow;

/// <summary>
/// The player's folder the program reads and writes beside the game's files: the save screen's slots, the roster (<c>ROSTER.DAT</c>) and the shops' stock
/// files, as the original keeps them in its own folder. A host gives a folder on disk; a test or the playthrough one in memory.
/// </summary>
// new: the program's files the original opens itself (ROSTER.DAT, the shops' .STK files, save\gameNN.sav), behind one door
public interface IPlayerFolder : ISaveFolder
{
    /// <summary>The slot written last (the main menu's continue), or null when the folder holds no save.</summary>
    int? Newest();

    /// <summary>A file's bytes (the roster, a shop's stock), or null where it was never written.</summary>
    byte[]? ReadFile(string name);

    /// <summary>A file is written whole.</summary>
    void WriteFile(string name, byte[] bytes);
}
