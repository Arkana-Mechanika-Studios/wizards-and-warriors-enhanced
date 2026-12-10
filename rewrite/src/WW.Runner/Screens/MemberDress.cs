using WW.Content.ExeTables;
using WW.Content.Models;
using WW.Content.Records;
using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Runner.Screens;

/// <summary>How a helmet sits at the head's place: the helmet data's turns (1,024 a turn about x, then y, then z) and scales, and its move, in the place's space.</summary>
// orig: Attachment_DrawModified_ (model.c): the data GetHelmData_ finds (its offset at +0x0, its turns at +0xC, its scales at +0x18)
// Mat3_Identity_ turned by Mat3_RotateX_, Mat3_RotateY_ and Mat3_RotateZ_ (each turn rounded toward zero: __CHP and fistp), each row times its scale (Vec3_MulScalar_)
public static class HelmFit
{
    /// <summary>The fit of a helmet's data.</summary>
    public static SceneFit Of(HelmAttachment helm)
    {
        var trig = Core.TrigTables.Game;
        var m = trig.TurnZ(trig.TurnY(trig.TurnX(Core.Mat3.Identity, (int)MathF.Truncate(helm.Rotation.X)), (int)MathF.Truncate(helm.Rotation.Y)), (int)MathF.Truncate(helm.Rotation.Z));
        var (x, y, z) = (helm.Scale.X, helm.Scale.Y, helm.Scale.Z);
        return new SceneFit(new SceneVec3(helm.Position.X, helm.Position.Y, helm.Position.Z),
            new SceneMatrix(m.M00 * x, m.M01 * x, m.M02 * x, m.M10 * y, m.M11 * y, m.M12 * y, m.M20 * z, m.M21 * z, m.M22 * z));
    }
}

/// <summary>An item's model hung at a place of a member's model (its attachment slot), a helmet with its fit.</summary>
/// <param name="Model">The item's model file.</param>
/// <param name="Place">The attachment slot.</param>
/// <param name="Fit">The helmet's fit (<see cref="HelmFit"/>), <see cref="SceneFit.None"/> for an item at the place itself.</param>
// orig: LoadAttachItemObject_ (scenload.c), PCMLoadAttach_ (pcmodel.c)
public sealed record HungItem(string Model, int Place, SceneFit Fit);

/// <summary>A member dressed as the original dresses its model: the model (dressed in its overlays, <see cref="ModelCostume"/>), the groups it hides, what hangs on it.</summary>
/// <param name="Model">The dressed model's name.</param>
/// <param name="File">The model's file.</param>
/// <param name="HiddenGroups">The polygon groups not drawn (the hair styles and eyes not shown), a bit each.</param>
/// <param name="Hung">The items hung on it.</param>
// new: what SetPCCostume_ and PCMSetCostume_ leave on the model and its object, as data for a renderer
public sealed record MemberLook(string Model, string File, uint HiddenGroups, IReadOnlyList<HungItem> Hung);

/// <summary>
/// A party member's look from its sheet: the model file the original loads for it (its form, its robes) and its costume (<see cref="MemberCostume"/>: the
/// likeness, beard and costume overlays, the items hung on it, the hair and eye groups). Presentation only: a body of its own is dressed, not the game's.
/// </summary>
// orig: PCMSetCostume_ (pcmodel.c) for the left box's model, SetPCCostume_ (monster.c) for the body: the same rules (C# MemberCostume)
public sealed class MemberDress(IGameFiles files)
{
    private const string ModelRoot = "models/", PcFolder = "pc/", MonsterFolder = "monster/", ItemFolder = "item/", ExeName = "deep6.exe", HelmFile = "D6HELM.DAT";

    private readonly Dictionary<string, Model?> _models = new(StringComparer.OrdinalIgnoreCase);
    private ModelNameTables? _names;
    private HelmTable? _helms;
    private bool _read;

    /// <summary>The member's look, or null when its model's number names no file.</summary>
    public MemberLook? Of(PartyMember member, IReadOnlyList<ItemKind> kinds) => Of(member, kinds, Core.RuleSets.GameRules.Classic);

    /// <summary>The member's look under the game's rules (the sheet's model kind: <see cref="MemberForms.SheetModel(PartyMember, Core.RuleSets.GameRules)"/>).</summary>
    public MemberLook? Of(PartyMember member, IReadOnlyList<ItemKind> kinds, Core.RuleSets.GameRules rules)
    {
        Read();
        if (ModelNumber(member, rules) is not { } number || File(member, number, kinds) is not { } file || Model(file) is not { } model)
        {
            return null;
        }
        // the kinds as far as the costume reads them (a member being made wears nothing: none are given)
        var known = kinds.Count > MemberCostume.HeadItem ? kinds : [.. kinds, .. Enumerable.Range(0, MemberCostume.HeadItem + 1 - kinds.Count).Select(_ => new ItemKind())];
        var seams = new Recorder(this, model, number, known);
        new MemberCostume(known, new MonsterAppearance(new CreatureTable(), seams), seams).Dress(member, 0, 0);
        var hidden = 0u;
        var groups = seams.Body.PolygonGroups;
        for (var g = 0; g < groups.Length && g < 32; g++)
        {
            hidden |= groups[g] == 0 ? 1u << g : 0;
        }
        return new MemberLook(ModelCostume.Name(file, seams.Overlays), file, hidden, seams.Hung);
    }

