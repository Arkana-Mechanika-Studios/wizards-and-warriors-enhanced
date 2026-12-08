using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Composition;

/// <summary>What a creature's look asks of its template (the creature table's type) and of its body's polygon groups, which the scene draws.</summary>
// new: the composition of IAppearanceSeams over the walk's creature table
public sealed class WalkAppearanceSeams(CreatureTable table) : IAppearanceSeams
{
    /// <inheritdoc/>
    // C: the template's word +0x88 (the type's Shadow)
    public short TemplateShadow(int mon) => table[mon].Type!.Shadow;

    /// <inheritdoc/>
    // C: the template's word +0xB0 (the type's TypeId)
    public short TemplateModel(int mon) => table[mon].Type!.TypeId;

    /// <inheritdoc/>
    /// <remarks>Presentation: the shadow texture is made ready by the renderer; the walk draws none.</remarks>
    public void SetShadowTexture(int texture)
    {
    }

    /// <inheritdoc/>
    /// <remarks>The body's group table, made as long as its model's first part has groups (<see cref="WorldObject.CreatePolygonGroups"/>).</remarks>
    // C: the byte +0x88 of the model's first part, the length GraphObj_Create_ gives the table
    public int PolygonGroups(WorldObject body) => body.PolygonGroups.Length;

    /// <inheritdoc/>
    // orig: GraphObj_HidePolys_ (graphobj.c); C# (WorldObject.SetPolygonGroup)
    public void HidePolygons(WorldObject body, int group, bool flag) => body.SetPolygonGroup(group, flag ? (byte)1 : (byte)0);
}
