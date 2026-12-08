using WW.Core.Fight;

namespace WW.Core.Creatures;

/// <summary>The template's fields the model loader reads (a member has no template).</summary>
/// <param name="Model">The model kind (+0xB0).</param>
/// <param name="NpcId">The NPC record (+0x18).</param>
/// <param name="NpcSetA">The first NPC animation set (+0x84).</param>
/// <param name="NpcSetB">The second NPC animation set (+0x86).</param>
/// <param name="MovementFlags">+0x131.</param>
/// <param name="SpecialFlags">+0x132.</param>
// new: the D6MONS fields LoadMonsterModel_ (monster.c) reads through gMonster[mon].template, as plain data
public readonly record struct ModelTemplate(short Model, short NpcId, short NpcSetA, short NpcSetB, byte MovementFlags, byte SpecialFlags);

/// <summary>
/// The animation half of a body model's load: which data sets and attach points the reader keeps (the defaults, the template's two NPC sets, per model
/// kind), the loaded bits the reader sets from them, then the per-kind fix-ups that copy, split and make sequences (a flier's walk from its ready, a
/// one-sequence critter's every move from its only one). A model is loaded once per kind (per member slot for a member), by the first body that asks.
/// The rest of the load (the file's name, the overlays, the perspective flag, the extensions, the radius) is the renderer's or the loader's elsewhere.
/// </summary>
// orig: LoadMonsterModel_ (monster.c); as the original behaves; tests: fq_cs_specs_replay6 (Replay6Adapters), ModelAnimationsTests
public static class MonsterModelLoad
{
    /// <summary>The first creature slot: a body below it is a member's (its model at full detail, slot 128 + mon).</summary>
    public const int Members = 6;

    // the first model kind that is not a member's body (kinds 0 to 16 are the characters' bodies)
    private const int FirstMonsterKind = 17;

    // model kinds the fix-ups name (the template's +0xB0, or the kind passed)
    private const short Kind1F = 0x1F, Kind20 = 0x20, Kind21 = 0x21, Kind2D = 0x2D, Kind30 = 0x30, Kind35 = 0x35, Kind36 = 0x36, Kind38 = 0x38, Kind3F = 0x3F,
        Kind42 = 0x42, Kind44 = 0x44, Kind45 = 0x45, Kind47 = 0x47, Kind48 = 0x48, Kind4B = 0x4B, Kind4D = 0x4D, Kind50 = 0x50, Kind5A = 0x5A, Kind5C = 0x5C,
        Kind5D = 0x5D, Kind5E = 0x5E, Kind67 = 0x67, Kind74 = 0x74, Kind75 = 0x75;
    private const int RobedKindA = 0x3A, RobedKindB = 0x3B;
    private const short NpcWithReadyCopy = 0x4C;

    // the template's flags: +0x131 2 and 0x40, +0x132 1 and 0x10 (one sequence: every move is it)
    private const byte MoveFlag02 = 0x02, MoveFlag40 = 0x40, SpecialFlag01 = 0x01, OneSequence = 0x10;

    // the sets a flier's or rider's kind wants (0x20, 0x5D, 0x35, 0x75; 0x47 and 0x3F want their own lists)
    private static ReadOnlySpan<byte> FlierSets => [0x82, 0x83, 0x87, 0x88, 0x8C, 0x8E, 0x8F, 0x91, 0x92, 0x93, 0xAF, 0xB4];
    private static ReadOnlySpan<byte> Kind47Sets => [0x82, 0x83, 0x87, 0x88, 0x8C, 0x8E, 0x8F, 0x92, 0x93, 0x95, 0x3F, 0xD6];
    private static ReadOnlySpan<byte> Kind3FSets => [0x82, 0x83, 0x87, 0x88, 0x8C, 0x8E, 0x8F, 0x92];
    private static ReadOnlySpan<byte> OneSequenceSets => [0, 6, 25, 26];