    /// <summary>The member's model file, as the original's party model loader names it; null when its number names none.</summary>
    // orig: PCMMyPCModel_ (pcmodel.c), PCMLoadModel_ (pcmodel.c), PCInRobes_ (pcmodel.c)
    public string? ModelFile(PartyMember member, IReadOnlyList<ItemKind> kinds)
    {
        Read();
        return ModelNumber(member, Core.RuleSets.GameRules.Classic) is { } number ? File(member, number, kinds) : null;
    }

    // the form word (+0x2762): 1 a polymorph by sex, 2 the shade; else the record's model picture (+0x130)
    // orig: PCMMyPCModel_ (pcmodel.c); PCMSetCostume_ (pcmodel.c) asks the same for the helmet's data
    private int? ModelNumber(PartyMember member, Core.RuleSets.GameRules rules)
    {
        var number = MemberForms.SheetModel(member, rules);
        return _names is null || number < 0 || number >= _names.Monsters.Count || _names.Monsters[number].Model.FileName.Length == 0 ? null : number;
    }

    // a monster's model in its folder; a body in robes (the dress slot's item a robe: its kind's costume 40 to 43; not on the picture 12) the body's robe model
    // orig: PCMLoadModel_ (pcmodel.c), PCInRobes_ (pcmodel.c)
    private string? File(PartyMember member, int number, IReadOnlyList<ItemKind> kinds)
    {
        var file = _names!.Monsters[number].Model.FileName;
        if (number >= ModelNameTables.FirstMonsterModel)
        {
            return ModelRoot + MonsterFolder + file;
        }
        return ModelRoot + PcFolder + (MemberForms.InRobes(member, kinds) ? ModelNameTables.RobeFile(file) : file);
    }

    // the EXE's model tables and the helmet data, read once
    private void Read()
    {
        if (_read)
        {
            return;
        }
        _read = true;
        _names = files.Exists(ExeName) ? ModelNameTablesReader.Read(ExeImage.Open(files.Read(ExeName))) : null;
        _helms = files.Exists(HelmFile) ? HelmDatabase.Parse(files.Read(HelmFile)) : null;
    }

    /// <summary>A model of the game folder, read once; null when it is missing or unreadable.</summary>
    public Model? Model(string file)
    {
        if (!_models.TryGetValue(file, out var model))
        {
            try
            {
                model = files.Exists(file) ? ModelReader.Parse(files.Read(file)) : null;
            }
            catch (Content.ContentFormatException)
            {
                model = null;
            }
            _models[file] = model;
        }
        return model;
    }

    // the costume's calls on a body of the dressing's own: the overlays and the hung items noted, the groups set on the body
    // new: the composition of ICostumeSeams for a look (no game state)
    private sealed class Recorder(MemberDress dress, Model model, int number, IReadOnlyList<ItemKind> kinds) : ICostumeSeams
    {
        private const int HelmPlace = CreatureAttachments.HeadPlace;

        public WorldObject Body { get; } = Made(model);

        public List<int> Overlays { get; } = [];

        public List<HungItem> Hung { get; } = [];

        private static WorldObject Made(Model model)
        {
            var body = new WorldObject();
            body.CreatePolygonGroups(model.Parts[0].GroupCount, false);
            return body;
        }

        public WorldObject? BodyOf(int mon) => Body;

        public void FreeAttachments(int mon) => Hung.Clear();

        // the kind's model (+0x114) in the item model table
        public void HangItem(int mon, int place, int item)
        {
            var models = dress._names!.Items;
            if (place == HelmPlace)
            {
                Hung.RemoveAll(h => h.Place == HelmPlace);
            }
            if (item >= 0 && item < kinds.Count && kinds[item].Model is >= 0 and var m && m < models.Count && models[m].FileName.Length > 0)
            {
                Hung.Add(new HungItem(ModelRoot + ItemFolder + models[m].FileName, place, SceneFit.None));
            }
        }

        public void ResetTextures(int slot) => Overlays.Clear();

        // the helmet data of the model's number and the helmet: the helmet at the head place is drawn with its fit, and the data's hair style comes back
        public short? FitHelm(WorldObject body, int member, int helm)
        {
            if (dress._helms?.Find(number, helm) is not { } fit)
            {
                return null;
            }
            var at = Hung.FindLastIndex(h => h.Place == HelmPlace);
            if (at >= 0)
            {
                Hung[at] = Hung[at] with { Fit = HelmFit.Of(fit) };
            }
            return fit.HairStyle;
        }

        public void Eyes(WorldObject body, int frame) => new MonsterAppearance(new CreatureTable(), this).Eyes(body, frame);

        public void AddOverlay(int slot, int overlay) => Overlays.Add(overlay);

        public void DoneOverlays(int slot)
        {
        }

        public int PolygonGroups(WorldObject body) => body.PolygonGroups.Length;

        public void HidePolygons(WorldObject body, int group, bool flag) => body.SetPolygonGroup(group, flag ? (byte)1 : (byte)0);

        public short TemplateShadow(int mon) => throw new NotSupportedException("a member's costume asks no template");

        public short TemplateModel(int mon) => throw new NotSupportedException("a member's costume asks no template");

        public void SetShadowTexture(int texture) => throw new NotSupportedException("a member's costume makes no shadow");
    }
}
