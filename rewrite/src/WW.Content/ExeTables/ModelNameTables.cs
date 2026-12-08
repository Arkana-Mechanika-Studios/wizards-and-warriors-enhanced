namespace WW.Content.ExeTables;

/// <summary>A model-file name table entry: which .mdl a numbered thing shows, and its first animated-texture extension.</summary>
/// <param name="FileName">The model file name inside its folder (<c>item</c>, <c>prop</c>, <c>pc</c> or <c>monster</c>); empty for an unused slot.</param>
/// <param name="FirstExtension">Index of its first entry in <see cref="ModelNameTables.Extensions"/>; 0 = none.</param>
// orig: ItemMDLData (mdldata.c), PropMDLData (mdldata.c), MonMDLData (mdldata.c); the entry layout is MONMDLDATA
public sealed record ModelNameEntry(string FileName, byte FirstExtension);

/// <summary>A monster model table entry: a <see cref="ModelNameEntry"/> plus the animation-speed word the loader passes on.</summary>
/// <param name="Model">File name and first extension.</param>
/// <param name="TextureAnimationRate">
/// The float the loader hands to <c>Model_Read_</c> (stored at model +0x700 and used only for animated-texture speed;
/// 0.5 in every shipped entry). UNCERTAIN: the name describes how the SDK says it is used.
/// </param>
// orig: MonMDLData (mdldata.c), LoadMonsterModel_ (monster.c); the table in the EXE
public sealed record MonsterModelEntry(ModelNameEntry Model, float TextureAnimationRate);

/// <summary>What an extension does to the model it hangs on.</summary>
// orig: MDLExtend (mdldata.c), LoadMonMDLExtend_ (monant.c); the kinds are those of MDLEXTEND
public enum ModelExtensionKind : byte
{
    /// <summary>Empty slot (also used by entries the game never chains to).</summary>
    None = 0,

    /// <summary>An animated texture (.ant in efxgfx\) put on the texture slot given by <see cref="ModelExtension.Value"/>.</summary>
    AnimatedTexture = 1,

    /// <summary>An alpha glow: <see cref="ModelExtension.Value"/> is the first entry of the glow table (MDLExAlpha), not read here.</summary>
    AlphaEffect = 2,
}

/// <summary>One model extension.</summary>
/// <param name="FileName">The texture file in efxgfx\ (empty when the kind is a glow).</param>
/// <param name="Kind">What it does.</param>
/// <param name="Next">The model's next extension, 0 = last.</param>
/// <param name="Value">Texture slot (animated texture) or first glow entry (alpha effect).</param>
// orig: MDLExtend (mdldata.c)
public sealed record ModelExtension(string FileName, ModelExtensionKind Kind, byte Next, short Value);

/// <summary>The EXE's tables that map numbered models to files, and the extensions chained from them.</summary>
/// <param name="Items">Item models, indexed by the item record's model field (0..239).</param>
/// <param name="Props">Prop models, indexed by the prop record's model field (0..249).</param>
/// <param name="Monsters">Monster models, indexed by the monster record's graphics field; 0..16 are player-character bodies (folder pc), the rest monsters.</param>
/// <param name="Extensions">Extensions (0..63).</param>
// orig: ItemMDLData (mdldata.c), PropMDLData (mdldata.c), MonMDLData (mdldata.c), MDLExtend (mdldata.c)
public sealed record ModelNameTables(
    IReadOnlyList<ModelNameEntry> Items,
    IReadOnlyList<ModelNameEntry> Props,
    IReadOnlyList<MonsterModelEntry> Monsters,
    IReadOnlyList<ModelExtension> Extensions)
{
    /// <summary>Monster model indices below this are player-character bodies stored under models\pc.</summary>
    public const int FirstMonsterModel = 17;

    /// <summary>The robe variant of a character body's file: its name's first two letters and <c>ROBE.MDL</c> (in the same folder, models\pc).</summary>
    // orig: LoadMonsterModel_ (monster.c), PCMLoadModel_, PCMChangeModel_ (pcmodel.c); the two bytes copied, then strcat_
    public static string RobeFile(string file) => file[..Math.Min(2, file.Length)] + "ROBE.MDL";
}

/// <summary>Reader of the model name tables.</summary>
// orig: LoadItemObject_ (scenload.c), LoadPropObject_ (scenload.c), LoadMonsterModel_ (monster.c); they index these tables
public static class ModelNameTablesReader
{
    private const int ItemCount = 240;
    private const int PropCount = 250;
    private const int MonsterCount = 121;
    private const int ExtensionCount = 64;
    private const uint ItemTableAddress = 0x5DB3B8;
    private const uint PropTableAddress = 0x5E27D5;
    private const uint MonsterTableAddress = 0x5DFFA8;
    private const uint ExtensionTableAddress = 0x5E76F0;
    private const int NameSize = 0x50;

    /// <summary>Reads the four tables; the entries of a table are packed with the sizes 0x51, 0x51, 0x55 and 0x54.</summary>
    public static ModelNameTables Read(ExeImage exe) => new(
        ReadNamed(exe, ItemTableAddress, ItemCount),
        ReadNamed(exe, PropTableAddress, PropCount),
        ReadMonsters(exe),
        ReadExtensions(exe));

    private static List<ModelNameEntry> ReadNamed(ExeImage exe, uint address, int count)
    {
        var r = exe.ReaderAt(address, count * (NameSize + 1));
        var entries = new List<ModelNameEntry>(count);
        for (var i = 0; i < count; i++)
        {
            entries.Add(new ModelNameEntry(r.ReadFixedString(NameSize), r.ReadByte()));
        }
        return entries;
    }

    private static List<MonsterModelEntry> ReadMonsters(ExeImage exe)
    {
        var r = exe.ReaderAt(MonsterTableAddress, MonsterCount * (NameSize + 5));
        var entries = new List<MonsterModelEntry>(MonsterCount);
        for (var i = 0; i < MonsterCount; i++)
        {
            var name = r.ReadFixedString(NameSize);
            entries.Add(new MonsterModelEntry(new ModelNameEntry(name, r.ReadByte()), r.ReadSingle()));
        }
        return entries;
    }

    private static List<ModelExtension> ReadExtensions(ExeImage exe)
    {
        var r = exe.ReaderAt(ExtensionTableAddress, ExtensionCount * (NameSize + 4));
        var entries = new List<ModelExtension>(ExtensionCount);
        for (var i = 0; i < ExtensionCount; i++)
        {
            var name = r.ReadFixedString(NameSize);
            var kind = r.ReadByte();
            if (kind > (byte)ModelExtensionKind.AlphaEffect)
            {
                throw r.Fail($"model extension {i}: unknown kind {kind}");
            }
            entries.Add(new ModelExtension(name, (ModelExtensionKind)kind, r.ReadByte(), r.ReadInt16()));
        }
        return entries;
    }
}
