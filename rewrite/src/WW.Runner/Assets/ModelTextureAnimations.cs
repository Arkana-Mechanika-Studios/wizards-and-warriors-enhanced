using WW.Content.ExeTables;
using WW.Content.Textures;

namespace WW.Runner.Assets;

/// <summary>
/// The animated textures of each model file, from the game's model tables: a model's extensions of kind 1 in the order their chain lists them, each a texture
/// slot of the first part and the set that fills it. Read once from the game folder's <c>deep6.exe</c>; the effects' models from their loaders (<see cref="EffectSets"/>).
/// </summary>
// orig: LoadMonMDLExtend_ (monant.c), LoadPropObject_ (scenload.c), Model_AddAnimTex_ (model.c)
// the tables are _ItemMDLData, _PropMDLData, _MonMDLData, _MDLExtend
public sealed class ModelTextureAnimations(IGameFiles files)
{
    private const string Executable = "deep6.exe";

    /// <summary>Where the animated sets are (the models' extensions and the effects' loaders name files there).</summary>
    public const string SetFolder = "efxgfx/";

    /// <summary>
    /// The animated textures the effects' loaders add to their models (first part, texture slots 0 and on), by model file: the hoop and the collapse burn.ant, the
    /// sphere comet.ant, the eye eyeblink.ant, the fireball fireball.ant, the fire bomb firebomb.ant, the rock storm's meteor gfire.ant, the ice storm's ball
    /// ispray.ant and iceball.ant, the blood bath bbath.ant.
    /// </summary>
    // orig: Burn_Load_, CSphere_Load_, Eyeball_Load_, Fireball_Load_ (spelleff.c); their Model_AddAnimTex_ calls
    // orig: StormSpell_Init_ (spelleff.c); its Model_AddAnimTex_ calls (the fire storm's fireball.mdl takes fireball.ant as the fireball's does)
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> EffectSets { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase)
    {
        ["models/efx/burnhoop.mdl"] = ["burn.ant"],
        ["models/efx/burncoll.mdl"] = ["burn.ant"],
        ["models/efx/c-sphere.mdl"] = ["comet.ant"],
        ["models/efx/eyeball.mdl"] = ["eyeblink.ant"],
        ["models/efx/fireball.mdl"] = ["fireball.ant"],
        ["models/efx/firebomb.mdl"] = ["firebomb.ant"],
        ["models/efx/meteor.mdl"] = ["gfire.ant"],
        ["models/efx/iceball.mdl"] = ["ispray.ant", "iceball.ant"],
        ["models/efx/bbath.mdl"] = ["bbath.ant"],
    };

    private Dictionary<string, List<(string File, int Slot)>>? _byModel;
    private readonly Dictionary<string, AnimatedTextureSet?> _sets = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The animated slots of a model file (its path under the game folder, e.g. <c>models/prop/sconce-dungeon.mdl</c>), in the order phases are given; empty for most.</summary>
    public IReadOnlyList<AnimatedSlot> Of(string modelPath)
    {
        _byModel ??= Read();
        if (!_byModel.TryGetValue(modelPath.Replace((char)92, '/'), out var list))
        {
            return [];
        }
        var slots = new List<AnimatedSlot>();
        foreach (var (file, slot) in list)
        {
            if (Set(file) is { } set)
            {
                slots.Add(new AnimatedSlot(slot, set));
            }
        }
        return slots;
    }

    private AnimatedTextureSet? Set(string file)
    {
        if (!_sets.TryGetValue(file, out var set))
        {
            var path = SetFolder + file;
            set = files.Exists(path) ? AnimatedTextureSet.Read(files.Read(path)) : null;
            _sets[file] = set;
        }
        return set;
    }

    private Dictionary<string, List<(string File, int Slot)>> Read()
    {
        var byModel = new Dictionary<string, List<(string, int)>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (model, sets) in EffectSets)
        {
            byModel[model] = [.. sets.Select((set, slot) => (set, slot))];
        }
        if (!files.Exists(Executable))
        {
            return byModel;
        }
        var tables = ModelNameTablesReader.Read(ExeImage.Open(files.Read(Executable)));
        void Add(string folder, ModelNameEntry entry)
        {
            var chain = new List<(string, int)>();
            for (int e = entry.FirstExtension; e != 0; e = tables.Extensions[e].Next)
            {
                if (tables.Extensions[e].Kind == ModelExtensionKind.AnimatedTexture)
                {
                    chain.Add((tables.Extensions[e].FileName, tables.Extensions[e].Value));
                }
            }
            if (chain.Count > 0 && entry.FileName.Length > 0)
            {
                byModel.TryAdd("models/" + folder + entry.FileName, chain);
            }
        }
        foreach (var item in tables.Items)
        {
            Add("item/", item);
        }
        foreach (var prop in tables.Props)
        {
            Add("prop/", prop);
        }
        for (var m = 0; m < tables.Monsters.Count; m++)
        {
            Add(m < ModelNameTables.FirstMonsterModel ? "pc/" : "monster/", tables.Monsters[m].Model);
        }
        return byModel;
    }
}