    /// <summary>
    /// The data sets and attach points for body <paramref name="mon"/>'s model: the defaults (a member's at full detail), then, with a template, its NPC sets,
    /// points 17 and 18 and its kind's own; and whether its kind is one whose walk the ready sequences make (the loader's flag for the later copies).
    /// </summary>
    // orig: LoadMonsterModel_ (monster.c); as the original behaves (SetModelReadDefaults_ with 2 for a member, else 0)
    // C: an NPC set outside 0..255 writes past _gDataSetFlag (the globals after it); here it throws (no retail template has one, tests: ModelAnimationsTests)
    public static (ModelDataSets Sets, bool Flier) DataSets(int mon, ModelTemplate? template)
    {
        var d = ModelDataSets.Defaults(mon < Members);
        if (template is not { } t)
        {
            return (d, false);
        }
        var sets = d.Sets;
        sets[NpcSet(t.NpcSetA)] = 1;
        d.Points[0x11] = 1;
        sets[NpcSet(t.NpcSetB)] = 1;
        d.Points[0x12] = 1;
        var flier = false;
        switch (t.Model)
        {
            case Kind44:
                Want(sets, 0x20, 0xD2);
                sets[0xFB] = 0;
                Want(sets, 0x1E);
                break;
            case Kind5A:
                Want(sets, 0x1E);
                break;
            case Kind30:
                Want(sets, 0xC8);
                break;
            case Kind4B:
                Want(sets, 0x1C);
                break;
            case Kind48:
                Want(sets, 0x87);
                break;
            case Kind1F or Kind67:
                Want(sets, 0x1D, 0x1C);
                break;
            case Kind21:
                Want(sets, 0x91);
                break;
            case Kind38:
                Want(sets, 0xE1);
                d.Points[0x15] = 1;
                d.Points[0x16] = 1;
                Want(sets, 0xDC);
                break;
            case Kind42:
                Want(sets, 0xAF);
                break;
            case Kind20 or Kind5D:
                Want(sets, FlierSets);
                Want(sets, 0x6D);
                flier = true;
                break;
            case Kind35 or Kind75:
                Want(sets, FlierSets);
                flier = true;
                break;
            case Kind47:
                Want(sets, Kind47Sets);
                flier = true;
                break;
            case Kind3F:
                Want(sets, Kind3FSets);
                flier = true;
                break;
        }
        if ((t.MovementFlags & MoveFlag02) != 0)
        {
            d.Points[0x18] = 1;
        }
        if ((t.MovementFlags & MoveFlag40) != 0)
        {
            d.Points[0x18] = 1;
            d.Points[0x08] = 1;
        }
        if ((t.SpecialFlags & SpecialFlag01) != 0)
        {
            d.Points[0x18] = 1;
        }
        if (t.Model == Kind2D)
        {
            d.Points[0x02] = 1;
            d.Points[0x06] = 0;
        }
        if ((t.SpecialFlags & OneSequence) != 0)
        {
            Array.Clear(sets);
            Want(sets, OneSequenceSets);
        }
        return (d, flier);
    }

    private static int NpcSet(short set) => set is >= 0 and < ModelDataSets.SetCount ? set : throw new InvalidOperationException($"NPC animation set {set} is past _gDataSetFlag");

    private static void Want(byte[] sets, params ReadOnlySpan<byte> wanted)
    {
        foreach (var s in wanted)
        {
            sets[s] = 1;
        }
    }

    /// <summary>
    /// Body <paramref name="mon"/>'s model of kind <paramref name="kind"/> loaded: its sequences as read, the reader's loaded bits for the data sets (the reader is
    /// called with the filter on), then the fix-ups.
    /// </summary>
    // orig: LoadMonsterModel_ (monster.c); as the original behaves: Model_Read_ (model.c) with ebx 1 and _gDataSetFlag, then
    public static ModelAnimations Load(int mon, int kind, ModelTemplate? template, IReadOnlyList<AnimationSequence> read)
    {
        var (sets, flier) = DataSets(mon, template);
        var model = new ModelAnimations(read);
        model.Read(sets.Sets, filtered: true);
        FixUps(model, kind, template, flier);
        return model;
    }

    /// <summary>Body <paramref name="mon"/>'s model as the reader alone leaves it: its sequences and the loaded bits of its default data sets, no fix-ups.</summary>
    // orig: PCMChangeModel_ (pcmodel.c); SetModelReadDefaults_ with 2 for a member, then Model_Read_ with ebx 1
    public static ModelAnimations Read(int mon, IReadOnlyList<AnimationSequence> read)
    {
        var model = new ModelAnimations(read);
        model.Read(DataSets(mon, null).Sets.Sets, filtered: true);
        return model;
    }

    /// <summary>The loader's fix-ups after the read: by the kind passed, by the template's kind and flags, then by what is loaded.</summary>
    /// <param name="model">The model as read.</param>
    /// <param name="kind">The model kind the loader was given.</param>
    /// <param name="template">The body's template, or null (a member).</param>
    /// <param name="flier">The kind's flag from <see cref="DataSets"/>.</param>
    // orig: LoadMonsterModel_ (monster.c); as the original behaves (LoadMonMDLExtend_ before it touches no sequence); the
    // perspective flag (Part_PerspectiveFlag_), the radius at +0x69C and the overlays (Model_AddOverlay_, Model_DoneOverlays_) are not the sequences'
    public static void FixUps(ModelAnimations model, int kind, ModelTemplate? template, bool flier)
    {
        if (kind < FirstMonsterKind)
        {
            model.Copy(0x50, 0x67);
            model.Copy(0x21, 0x1F);
            if (model.IsLoaded(0xAB))
            {
                model.Split(0xAC, 0xAB, 5, 0x0F);
                model.Split(0xAD, 0xAB, 0x14, -1);
                model.Split(0xAB, 0xAB, -1, 5);
            }
            if (model.IsLoaded(0x9F))
            {
                model.Make(0xA8, 0x9F, 1);
            }
        }
        if (kind == RobedKindA)
        {
            model.Copy(0x46, 0x55);
            model.SetWords(0x46, action: 0xB4);
        }
        if (kind == RobedKindB)
        {
            model.Copy(0x46, 0x55);
            model.SetWords(0x46, action: 0x119);
        }
        if (template is { } t)
        {
            ByTemplate(model, t);
        }
        if (model.IsLoaded(0x1F))
        {
            if (flier)
            {
                model.Copy(0x21, 0x87);
            }
        }
        else if (flier && model.IsLoaded(0x87))
        {
            model.Copy(0x21, 0x87);
            model.Copy(0x1F, 0x87);
        }
        if (model.IsLoaded(0xB5))
        {
            model.Copy(0xC1, 0xB5);
            model.Copy(0xC2, 0xB5);
        }
        if (model.IsLoaded(0xC3))
        {
            model.Copy(0xC4, 0xC3);
            model.Copy(0xC5, 0xC3);
        }
    }

