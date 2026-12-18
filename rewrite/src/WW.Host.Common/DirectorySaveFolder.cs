using WW.Runner.Flow;
using WW.Runner.Walk;

namespace WW.Host.Common;

/// <summary>
/// The player's folder on disk: the save screen's slots as files <c>gameNN.sav</c>, as the original's <c>save\gameNN.sav</c>, and the roster's and the
/// shops' files beside them (in <paramref name="workFolder"/>: the saves folder unless that is the original's own, where only the slots go). Each file is
/// written safely (<see cref="SafeFile"/>: a temporary file moved into place, so a crash or a kill mid-write leaves the older file whole); the bytes are the
/// game's, unchanged. Each name is found whatever its case (<see cref="CaseInsensitivePaths"/>, the disk's unless a test gives <paramref name="paths"/>: a <c>SAVE\GAME00.SAV</c> of the original's copy on Linux).
/// </summary>
// new: the host's half of the player's folder; the original opens "save\game%02d.sav" itself (SaveCurrentGame_, SegWrite_ReadSaveGameIHDI_, segwrite.c)
internal sealed class DirectorySaveFolder(string folder, string? workFolder = null, CaseInsensitivePaths? paths = null) : IPlayerFolder
{
    private readonly string _work = workFolder ?? folder;
    private readonly CaseInsensitivePaths _paths = paths ?? CaseInsensitivePaths.Disk;

    /// <inheritdoc/>
    public byte[]? Read(int slot) => ReadPath(PathOf(slot));

    /// <summary>
    /// The picture of the view the host drew when the save screen opened (136 x 111 RGBA rows), laid into the next save written
    /// (<see cref="SavePicture.Laid"/>); null: the save keeps the game's own (black for a new game, the loaded save's otherwise).
    /// </summary>
    public byte[]? ViewPicture { get; set; }

    /// <inheritdoc/>
    /// <remarks>With a <see cref="ViewPicture"/>, the file's picture is the host's (the save parsed into its blocks and written again: the same bytes but it).</remarks>
    // orig: SaveCurrentGame_ (segwrite.c)
    // its SegWrite_WriteWorldViewPicture_ of the save screen's world view, here the host's view drawn into the file the game wrote
    public void Write(int slot, byte[] bytes)
    {
        // the folder is made by SafeFile when it is not there in any case
        if (ViewPicture is { } picture)
        {
            bytes = SavePicture.Laid(bytes, picture);
        }
        SafeFile.Write(_paths.ForWriting(PathOf(slot)), bytes);
    }

    /// <inheritdoc/>
    public DateTime Now => DateTime.Now;

    /// <inheritdoc/>
    /// <remarks>By the files' times of writing; of two written at the same time the lower slot first.</remarks>
    public IReadOnlyList<int> NewestFirst() =>
        [.. Enumerable.Range(0, Runner.Menus.MenuLoadScreen.Slots).Select(s => (Slot: s, File: _paths.FindFile(PathOf(s)))).Where(s => s.File is not null)
            .OrderByDescending(s => File.GetLastWriteTimeUtc(s.File!)).Select(s => s.Slot)];

    /// <inheritdoc/>
    public byte[]? ReadFile(string name) => ReadPath(Path.Combine(_work, name));

    /// <inheritdoc/>
    public void WriteFile(string name, byte[] bytes)
    {
        SafeFile.Write(_paths.ForWriting(Path.Combine(_work, name)), bytes);
    }

    private string PathOf(int slot) => Path.Combine(folder, $"game{slot:00}.sav");

    // the file's bytes, found whatever its case, or null when there is none
    private byte[]? ReadPath(string path) => _paths.FindFile(path) is { } onDisk ? File.ReadAllBytes(onDisk) : null;
}
