using System.Numerics;
using WW.Content.ExeTables;
using WW.HostApi;

namespace WW.Runner.Assets;

/// <summary>One glow of a model: its picture, its size (world units at a depth of 1,600) and its place in model space (<see cref="ModelGlowEntry"/>).</summary>
/// <param name="Picture">The glow picture.</param>
/// <param name="Size">How wide and high it is drawn: as this many world units at a depth of 1,600, whatever the depth.</param>
/// <param name="Position">Where on the model, in model space.</param>
// orig: Model_AlphaAttach_ (model.c); its 24-byte record: the picture, the size, the place
public readonly record struct ModelGlow(SceneGlow Picture, float Size, Vector3 Position);

/// <summary>
/// The glows the game attaches to the prop and monster models (a dungeon sconce's flame glow), by model file: the alpha-effect
/// extensions of each model's chain, read once from the game folder's <c>deep6.exe</c> (<see cref="ModelGlowTableReader"/>).
/// </summary>
// orig: LoadPropObject_ (scenload.c), LoadMonMDLExtend_ (monant.c); the props' and the monsters' extension chains (items carry no glows)
public sealed class ModelGlows(IGameFiles files)
{
    private const string Executable = "deep6.exe", PropFolder = "models/prop/", MonsterFolder = "models/monster/", CharacterFolder = "models/pc/";

    // the pictures of g_particleAlpha's 16 entries, in its order
    // orig: InitEmitters_ (particle.c); g_particleAlpha filled from mmglow, nukeGlow, eyeGlow, sparkFlare, discGlow, skullAlpha, fistAlpha,
    // zapglow.alf, fbirdFlare, fireAlpha, lightnglow.alf, lightray.alf, lightbeamGlow, fireglow2.alf, blueglow.alf, greenglow.alf
    private static readonly IReadOnlyList<SceneGlow> ParticleAlpha =
    [
        SceneGlow.MagicMissile, SceneGlow.Nuke, SceneGlow.Eye, SceneGlow.Spark, SceneGlow.Disc, SceneGlow.Skull, SceneGlow.Fist, SceneGlow.Zap,
        SceneGlow.Dragon, SceneGlow.Fire, SceneGlow.Lightning, SceneGlow.LightRay, SceneGlow.LightBeam1, SceneGlow.SecondFire, SceneGlow.Blue, SceneGlow.Green,
    ];

    private Dictionary<string, IReadOnlyList<ModelGlow>>? _byModel;

    /// <summary>The glows of a model file (its path under the game folder, e.g. <c>models/prop/sconce-dungeon.mdl</c>); none for most.</summary>
    public IReadOnlyList<ModelGlow> Of(string modelPath)
    {
        _byModel ??= Read();
        return _byModel.TryGetValue(modelPath.Replace((char)92, '/'), out var glows) ? glows : [];
    }

    /// <summary>The picture of <c>g_particleAlpha</c>'s entry <paramref name="entry"/>, or null for one outside its 16.</summary>
    public static SceneGlow? PictureOf(int entry) => entry >= 0 && entry < ParticleAlpha.Count ? ParticleAlpha[entry] : null;

    private Dictionary<string, IReadOnlyList<ModelGlow>> Read()
    {
        var byModel = new Dictionary<string, IReadOnlyList<ModelGlow>>(StringComparer.OrdinalIgnoreCase);
        if (!files.Exists(Executable))
        {
            return byModel;
        }
        var exe = ExeImage.Open(files.Read(Executable));
        var tables = ModelNameTablesReader.Read(exe);
        var entries = ModelGlowTableReader.Read(exe);
        void Add(string folder, ModelNameEntry model)
        {
            var glows = ModelGlowTableReader.Chain(tables.Extensions, entries, model.FirstExtension)
                .Where(g => PictureOf(g.Picture) is not null)
                .Select(g => new ModelGlow(PictureOf(g.Picture)!.Value, g.Size, g.Position))
                .ToList();
            if (glows.Count > 0 && model.FileName.Length > 0)
            {
                byModel.TryAdd(folder + model.FileName, glows);
            }
        }
        foreach (var prop in tables.Props)
        {
            Add(PropFolder, prop);
        }
        for (var m = 0; m < tables.Monsters.Count; m++)
        {
            Add(m < ModelNameTables.FirstMonsterModel ? CharacterFolder : MonsterFolder, tables.Monsters[m].Model);
        }
        return byModel;
    }
}
