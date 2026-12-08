namespace WW.Content.ExeTables;

/// <summary>Reader of the next-room table of the path code: for each spoke and each room (the open terrain is row 16), which room a way to another room goes through next.</summary>
// orig: _BspLinkList (pathai.c); read by FindBspLinkNav_ (pathai.c)
public static class BspLinkTableReader
{
    private const uint Address = 0x5EB13C;
    private const int Rooms = 17;

    /// <summary>The table up to and including one spoke's rows, as the path code indexes it.</summary>
    public static sbyte[] Read(ExeImage exe, int spoke)
    {
        var bytes = exe.Bytes(Address, (spoke + 1) * Rooms * Rooms);
        var next = new sbyte[bytes.Length];
        for (var i = 0; i < next.Length; i++)
        {
            next[i] = (sbyte)bytes[i];
        }
        return next;
    }
}
