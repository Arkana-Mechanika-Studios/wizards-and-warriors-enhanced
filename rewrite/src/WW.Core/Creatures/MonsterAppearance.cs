using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>What a creature's look asks of its template, its model and the drawing.</summary>
// new: the boundary of MonsterAppearance; each member names the original's call or field it stands for
public interface IAppearanceSeams
{
    /// <summary>The shadow texture of the creature's template, -1 for no shadow.</summary>
    // C: the template's word +0x88
    short TemplateShadow(int mon);

    /// <summary>The model kind of the creature's template.</summary>
    // C: the template's word +0xB0
    short TemplateModel(int mon);

    /// <summary>The shadow texture is made ready.</summary>
    // orig: Set_ShadowTexture_ (mshadow.c) seam: drawing
    void SetShadowTexture(int texture);

    /// <summary>The number of polygon groups of the body's model (its hair and head parts).</summary>
    // C: the byte +0x88 of the model data at the pointer +0x68C of the model; seam: the models
    int PolygonGroups(WorldObject body);

    /// <summary>A polygon group of the body's model is set by the call's last argument: 0 for the groups taken first, 1 for the one asked for (meaning UNCERTAIN: hide and show).</summary>
    // orig: GraphObj_HidePolys_ (graphobj.c) seam: the models
    void HidePolygons(WorldObject body, int group, bool flag);
}

/// <summary>A creature's model kind and shadow, and which of its model's hair and eye groups show.</summary>
// orig: MyMONModel_, SetMonsterShadow_, TwiddleHair_, TwiddleEyes_ (monster.c); as the original behaves
// tests: WW.FunctionTests Logic1AdaptersB, Anims1Adapters
public sealed class MonsterAppearance(CreatureTable table, IAppearanceSeams seams)
{
    private const int HairGroupsShown = 5, FirstEyeGroup = 5, EyeGroupsEnd = 9;
    private const byte ShipForm = 3;
    private const int ShipModel = 0x77;
    private const int NoShadow = -1;

    /// <summary>The model kind of a creature: its template's, but a creature in form 3 (<c>FadeMode</c>'s byte) is the ship's model 119.</summary>
    // orig: MyMONModel_ (monster.c); as the original behaves
    // C: the byte is +0x278, named FadeMode in the field map; the original's two other branches (0 and the rest) load the same template word
    public int ModelOf(int mon) => table[mon].FadeMode == ShipForm ? ShipModel : seams.TemplateModel(mon);

    /// <summary>The creature's body takes its template's shadow: the byte +0x7E is the texture and the texture is made ready unless there is none (-1).</summary>
    // orig: SetMonsterShadow_ (monster.c); as the original behaves
    // C: a creature with no template has the texture 0 (the original's register is still 0)
    public void SetShadow(int mon, WorldObject body)
    {
        var texture = table[mon].HasTemplate ? seams.TemplateShadow(mon) : 0;
        body.ShadowTexture = unchecked((byte)texture);
        if (texture != NoShadow)
        {
            seams.SetShadowTexture(texture);
        }
    }

    /// <summary>
    /// The hair groups of a body's model: groups 1 up to the fifth (or the model's last) are set with flag 0, then group <paramref name="show"/> is set with flag 1 when it is
    /// within them.
    /// </summary>
    // orig: TwiddleHair_ (monster.c); as the original behaves
    public void Hair(WorldObject body, int show)
    {
        var present = seams.PolygonGroups(body);
        var groups = present < HairGroupsShown ? present : HairGroupsShown;
        for (var group = 1; group < groups; group++)
        {
            seams.HidePolygons(body, group, false);
        }
        if (show >= 1 && groups > show)
        {
            seams.HidePolygons(body, show, true);
        }
    }

    /// <summary>
    /// The eye groups of a body's model: groups 5 up to the ninth (or the model's last) are set with flag 0, then group <paramref name="frame"/> is set with flag 1 when it is
    /// 5 or more and within them.
    /// </summary>
    // orig: TwiddleEyes_ (monster.c); as the original behaves; tests: fq_cs_specs_anims1 (Anims1Adapters)
    public void Eyes(WorldObject body, int frame)
    {
        var present = seams.PolygonGroups(body);
        var groups = present < EyeGroupsEnd ? present : EyeGroupsEnd;
        for (var group = FirstEyeGroup; group < groups; group++)
        {
            seams.HidePolygons(body, group, false);
        }
        if (frame >= FirstEyeGroup && groups > frame)
        {
            seams.HidePolygons(body, frame, true);
        }
    }
}
