using System.Numerics;

namespace WW.Runner.Assets;

/// <summary>
/// Where the crown of a tree standing on a drawn tile is drawn: the model's widest sprite (<see cref="ModelMesh.Crown"/>), placed
/// with the tree, then moved <see cref="Pull"/> world units towards the eye along the line to it, that line's height halved first (not made whole again); a crown
/// whose moved centre is nearer the eye than <see cref="NearestDistance"/> is not drawn (the original: nearer along the view; ours: nearer at all, so that turning
/// or looking up and down never takes a crown away). It is drawn as a camera-facing square of the sprite's size,
/// in front of what lies up to about 1024 units before the tree, and so larger on the screen than the tree's own place would make it.
/// </summary>
// orig: AddTreeSprite_ (tnew.c); called by RenderTile_ (tnew.c) for each object of class 1 on a drawn tile, without the 3D card
// as the original behaves: (eye - crown) through VectorNormalize_, its y times dbl_5C840D (0.5), VectorScale_ by 1024.0 (0x44800000), added to the crown; Camera_TransformVert_,
// then a camera z below 512.0 (0x44000000, compared as an integer) leaves it out (DEVIATION, Pop 1: ours compares the distance to the eye, which the view's
// heading and pitch do not change: by camera z a near crown vanished at the edges of our wider view while turning, and above while looking down); with gPCCamFlag and g_NewCameraFlag both set the bound is 2048.0 (0x45000000),
// but this executable never sets gPCCamFlag (ViewCamera), so that bound is not ported. The square goes into the terrain's polygons (Terrain_AddPoly_, kind 1).
public static class TreeCrown
{
    /// <summary>How far the crown moves towards the eye, in world units.</summary>
    public const float Pull = 1024f;

    /// <summary>The nearest distance from the eye a moved crown is drawn at.</summary>
    public const float NearestDistance = 512f;

    /// <summary>The crown's centre moved towards the eye; the centre itself when it is at the eye.</summary>
    /// <param name="crown">The crown's centre in the world (the sprite's vertex placed with the tree).</param>
    /// <param name="eye">The eye in the world.</param>
    public static Vector3 Pulled(Vector3 crown, Vector3 eye)
    {
        var toEye = eye - crown;
        var length = toEye.Length();
        if (length <= 0f)
        {
            return crown;
        }
        var direction = toEye / length;
        return crown + (Pull * new Vector3(direction.X, direction.Y * 0.5f, direction.Z));
    }

    /// <summary>Whether a moved crown is drawn: its centre <see cref="NearestDistance"/> or more from the eye, whichever way the view looks.</summary>
    /// <param name="at">The moved crown's centre (<see cref="Pulled"/>).</param>
    /// <param name="eye">The eye in the world.</param>
    public static bool Shown(Vector3 at, Vector3 eye) => Vector3.Distance(at, eye) >= NearestDistance;
}
