using WW.Core.Collision;

namespace WW.Core.Physics;

/// <summary>One attach point of a model: where a held or stuck object sits in each of the model's frames, and how it is turned there.</summary>
/// <param name="FrameCount">The word at the entry's +0: 0 means the model does not have this point.</param>
/// <param name="Places">The entry's +4: a place per model frame, in the model's space.</param>
/// <param name="Turns">The entry's +8: a matrix per model frame.</param>
// orig: GraphObj_ValidAttach_ (graphobj.c); the 12-byte entries of model +0x694, as the original behaves
public sealed record AttachPoint(ushort FrameCount, IReadOnlyList<Vec3> Places, IReadOnlyList<Mat3> Turns);

/// <summary>
/// A model's attach points (hands, back, the places arrows stick) and the map from an object's animation frame to the model frame that holds the points; with
/// the functions that place an object at one of them, hang it there, and take it off.
/// </summary>
/// <param name="points">Model +0x694, model +0x690 of them (a byte).</param>
/// <param name="frameMap">Model +0x698: the model frame (a signed word) for each frame of the object.</param>
// orig: GraphObj_ValidAttach_, GraphObj_AttachObject_, GraphObj_UnAttachObject_
// orig: GraphObj_CalcAttachObj_ (graphobj.c)
// orig: GraphObj_CalcAttachBase_, GraphObj_SetOrigin_, MatrixToRotations_, ResolveArcSinCos_ (graphobj.c);
// as the original behaves; tests: WW.FunctionTests AttachAdapters
public sealed class ModelAttachments(IReadOnlyList<AttachPoint> points, IReadOnlyList<short> frameMap)
{
    private const double Pi = 3.141592653589793;

    /// <summary>How many attach points the model has.</summary>
    public int Count => points.Count;

    /// <summary>The attach points.</summary>
    public IReadOnlyList<AttachPoint> Points => points;

    /// <summary>Whether the model has the point: the byte <paramref name="part"/> below the count and the point's frames not 0.</summary>
    // orig: GraphObj_ValidAttach_ (graphobj.c); as the original behaves
    public bool Has(int part) => (byte)part < Count && points[(byte)part].FrameCount != 0;

    /// <summary>Where the object's attach point is in the world, in the frame it shows: the point's place turned by the object's matrix, plus the object's place.</summary>
    // orig: GraphObj_CalcAttachBase_ (graphobj.c); as the original behaves
    // C: the part is not checked against the count
    public Vec3 PointOf(WorldObject obj, int part)
    {
        var place = points[part].Places[frameMap[obj.Frame]];
        return VectorMath.Sum(obj.Position, Turned(place, obj.Orientation));
    }

    /// <summary>The object hangs on the attach point (when the byte <paramref name="part"/> is below the count).</summary>
    // orig: GraphObj_AttachObject_ (graphobj.c); as the original behaves
    public void Hang(WorldObject obj, int part, WorldObject? child)
    {
        if ((byte)part < Count)
        {
            obj.Parts[(byte)part] = child;
        }
    }

    /// <summary>What hangs on the attach point comes off, left where and as it hung: its place, matrix and angles from the point in the frame shown.</summary>
    // orig: GraphObj_UnAttachObject_ (graphobj.c); as the original behaves
    // C: an empty point would make the original write through a null object; here it throws
    public void TakeOff(WorldObject obj, int part)
    {
        if ((byte)part >= Count)
        {
            return;
        }
        Place(obj, (byte)part, obj.Parts[(byte)part]!);
        obj.Parts[(byte)part] = null;
    }

    /// <summary>The child is put where the attach point is: its place, its matrix (the point's turn times the object's), and the angles read back from that matrix.</summary>
    // orig: GraphObj_CalcAttachObj_ (graphobj.c); as the original behaves
    public void Place(WorldObject obj, int part, WorldObject child)
    {
        var frame = frameMap[obj.Frame];
        child.Position = VectorMath.Sum(obj.Position, Turned(points[part].Places[frame], obj.Orientation));
        child.Orientation = Mat3.Product(points[part].Turns[frame], obj.Orientation);
        (child.Pitch, child.Heading, child.Roll) = Rotations(child.Orientation);
    }

