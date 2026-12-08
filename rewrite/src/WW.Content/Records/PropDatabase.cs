namespace WW.Content.Records;

/// <summary>Prop behaviour bits (record byte +0x20).</summary>
// orig: LoadPropObject_ (scenload.c), HitTheSwitch_ (events.c)
[Flags]
public enum PropFlags : byte
{
    /// <summary>None.</summary>
    None = 0,
    /// <summary>A switch.</summary>
    Switch = 0x01,
    /// <summary>Uses a custom scale.</summary>
    CustomScale = 0x02,
    /// <summary>Collides.</summary>
    Collides = 0x04,
    /// <summary>Terrain-following on four corners.</summary>
    FollowsTerrain = 0x08,
    /// <summary>A container (chest).</summary>
    Container = 0x10,
    /// <summary>Snaps into the BSP.</summary>
    SnapsToBsp = 0x20,
    /// <summary>Animated texture.</summary>
    AnimatedTexture = 0x40,
    /// <summary>Animated model.</summary>
    Animated = 0x80,
}

/// <summary>One prop kind from D6PROP.DAT (record size 0x38 = 56 bytes, 238 records in the shipped game).</summary>
// orig: LoadProp_ (scenload.c), LoadPropObject_ (scenload.c)
public sealed record PropRecord
{
    /// <summary>Record number (1-based), the id used by object lists (P###); must stay below 256.</summary>
    public required int Id { get; init; }

    /// <summary>All 56 bytes of the record as read.</summary>
    public required ReadOnlyMemory<byte> RecordBytes { get; init; }

    /// <summary>Display name (23 characters at most).</summary>
    public required string Name { get; init; }

    /// <summary>Index into the exe's prop model table (below 250).</summary>
    public required int Model { get; init; }

    /// <summary>Graph object class (1 = tree/foliage, else 0).</summary>
    public required short ObjectType { get; init; }

    /// <summary>Drag icon shown when targeted (0..37).</summary>
    public required short DragIcon { get; init; }

    /// <summary>Behaviour bits.</summary>
    public required PropFlags Flags { get; init; }

    /// <summary>Second flag byte: 1,2 render flags, 4 y-lock sprite, 8/0x10 perspective, 0x20 float, 0x40 smashable, 0x80 fountain (medium confidence).</summary>
    public required byte Flags2 { get; init; }

    /// <summary>Third flag byte: 1 floats on water, 2 can be pushed or dragged.</summary>
    public required byte Flags3 { get; init; }

    /// <summary>Scale factor applied when <see cref="PropFlags.CustomScale"/> is set.</summary>
    public required float Scale { get; init; }

    /// <summary>Mass for push and drag physics (the SDK calls it height); greater than 0 means movable.</summary>
    public required float Mass { get; init; }

    /// <summary>The mass word's bits (+0x28), as the order givers test it (0 of either sign cannot be dragged).</summary>
    public uint MassBits => BitConverter.SingleToUInt32Bits(Mass);

    /// <summary>Prop record that replaces this one when smashed.</summary>
    public required short BrokenProp { get; init; }

    /// <summary>Effect index played when smashed.</summary>
    public required short SmashEffect { get; init; }

    /// <summary>Ambient sound (MONSOUND.DAT id); 0 none.</summary>
    public required short Sound { get; init; }

    /// <summary>Ambient sound radius (medium confidence).</summary>
    public required int SoundRadius { get; init; }
}

/// <summary>Reader for D6PROP.DAT.</summary>
// orig: LoadProp_ (scenload.c)
public static class PropDatabase
{
    private const int RecordSize = 0x38;
    private const int NameSize = 24;

    /// <summary>Parses the whole file; a size that does not match the declared count raises <see cref="ContentFormatException"/>.</summary>
    public static RecordTable<PropRecord> Parse(ReadOnlyMemory<byte> file) =>
        FixedRecordFile.Parse(file, RecordSize, "D6PROP.DAT", Decode);

    private static PropRecord Decode(int id, ReadOnlyMemory<byte> bytes)
    {
        var r = new ByteReader(bytes, $"D6PROP.DAT record {id}");
        var name = r.ReadFixedString(NameSize);
        var model = r.ReadInt32();
        var objectType = r.ReadInt16();
        var dragIcon = r.ReadInt16();
        var flags = (PropFlags)r.ReadByte();
        var flags2 = r.ReadByte();
        var flags3 = r.ReadByte();
        r.Seek(0x24);
        var scale = r.ReadSingle();
        var mass = r.ReadSingle();
        var broken = r.ReadInt16();
        var smash = r.ReadInt16();
        var sound = r.ReadInt16();
        r.Seek(0x34);
        return new PropRecord
        {
            Id = id,
            RecordBytes = bytes,
            Name = name,
            Model = model,
            ObjectType = objectType,
            DragIcon = dragIcon,
            Flags = flags,
            Flags2 = flags2,
            Flags3 = flags3,
            Scale = scale,
            Mass = mass,
            BrokenProp = broken,
            SmashEffect = smash,
            Sound = sound,
            SoundRadius = r.ReadInt32(),
        };
    }
}
