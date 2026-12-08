using WW.Core;

namespace WW.Content.Objects;

/// <summary>What an object list record places. The letter is the first byte of the 64-byte record.</summary>
// orig: LoadTerrainObjects_ (scenload.c), LoadStaticObjects_ (scenload.c), LoadTerrainNavPnts_ (scenload.c)
// orig: LoadBspObjects_ (scenload.c)
public enum ObjectKind
{
    /// <summary>An empty slot (first byte NUL, or the ASCII digit zero in .TOL files); the slot still counts as a world tag.</summary>
    Deleted,

    /// <summary>'P': a prop (scenery or machine) from the prop table.</summary>
    Prop,

    /// <summary>'M': a monster from the monster table.</summary>
    Monster,

    /// <summary>'I': an item lying in the world, from the item table.</summary>
    Item,

    /// <summary>'B': a BSP level placed in the terrain (.TOL only); <see cref="ObjectRecord.BspName"/> names it.</summary>
    BspPlacement,

    /// <summary>'F': a foliage spot (.FOL); the type is chosen by the game at load time, not by the file.</summary>
    Foliage,

    /// <summary>'N': a navigation point (.NAV).</summary>
    NavPoint,

    /// <summary>'L': a light position (.LIT; the game does not read these files).</summary>
    Light,

    /// <summary>Any other first byte (none in the shipped files); <see cref="ObjectRecord.KindCode"/> keeps it.</summary>
    Unrecognised,
}

/// <summary>
/// One 64-byte record of an object list (.bol, .TOL, .FOL, .NAV, .LIT). Its <see cref="Tag"/> is the record's index in the file
/// and is the object's world tag, so records are never reordered or dropped. Fields that a kind does not use are zero in the
/// shipped files; unknown bytes are kept in <see cref="Unparsed"/> so the file can be written back exactly.
/// </summary>
/// <param name="Tag">Record index in the file (1 for the first record after the header).</param>
/// <param name="KindCode">The record's first byte as stored.</param>
/// <param name="Kind">The meaning of <paramref name="KindCode"/>.</param>
/// <param name="IdText">The three id bytes as stored (ASCII digits for most kinds; the constant marker "SPT" in BSP placements).</param>
/// <param name="TypeId">Row number in the prop / monster / item table (or the running number of a foliage / nav / light record), computed from <paramref name="IdText"/> exactly as the original does: 100 x d1 + 10 x d2 + d3, each minus '0', without checking that they are digits. 0 for deleted slots and BSP placements.</param>
/// <param name="Position">World position (floats); zero for deleted slots.</param>
/// <param name="Rotation">Rotation (mostly Y; values like 256 or -192); zero for kinds that do not rotate.</param>
/// <param name="StaleWord28">UNCERTAIN: bytes 28..31; zero in nearly all records, otherwise what looks like a pointer left by the editor.</param>
/// <param name="Parameter">Byte 32: monster extra parameter handed to the monster set-up; mine group of a prop (spoke 5: the ore piles); running number of a BSP placement (UNCERTAIN). Zero where unused.</param>
/// <param name="Extra33">Byte 33: signed tile offset X of a BSP placement; unused elsewhere.</param>
/// <param name="Extra34">Byte 34: signed tile offset Y of a BSP placement; unused elsewhere.</param>
/// <param name="Extra35">Byte 35: signed tile offset Z of a BSP placement; for a prop non-zero means "starts switched off".</param>
/// <param name="BspName">Name of the placed BSP (bytes 48..63), empty for other kinds.</param>
/// <param name="NavLinks">The six link slots of a nav point (bytes 36..47), empty for other kinds.</param>
/// <param name="Unparsed">Bytes the reader does not interpret, in file order: bytes 1..63 of a deleted or unrecognised record; otherwise
/// 36..63 minus the name or link bytes. Almost always zero (some .NAV records of spoke 0 carry editor leftovers; UNCERTAIN).</param>
// orig: LoadTerrainObjects_ (scenload.c), LoadStaticObjects_ (scenload.c), LoadTerrainNavPnts_ (scenload.c)
// orig: LoadBspObjects_ (scenload.c)
public sealed record ObjectRecord(
    int Tag,
    byte KindCode,
    ObjectKind Kind,
    string IdText,
    int TypeId,
    Vec3 Position,
    Vec3 Rotation,
    uint StaleWord28,
    byte Parameter,
    byte Extra33,
    byte Extra34,
    byte Extra35,
    string BspName,
    IReadOnlyList<ushort> NavLinks,
    ReadOnlyMemory<byte> Unparsed);

/// <summary>A whole object list file.</summary>
/// <param name="Records">Every record after the header, in file order; <c>Records[i].Tag == i + 1</c>.</param>
/// <param name="HeaderReserved">The 60 bytes after the record count in the header record. Zero in object lists of the dungeons; the terrain lists carry small editor values (UNCERTAIN).</param>
// orig: LoadTerrainObjects_ (scenload.c), LoadBspObjects_ (scenload.c)
public sealed record ObjectList(IReadOnlyList<ObjectRecord> Records, ReadOnlyMemory<byte> HeaderReserved);
