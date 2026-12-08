using WW.Content.ExeTables;
using WW.Content.Records;

namespace WW.Runner.Assets;

/// <summary>
/// How the game reads the prop models, from the game folder's <c>deep6.exe</c> and <c>D6PROP.DAT</c>, read once:
/// <list type="bullet">
/// <item>a tree's (forest, cedar, willow, birch, the palms and three of the minis): a prop whose extensions' chain holds one of kind 0. Such a model keeps each part's
/// widest sprite apart from its own drawing (<see cref="ModelMesh.Crown"/>);</item>
/// <item>floating: the model of a prop record whose byte +33 has bit 0x20 (the sequoia's in the shipped game). Its first part's widest sprite is drawn
/// <see cref="FloatSprite.Pull"/> units towards the eye (<see cref="ModelMesh.Floated"/>).</item>
/// <item>y-locked: the model of a prop record whose byte +33 has bit 0x04 (the trees, the plants, the sconces, candles and fires). Its first part's sprites turn
/// about the vertical only (<see cref="MeshSprite.YLocked"/>).</item>
/// </list>
/// </summary>
// orig: LoadPropObject_ (scenload.c); it hands Model_Read_ mode 1 when an extension of the prop's chain has kind 0
// (the chain: _PropMDLData +0x50, then _MDLExtend +0x51; the kind at _MDLExtend +0x50)
// orig: Model_Read_ (model.c); mode 1 sets every part's flag 8 (part +0x1C)
// orig: LoadPropObject_ (scenload.c);: _Prop[record] +0x21 bit 0x20 calls Part_FloatFlag_(gPropModel[model], 0, 1)
// orig: Part_FloatFlag_ (model.c); sets part 0's flag 0x80 (part +0x1C); the model is shared by every record that names it, and the flag stays set
// orig: LoadPropObject_ (scenload.c);: _Prop[record] +0x21 bit 0x04 calls Part_YLockSprite_(gPropModel[model], 0, 1)
// orig: Part_YLockSprite_ (model.c); sets part 0's flag 0x20 (part +0x1C): Part_Draw_ then draws its sprites through Part_DrawSpriteLocY_
public sealed class PropModels(IGameFiles files)
{
    private const string Executable = "deep6.exe", PropFile = "D6PROP.DAT", PropFolder = "models/prop/";

    // the record's second flag byte (+0x21): its first part floats; its first part's sprites are y-locked
    private const int FloatBit = 0x20, YLockBit = 0x04;

    private (HashSet<string> Trees, HashSet<string> Floating, HashSet<string> YLocked)? _paths;

    /// <summary>Whether a model file (its path under the game folder, e.g. <c>models/prop/tree-cedar.mdl</c>) is read as a tree's.</summary>
    public bool IsTree(string modelPath) => Paths().Trees.Contains(Normal(modelPath));

    /// <summary>Whether a model file's first part floats (its widest sprite drawn nearer the eye).</summary>
    public bool Floats(string modelPath) => Paths().Floating.Contains(Normal(modelPath));

    /// <summary>Whether a model file's first part draws its sprites y-locked (turned about the vertical only).</summary>
    public bool YLocks(string modelPath) => Paths().YLocked.Contains(Normal(modelPath));

    private static string Normal(string modelPath) => modelPath.Replace((char)92, '/');

    private (HashSet<string> Trees, HashSet<string> Floating, HashSet<string> YLocked) Paths() => _paths ??= Read();

    private (HashSet<string>, HashSet<string>, HashSet<string>) Read()
    {
        var (trees, floating, yLocked) = (new HashSet<string>(StringComparer.OrdinalIgnoreCase), new HashSet<string>(StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(StringComparer.OrdinalIgnoreCase));
        if (!files.Exists(Executable))
        {
            return (trees, floating, yLocked);
        }
        var tables = ModelNameTablesReader.Read(ExeImage.Open(files.Read(Executable)));
        foreach (var prop in tables.Props)
        {
            for (int e = prop.FirstExtension; e != 0; e = tables.Extensions[e].Next)
            {
                if (tables.Extensions[e].Kind == ModelExtensionKind.None && prop.FileName.Length > 0)
                {
                    trees.Add(PropFolder + prop.FileName);
                    break;
                }
            }
        }
        if (files.Exists(PropFile))
        {
            foreach (var record in PropDatabase.Parse(files.Read(PropFile)).Records)
            {
                if ((uint)record.Model >= (uint)tables.Props.Count || tables.Props[record.Model].FileName.Length == 0)
                {
                    continue;
                }
                if ((record.Flags2 & FloatBit) != 0)
                {
                    floating.Add(PropFolder + tables.Props[record.Model].FileName);
                }
                if ((record.Flags2 & YLockBit) != 0)
                {
                    yLocked.Add(PropFolder + tables.Props[record.Model].FileName);
                }
            }
        }
        return (trees, floating, yLocked);
    }
}
