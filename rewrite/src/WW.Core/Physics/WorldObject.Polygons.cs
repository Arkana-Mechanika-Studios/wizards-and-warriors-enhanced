namespace WW.Core.Physics;

// new: polygon group visibility on the live model
public sealed partial class WorldObject
{
    /// <summary>The model's per-object group bytes. A nonzero group is shown.</summary>
    public byte[] PolygonGroups { get; private set; } = [];

    /// <summary>Creates the object's visibility table. Group zero is on, and containers start with their lid on.</summary>
    // orig: GraphObj_Create_ (graphobj.c), LoadPropObject_ (scenload.c)
    public void CreatePolygonGroups(int count, bool container)
    {
        PolygonGroups = new byte[count];
        SetPolygonGroup(0, 1);
        if (container)
        {
            SetPolygonGroup(1, 1);
        }
    }

    /// <summary>Sets a group if the first linked model part has it.</summary>
    // orig: GraphObj_HidePolys_ (graphobj.c)
    public void SetPolygonGroup(int group, byte value)
    {
        if ((uint)group < PolygonGroups.Length)
        {
            PolygonGroups[group] = value;
        }
    }
}
