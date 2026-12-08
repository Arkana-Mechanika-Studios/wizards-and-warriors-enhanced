using WW.Core.Screens;

namespace WW.Content.Saves;

/// <summary>
/// Reads a save's header for the save/load screen's slot list: the description, the date, each member's name and state, and the 136 x 111
/// picture of the view after them.
/// </summary>
// orig: SegWrite_ReadSaveGameIHDI_ (segwrite.c), SR_Draw_GameBigPic_ (sr_game.c)
// as the original behaves: the header's first word must be 320, its fourth word
// is where the summary starts: 0x50 bytes of description, 0x40 of date, the party's count, then 16 bytes of name and 16 of state for each member
// tests: SaveGameWriterTests
public static class SaveSlotReader
{
    private const int FormatVersion = 320, HeaderBytes = 0x54, SummaryWord = 3;
    private const int DescriptionBytes = 0x50, DateBytes = 0x40, NameBytes = 16, StateBytes = 16, Members = 6;

    /// <summary>The slot picture's size.</summary>
    public const int PictureWidth = 136, PictureHeight = 111;

    /// <summary>A save file's header, or null where the file is not a save of format 320 or is cut short (the original warns and shows the slot empty).</summary>
    public static SaveSlot? Read(ReadOnlyMemory<byte> file)
    {
        if (file.Length < HeaderBytes)
        {
            return null;
        }
        var r = new ByteReader(file, "save header");
        if (r.ReadInt32() != FormatVersion)
        {
            return null;
        }
        r.Seek(SummaryWord * sizeof(int));
        var summary = r.ReadInt32();
        if (summary < HeaderBytes || summary + DescriptionBytes + DateBytes + sizeof(int) > file.Length)
        {
            return null;
        }
        r.Seek(summary);
        var description = r.ReadFixedString(DescriptionBytes);
        var date = r.ReadFixedString(DateBytes);
        var count = r.ReadInt32();
        var members = new List<(string, string)>();
        for (var i = 0; i < Members && i < count && r.Position + NameBytes + StateBytes <= file.Length; i++)
        {
            members.Add((r.ReadFixedString(NameBytes), r.ReadFixedString(StateBytes)));
        }
        // the picture of the view after the members' entries (SR_Draw_GameBigPic_ copies its 111 rows of 272 bytes to the screen); the
        // save has an entry for each member of the party only (SaveCurrentGame_ writes gPartyN of them, SegWrite_ReadSaveGameIHDI_ reads count of them)
        var picture = r.Position;
        var pixels = new ushort[PictureWidth * PictureHeight];
        if (picture + (pixels.Length * sizeof(ushort)) <= file.Length)
        {
            r.Seek(picture);
            for (var i = 0; i < pixels.Length; i++)
            {
                pixels[i] = r.ReadUInt16();
            }
            return new SaveSlot(description, date, members) { Picture = pixels };
        }
        return new SaveSlot(description, date, members);
    }
}