    // the template's fix-ups, in the loader's order
    // orig: LoadMonsterModel_ (monster.c); as the original behaves
    private static void ByTemplate(ModelAnimations model, ModelTemplate t)
    {
        switch (t.Model)
        {
            case Kind50:
                model.SetWords(0xE7, last: (ushort)(model.Sequences[0xE7].Last - 1));
                break;
            case Kind5E:
                model.SetWords(0, last: 0);
                break;
            case Kind74:
                model.SetWords(0x31, action: 0xC3);
                model.SetWords(0x32, action: 0xDC);
                model.SetWords(0x5A, action: 0xDC);
                model.SetWords(0x5B, action: 0xAB);
                model.SetWords(0x64, action: 0xF1);
                model.SetWords(0x6E, action: 0xF1);
                model.SetWords(0x96, action: 0x10B);
                break;
            case Kind47:
                model.Copy(0x93, 0x95);
                model.Copy(0x33, 0x3F);
                model.SetWords(0x64, action: 0xEA);
                break;
            case Kind30:
                model.Copy(0x5D, 0xC8);
                break;
            case Kind48 when t.NpcId == NpcWithReadyCopy:
                model.Copy(0, 0x87);
                break;
            case Kind4D or Kind5C:
                model.Copy(0x55, 0x14);
                break;
            case Kind45:
                model.Copy(0x21, 0);
                model.Copy(6, 0x1F);
                model.Copy(0x0B, 0x1F);
                model.Copy(0x32, 0x64);
                model.Copy(0x50, 0x64);
                model.Copy(0x6E, 0x64);
                break;
            case Kind36:
                model.Copy(0x21, 0);
                model.Copy(0x55, 0x14);
                break;
            case Kind44:
                model.Copy(0x21, 0x1F);
                model.Copy(0x96, 0xD2);
                model.Copy(0x7D, 0x66);
                model.Copy(0xFB, 0xFA);
                break;
            case Kind5A:
                model.Copy(0xFA, 0x1E);
                model.Copy(0x21, 0);
                break;
            case Kind1F or Kind67:
                model.Copy(0x19, 0x1C);
                model.Copy(0x1A, 0x1D);
                break;
            case Kind42:
                model.Copy(0x96, 0xAF);
                break;
            case Kind20 or Kind5D:
                model.Copy(0x67, 0x6D);
                model.Copy(0x50, 0x6D);
                model.Copy(0x32, 0x6D);
                model.Copy(0x1F, 0x87);
                model.Copy(0x88, 0x87);
                model.Copy(0xB4, 0x93);
                break;
            case Kind3F:
                model.Copy(0xAF, 0x88);
                model.Copy(0x91, 0x88);
                model.Copy(0x93, 0x88);
                model.Copy(0x1F, 0x87);
                model.Copy(0xB4, 0x92);
                break;
            case Kind21:
                model.Copy(0x55, 0x14);
                model.Split(0xFA, 0x91, 0, 0x18);
                break;
        }
        if ((t.SpecialFlags & OneSequence) != 0)
        {
            OneSequenceMoves(model);
        }
    }

    // a one-sequence critter: its ready is its walk where it has no ready, and every move (20, 85, 25 and 26 where empty, the walk 6, the run 11, 50) is its ready
    // orig: LoadMonsterModel_ (monster.c); as the original behaves (sequence 26 made empty first is set to frames 1 to 1)
    private static void OneSequenceMoves(ModelAnimations model)
    {
        if (model.Sequences[0].First == 0 && model.Sequences[0].Last == 0)
        {
            model.Copy(0, 6);
        }
        model.Copy(0x14, 0);
        model.Copy(0x55, 0);
        if (model.Sequences[0x19].First == 0)
        {
            model.Copy(0x19, 0);
        }
        if (model.Sequences[0x1A].First == 0)
        {
            model.Copy(0x1A, 0);
            model.SetWords(0x1A, first: 1, last: 1);
        }
        model.Copy(6, 0);
        model.Copy(0x0B, 0);
        model.Copy(0x32, 0);
    }
}