    /// <summary>
    /// The object's drawing origin is put at an attach point: the object moves so that the point's first frame lies where its place was. The point is noted
    /// in <see cref="WorldObject.OriginAttach"/>; a point the model does not have moves nothing.
    /// </summary>
    // orig: GraphObj_SetOrigin_ (graphobj.c); as the original behaves
    // C: the matrix is turned by the point's first turn (transposed) only to turn the point, then restored; the move is made as place + (place - (place - p)),
    // C: each step rounded; below -1 or not below the count the original stops the game (D6Err_); -1 reads the entry before the table (the heap's), here refused
    public void SetOrigin(WorldObject obj, int attach)
    {
        if (attach < 0 || attach >= Count)
        {
            throw new InvalidOperationException($"attach point {attach} of {Count}: the original stops (D6Err_) or reads before the table");
        }
        obj.OriginAttach = attach;
        var point = points[attach];
        if (point.FrameCount == 0)
        {
            return;
        }
        var turned = Mat3.Product(point.Turns[0].Transposed(), obj.Orientation);
        var p = Turned(point.Places[0], turned);
        var was = obj.Position;
        var moved = VectorMath.Delta(p, was);
        obj.Position = VectorMath.Sum(was, VectorMath.Delta(moved, was));
    }

    /// <summary>A place turned by a matrix (a row vector times it).</summary>
    // orig: Vec3_MulMat3Copy_ (vector.c); as the original behaves: each component adds m[1][c] y to m[0][c] x first, then m[2][c] z
    public static Vec3 Turned(Vec3 v, Mat3 m) => new(
        (float)((double)m.M10 * v.Y + (double)m.M00 * v.X + (double)m.M20 * v.Z),
        (float)((double)m.M11 * v.Y + (double)m.M01 * v.X + (double)m.M21 * v.Z),
        (float)((double)m.M12 * v.Y + (double)m.M02 * v.X + (double)m.M22 * v.Z));

    /// <summary>The three angles (radians) a matrix is turned by, each from a sine and a cosine that may disagree, the nearer reading of the two taken.</summary>
    // orig: MatrixToRotations_ (graphobj.c); as the original behaves
    // C: the cosine of the middle angle is taken of its unrounded arc sine and stored as a float; each ratio is stored as a float and clamped: above 1.0 by its
    // C: bits (a signed compare, so negatives pass), below -1.0 by an fcomp (a NaN becomes -1.0); the arc sines and cosines are stored as floats
    public static (float X, float Y, float Z) Rotations(Mat3 m)
    {
        var middle = X87.Asin(m.M01);
        var cosine = (float)X87.CosOfAsin(m.M01);
        var x = Resolve((float)X87.Asin(Clamp((float)(-(double)m.M21 / cosine))), (float)X87.Acos(Clamp((float)((double)m.M11 / cosine))));
        var y = Resolve((float)X87.Asin(Clamp((float)(-(double)m.M02 / cosine))), (float)X87.Acos(Clamp((float)((double)m.M00 / cosine))));
        var z = Resolve((float)middle, (float)X87.Acos(Clamp((float)((double)m.M11 / X87.Cos(x)))));
        return (x, y, z);
    }

    // C: cmp of the bits with 1.0's, jle; then fcomp -1.0, jae
    private static float Clamp(float ratio)
    {
        if (X87.BitsAbove(ratio, 1f))
        {
            ratio = 1f;
        }
        return X87.AboveOrEqual(ratio, -1.0) ? ratio : -1f;
    }

    /// <summary>The angle a cosine's arc gives, signed by the sine: of |c - s|, |c + s| and |c - (pi - s)|, the cosine's arc stands when the nearest is not |c + s|.</summary>
    // orig: ResolveArcSinCos_ (graphobj.c); as the original behaves
    // C: the three distances are stored as floats; jae at each test, so a NaN counts as the smaller
    private static float Resolve(float sine, float cosine)
    {
        var minus = (float)X87.Abs((double)cosine - sine);
        var plus = (float)X87.Abs((double)cosine + sine);
        var mirrored = (float)X87.Abs((double)cosine - (Pi - sine));
        var nearer = X87.AboveOrEqual(minus, mirrored) ? mirrored : minus;
        return X87.AboveOrEqual(nearer, plus) ? -cosine : cosine;
    }
}
