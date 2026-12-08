using WW.Core.Creatures;

namespace WW.Core.Physics;

/// <summary>
/// What each frame of a model's animation does to the object that shows it: a move from the object's place (the root motion, in the model's axes) and a turn
/// (angles about x, y and z, in steps). They are the 28-byte frame records of the model's first part: the vertices of a frame leave them out, so an object
/// that follows its creature is put where the frame says (<c>SetMonsterGraphObject_</c>): a creature's body crouches, leans and steps with its animation.
/// </summary>
/// <param name="turns">Each file frame's turn angles (record +4, +8, +0xC: x, y, z).</param>
/// <param name="moves">Each file frame's move (record +0x10, +0x14, +0x18).</param>
/// <param name="heights">Each file frame's height (<c>CalcModelHeight_</c>); null: not kept.</param>
// orig: GraphObj_ApplyFrameTransforms_ (graphobj.c); model +0x68C (the head of the part list: the file's last part), part +0x90 (its frame records)
public sealed class ModelFrameMotion(IReadOnlyList<Vec3> turns, IReadOnlyList<Vec3> moves, IReadOnlyList<float>? heights = null)
{
    /// <summary>The model's height in a file frame (its highest vertex, at least 0); null when the frame's height is not kept.</summary>
    // orig: CalcModelHeight_ (model.c); kept per frame at the load (C#: Model.Height)
    public float? Height(int frame) => heights is not null && (uint)frame < (uint)heights.Count ? heights[frame] : null;

    /// <summary>The bits of the call's flags that leave out the move's x, y or z.</summary>
    public const int NoX = 1, NoY = 2, NoZ = 4;

    /// <summary>
    /// An object that follows its creature takes the frame it shows (off any turning object): moved and turned by it, the forward move left out while the creature
    /// walks (action 1) or plays its walk, which moves the creature itself.
    /// </summary>
    // orig: SetMonsterGraphObject_ (monster.c); as the original behaves: GraphObj_ApplyFrameTransforms_ (graphobj.c) (Apply)
    // C: the walk's sequence is Anim_Walk_ asked 6 (C#: AnimationChoices.WalkSequence); the move is added x, z, y, each rounded to a float
    public static void Follow(WorldObject body, Creature c, TrigTables trig)
    {
        if (body.HasTurningObject || body.FrameMotion is not { } motion)
        {
            return;
        }
        var walking = c.Action == CreatureAction.Walking || c.AnimSeq == Creatures.AnimationChoices.WalkSequence(c, body.Animations, AskedWalk);
        var offset = motion.Apply(body, walking ? NoZ : 0, trig);
        body.Position = Collision.VectorMath.Sum(body.Position, offset);
    }

    private const int AskedWalk = 6;

    /// <summary>How many frames the records cover.</summary>
    public int Count => moves.Count;

    /// <summary>
    /// The frame the object shows applied to it: the move, less the axes <paramref name="dropped"/> names, turned by the object's matrix, is returned; the
    /// object's matrix is turned by the frame's angles (about y, then z, then x, each cut to a whole step).
    /// </summary>
    // orig: GraphObj_ApplyFrameTransforms_ (graphobj.c); as the original behaves
    // C: the move is turned by the matrix before the matrix is turned (Vec3_MulMat3Copy_, then Mat3_MulMat3_ of the frame's turn into the object's matrix);
    // C: a frame past the records reads past the original's table (the heap's): here it moves and turns nothing
    public Vec3 Apply(WorldObject obj, int dropped, TrigTables trig)
    {
        var (offset, orientation) = Applied(obj.Frame, obj.Orientation, dropped, trig);
        obj.Orientation = orientation;
        return offset;
    }

    /// <summary>
    /// Frame <paramref name="frame"/> applied to an object of orientation <paramref name="orientation"/>: the move (less the axes <paramref name="dropped"/> names)
    /// turned by it, and the orientation turned by the frame's angles; a frame past the records moves and turns nothing.
    /// </summary>
    // orig: GraphObj_ApplyFrameTransforms_ (graphobj.c); as the original behaves
    public (Vec3 Offset, Mat3 Orientation) Applied(int frame, Mat3 orientation, int dropped, TrigTables trig)
    {
        if ((uint)frame >= (uint)moves.Count)
        {
            return (default, orientation);
        }
        var move = moves[frame];
        move = new Vec3((dropped & NoX) != 0 ? 0f : move.X, (dropped & NoY) != 0 ? 0f : move.Y, (dropped & NoZ) != 0 ? 0f : move.Z);
        var offset = ModelAttachments.Turned(move, orientation);
        var angles = turns[frame];
        // C: Mat3_Identity_, then Mat3_RotateY_, Mat3_RotateZ_, Mat3_RotateX_ of the chopped angles (fld, __CHP, fistp)
        var turn = trig.TurnX(trig.TurnZ(trig.TurnY(Mat3.Identity, X87.Chop(angles.Y)), X87.Chop(angles.Z)), X87.Chop(angles.X));
        return (offset, Mat3.Product(turn, orientation));
    }
}
