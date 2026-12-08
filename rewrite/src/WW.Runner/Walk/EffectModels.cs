using WW.Content.Models;
using WW.Runner.Assets;
using WW.Content.Textures;
using WW.Core.SpellAnimation;
using WW.Core.Composition;

namespace WW.Runner.Walk;

/// <summary>
/// The spells' effects' files: the models the effects name (<c>models/efx/*.mdl</c>, loaded by <c>EFXModel_Read_</c> into the spelleff.c globals), and
/// the effect cache's sets, whose frame counts the rules read.
/// </summary>
// new: the effects' half of the walk's load; each name cites the global the original loads it into
public static class EffectModels
{
    /// <summary>Where <c>EFXModel_Read_</c> reads a model (its format <c>"efx/%s"</c> under the models' root).</summary>
    // orig: EFXModel_Read_ (spelleff.c); its sprintf_ format, then Model_Read_ (model.c)
    public const string Folder = "models/efx/";

    /// <summary>The burning effect's collapse (<c>_burnColl</c>), which <c>Burn_Animate_</c> puts on its body.</summary>
    // orig: _burnColl (spelleff.c); EFXModel_Read_("burncoll.mdl")
    public const string BurnCollapse = Folder + "burncoll.mdl";

    /// <summary>The storm records' models, which <c>StormSpell_Init_</c> loads into <c>_g_FireStorm</c>, <c>_g_RockStorm</c>, <c>_g_IceStorm</c>, <c>_g_Viper</c> and <c>_g_IceRaven</c>.</summary>
    // orig: StormSpell_Init_ (spelleff.c); EFXModel_Read_'s names: fireball.mdl, meteor.mdl, iceball.mdl, viper.mdl, gfdrag.mdl
    public const string FireStorm = Folder + "fireball.mdl", RockStorm = Folder + "meteor.mdl", IceStorm = Folder + "iceball.mdl", Viper = Folder + "viper.mdl",
        IceRaven = Folder + "gfdrag.mdl";

    /// <summary>The named models' files.</summary>
    // orig: _burnHoop, _vortexModel, _eyeModel, _fistModel, _skullModel (spelleff.c)
    // orig: _discModel, _sphereModel, _crateExpModel, _barrelExpModel, _cylinderModel (spelleff.c)
    // orig: _blesscrossModel, _bcircleModel, _collapseModel (spelleff.c)
    // orig: EFXModel_Read_; the names its calls pass, as the original behaves
    public static IReadOnlyDictionary<EffectModelKind, string> Files { get; } = new Dictionary<EffectModelKind, string>
    {
        [EffectModelKind.BurnHoop] = Folder + "burnhoop.mdl",
        [EffectModelKind.Vortex] = Folder + "vortex.mdl",
        [EffectModelKind.Eye] = Folder + "eyeball.mdl",
        [EffectModelKind.Fist] = Folder + "flyingfist.mdl",
        [EffectModelKind.Skull] = Folder + "skullfx.mdl",
        [EffectModelKind.Disc] = Folder + "c-disc.mdl",
        [EffectModelKind.Sphere] = Folder + "c-sphere.mdl",
        [EffectModelKind.Crate] = Folder + "crate-exploding.mdl",
        [EffectModelKind.Barrel] = Folder + "barrel-exploding.mdl",
        [EffectModelKind.Cylinder] = Folder + "pcylinder.mdl",
        [EffectModelKind.BlessCross] = Folder + "bless.mdl",
        [EffectModelKind.Circle] = Folder + "bind.mdl",
        [EffectModelKind.Collapse] = Folder + "heal.mdl",
        [EffectModelKind.FireStorm] = FireStorm,
        [EffectModelKind.RockStorm] = RockStorm,
        [EffectModelKind.IceStorm] = IceStorm,
        [EffectModelKind.IceRaven] = IceRaven,
    };

    /// <summary>
    /// Each named model's first two animation ranges (the model's words +0x82, +0x84, +0x88, +0x8A) and its animated textures' frame counts; a missing model is left out.
    /// </summary>
    // orig: Model_Read_ (model.c); the animation table it reads to +0x82, six bytes an entry; Anim_Load_ (animtex.c) the set's first int
    public static IReadOnlyDictionary<EffectModelKind, EffectModelFrames> Frames(IGameFiles files)
    {
        var frames = new Dictionary<EffectModelKind, EffectModelFrames>();
        foreach (var (kind, file) in Files)
        {
            if (files.Exists(file) && ModelReader.Parse(files.Read(file)) is { Animations: [var first, var second, ..] })
            {
                frames[kind] = new EffectModelFrames(first.First, first.Last, second.First, second.Last) { TextureFrames = TextureFrames(file, files) };
            }
        }
        return frames;
    }

    /// <summary>The frame counts of a model's animated sets, in their slots' order; none past a set whose file is missing.</summary>
    public static IReadOnlyList<int> TextureFrames(string model, IGameFiles files) =>
        ModelTextureAnimations.EffectSets.TryGetValue(model, out var sets)
            ? [.. sets.Select(set => files.Exists(ModelTextureAnimations.SetFolder + set) ? AnimatedTextureHeader.FrameCount(files.Read(ModelTextureAnimations.SetFolder + set)) : null)
                .TakeWhile(n => n is not null).Select(n => n!.Value)]
            : [];

    /// <summary>The effect cache's sets' frame counts by item, from their files (0 where an item has no file or the file is missing).</summary>
    // orig: FXC_GetItemData_ (efxcache.c); the first int of the set its loader reads (Anim_Load_, animtex.c)
    public static IReadOnlyList<int> SetFrames(IReadOnlyList<string> names, IGameFiles files) =>
        [.. names.Select(name => name.Length > 0 && files.Exists(name) ? AnimatedTextureHeader.FrameCount(files.Read(name)) ?? 0 : 0)];

    /// <summary>The effect cache's sets' picture sizes and kinds by item, from their files' headers (none where an item has no file or the file is missing).</summary>
    // orig: FXC_GetItemData_ (efxcache.c); the sizes Anim_Load_ and Anim_Compressed_Load_ (animtex.c) read
    public static IReadOnlyList<EffectSetPicture> SetPictures(IReadOnlyList<string> names, IGameFiles files) =>
        [.. names.Select(name => name.Length > 0 && files.Exists(name) && AnimatedTextureHeader.Picture(files.Read(name)) is { } p
            ? new EffectSetPicture(p.Width, p.Height, p.Compressed) : default)];

    /// <summary>The twisted master's picture's width and height (0 by 0 when the file is missing).</summary>
    // orig: TMaster_Load_ (spelleff.c); g_TMaster's size, read by TMaster_Draw_
    public static (int Width, int Height) MasterSize(IGameFiles files) =>
        files.Exists(MasterPicture) && IndexedBitmapReader.Parse(files.Read(MasterPicture)) is { } b ? (b.Width, b.Height) : (0, 0);

    // orig: TMaster_Load_ (spelleff.c)
    private const string MasterPicture = "efxgfx/tmaster.bmp";
}
