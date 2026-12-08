using System.Numerics;

namespace WW.Runner.Assets;

/// <summary>
/// Where a floating model's sprite is drawn: the first part's widest sprite (<see cref="ModelMesh.Floated"/>) of a model whose
/// prop floats (<see cref="PropModels.Floats"/>), placed with the object, then moved <see cref="Pull"/> world units towards the eye along the line from the object's
/// own place to the eye (the whole line: its height is not halved, unlike a tree's crown). It is then drawn as the model's other sprites are, so it stands in front of
/// what lies up to about 1024 units before it (its own trunk too) and is larger on the screen.
/// </summary>
// orig: Part_Draw_, Part_DrawPerspec_ (model.c); a sprite polygon of a part with flag 0x80 that is the part's widest (+0xBC) gets the
// distance 1024.0 (0 for any other), handed to Part_DrawSpriteLocY_ (part flag 0x20) or Part_DrawSprite_
// orig: Part_DrawSpriteLocY_ (model.c); (object place +0x08 - camera place) through VectorNormalize_, Vec3_MulScalar_ by the distance,
// taken off each of the four corners (Vec3_SubVec3_) before Camera_TransformVert_: the square moves towards the camera along that line
// orig: Part_DrawSprite_ (model.c); there the distance is taken off the centre's camera z instead. Not ported: the one floating prop of the shipped
// game, the sequoia (D6PROP.DAT record 4), also has the y-lock bit (+0x21 bit 4, Part_YLockSprite_), so it takes Part_DrawSpriteLocY_'s way
// UNCERTAIN: our sprites face the camera whole (as every model sprite of ours); the original's y-locked square turns about the vertical only
public static class FloatSprite
{
    /// <summary>How far the sprite moves towards the eye, in world units (as a tree's crown: <see cref="TreeCrown.Pull"/>).</summary>
    public const float Pull = TreeCrown.Pull;

    /// <summary>The sprite's centre moved towards the eye along the line from the object's place; the centre itself when the object is at the eye.</summary>
    /// <param name="sprite">The sprite's centre in the world (its vertex placed with the object).</param>
    /// <param name="place">The object's own place in the world.</param>
    /// <param name="eye">The eye in the world.</param>
    public static Vector3 Pulled(Vector3 sprite, Vector3 place, Vector3 eye)
    {
        var toEye = eye - place;
        var length = toEye.Length();
        return length <= 0f ? sprite : sprite + (Pull / length * toEye);
    }
}
