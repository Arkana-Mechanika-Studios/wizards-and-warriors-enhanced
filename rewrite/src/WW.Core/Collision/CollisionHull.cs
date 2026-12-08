namespace WW.Core.Collision;

/// <summary>A plane of an indoor model: a point p is in front when <c>p · Normal - Distance</c> is above zero.</summary>
// new: named form of BSPPLANE (bspfile.h); its planar-type field is not read by collision
public readonly record struct HullPlane(Vec3 Normal, float Distance);

/// <summary>A node of a clipping hull: a negative child is a contents code, any other the index of the next node.</summary>
// new: named form of the 8-byte clip node of BSPFILE (bspfile.h): plane number, then the two children
public readonly record struct HullNode(int Plane, short Front, short Back);

/// <summary>
/// What collision reads of an indoor model file: the planes, the hull trees and where each model's hulls start. Built by Content; Core never sees
/// the file's layout.
/// </summary>
// new: the part of BSPFILE (bspfile.h) that collision queries use, as named data
public sealed class CollisionHull(HullPlane[] planes, HullNode[] nodes, int[][] headNodes, HullNode[] drawNodes, int[] leafContents)
{
    /// <summary>Contents code of open air: the only one a hull-point test accepts.</summary>
    public const short Empty = -1;

    /// <summary>Contents code of solid rock: the only one that stops a segment.</summary>
    public const short Solid = -2;

    /// <summary>The planes, by plane number.</summary>
    public HullPlane[] Planes { get; } = planes;

    /// <summary>The nodes of all hull trees, by node number.</summary>
    public HullNode[] Nodes { get; } = nodes;

    /// <summary>For each model of the file, the root node of each hull (four per model; hull 0 is the visible tree).</summary>
    public int[][] HeadNodes { get; } = headNodes;

    /// <summary>The nodes of the visible tree (hull 0): a negative child <c>c</c> is leaf <c>~c</c>, not a contents code.</summary>
    public HullNode[] DrawNodes { get; } = drawNodes;

    /// <summary>The contents code of each leaf of the visible tree.</summary>
    public int[] LeafContents { get; } = leafContents;

    /// <summary>The number of models in the file.</summary>
    public int ModelCount => HeadNodes.Length;
}
