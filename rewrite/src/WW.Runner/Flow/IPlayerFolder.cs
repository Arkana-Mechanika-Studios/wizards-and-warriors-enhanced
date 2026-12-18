using WW.Runner.Walk;

namespace WW.Runner.Flow;

/// <summary>
/// The player's folder the program reads and writes beside the game's files: the save screen's slots, the roster (<c>ROSTER.DAT</c>) and the shops' stock
/// files, as the original keeps them in its own folder. A host gives a folder on disk; a test or the playthrough one in memory.
/// </summary>
// new: the program's files the original opens itself (ROSTER.DAT, the shops' .STK files, save\gameNN.sav), behind one door
public interface IPlayerFolder : ISaveFolder
{
    /// <summary>The slots holding a save, the one written last first (a session's host lists them so, v18d); empty when the folder holds none.</summary>
    IReadOnlyList<int> NewestFirst();

    /// <summary>A file's bytes (the roster, a shop's stock), or null where it was never written.</summary>
    byte[]? ReadFile(string name);

    /// <summary>A file is written whole.</summary>
    void WriteFile(string name, byte[] bytes);
}

/// <summary>The player's folder's newest save.</summary>
// new: no original counterpart
public static class PlayerFolders
{
    /// <summary>The slot written last (the main menu's continue), or null when the folder holds no save.</summary>
    public static int? Newest(this IPlayerFolder folder) => folder.NewestFirst() is [var newest, ..] ? newest : null;
}
