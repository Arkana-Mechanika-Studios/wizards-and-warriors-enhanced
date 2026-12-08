using WW.Core.Physics;

namespace WW.Core.Events;

/// <summary>What moving a creature into another BSP reaches outside the event state.</summary>
// new: the outside calls of TranslateToBSP_ (events.c)
public interface IBspTranslationSeams
{
    /// <summary>The level's areas: which interior holds a point, and whose map rectangle.</summary>
    // new: the one service in place of the per-caller InBSPArea_ and InBSPBounds_ seams
    ILevelAreas Areas { get; }

    /// <summary>Where a loaded BSP slot's origin lies in the world (BSPFILE +0x118EC).</summary>
    // orig: bspListBSP (bspfile.c)
    Vec3 Origin(int bsp);

    /// <summary>Open air of the BSP's own model near a point, at one radius: the offset to it (<see cref="BspTranslation.FindValidSpace"/>).</summary>
    // orig: FindValidBspSpace_ (events.c); C#: BspTranslation.FindValidSpace
    bool FindValidSpace(int bsp, Vec3 point, int radius, out Vec3 offset);

    /// <summary>The creature's object leaves the object grid at the creature's place.</summary>
    // orig: RemOList_ (olist.c); C#: ObjectGrid.Remove
    void LeaveGrid(int creature);

    /// <summary>The creature's object enters the object grid at the creature's place.</summary>
    // orig: AddOList_ (olist.c); C#: ObjectGrid.Add
    void EnterGrid(int creature);

    /// <summary>The creature's object's collision base is put at the creature's place.</summary>
    // orig: GraphObj_CalcCollBase_ (graphobj.c); C#: WorldObject.SetCollisionBase
    void PlaceCollisionBase(int creature);

    /// <summary>The creature's object follows its creature.</summary>
    // orig: SetMonsterGraphObject_ (monster.c) seam
    void SyncCreatureObject(int creature);

    /// <summary>The creature's mount or rider follows it.</summary>
    // orig: SetMonsterMount_ (monster.c) seam
    void Mount(int creature);

    /// <summary>The sky is chosen again on the next frame (the camera's creature moved).</summary>
    // orig: gResetSkyFlag (d6spoke.c) set to 1
    void ResetSky();

    /// <summary>The other players are told the creature moved into another BSP.</summary>
    // orig: NetMsg_MONXLATE_ (network.c) seam
    void TellTranslate(int creature);
}

/// <summary>Where the event code's GOTOBSP and GOTOBSPTERR go.</summary>
// orig: TranslateToBSP_ (events.c); C#: BspTranslation
public interface IBspEntrance
{
    /// <summary>Moves creature <paramref name="who"/> into BSP slot <paramref name="bsp"/>, its path from nav point index <paramref name="navFrom"/> to <paramref name="navTo"/>.</summary>
    void Translate(int who, int bsp, int navFrom, int navTo);
}

/// <summary>
/// The entrance <c>GOTOBSP</c>/<c>GOTOBSPTERR</c> takes: a creature standing in one interior is moved into another, by the difference of the two BSPs' origins (the
/// same spot of a copy of the place), with its path finder pointed at the target's nav points, then nudged into the nearest open space.
/// </summary>
// orig: TranslateToBSP_, FindValidBspSpace_ (events.c)
// as the original behaves; tests: WindowAdapters (function tests)
public sealed class BspTranslation(EventWorld w, IBspTranslationSeams seams) : IBspEntrance
{
    // orig: TranslateToBSP_ (events.c); the floats (128.0: below it the radius doubles) and (2.0)
    // orig: TranslateToBSP_ (events.c); the double (128.0: from there on it is added); FindValidBspSpace_'s steps
    private const float FirstRadius = 16f;          // 0x41800000
    private const float DoublingEnds = 128f;
    private const double RadiusStep = 128.0;
    private const float LastRadius = 1024f;         // 0x44800000: the search ends once the radius reaches it
    private const short NotRiding = -1;

    // the three steps of each axis the search tries, in this order
    private static ReadOnlySpan<float> Steps => [0f, 1f, -1f];

    /// <summary>
    /// Moves creature <paramref name="who"/> into BSP slot <paramref name="bsp"/>: from the interior it stands in (none, or the same one: nothing happens), by the
    /// two origins' difference; its path state starts at nav point <paramref name="navFrom"/> towards <paramref name="navTo"/> (0: the one it was walking to).
    /// </summary>
    // orig: TranslateToBSP_ (events.c); as the original behaves
    public void Translate(int who, int bsp, int navFrom, int navTo)
    {
        if (who < 0)
        {
            return;
        }
        var c = w.Creatures[who];
        if (c.InUse == 0 || c.Riding != NotRiding)
        {
            return;
        }
        var from = seams.Areas.AreaAt(c.Position);
        if (from == -1 || from == bsp)
        {
            return;
        }
        // C: the six path words: +0xB0 the nav point it is at, +0xB2 the one it goes to (or the one +0xB8 held), the rest and +0xA8, +0xAC cleared
        var path = c.PathState;
        path[0] = unchecked((short)navFrom);
        path[1] = navTo != 0 ? unchecked((short)navTo) : path[4];
        path[2] = 0;
        path[3] = 0;
        path[4] = 0;
        c.PathCost = 0;
        c.PathWait = 0;
        path[5] = 0;
        seams.LeaveGrid(who);
        var source = seams.Origin(from);
        var target = seams.Origin(bsp);
        var p = c.Position;
        p = new Vec3(p.X - source.X, p.Y - source.Y, p.Z - source.Z);           // Vec3_SubVec3_
        p = new Vec3(p.X + target.X, p.Y + target.Y, p.Z + target.Z);           // Vec3_AddVec3_
        var radius = FirstRadius;
        bool found;
        Vec3 offset;
        do
        {
            radius = radius >= DoublingEnds ? (float)(radius + RadiusStep) : radius * 2f;
            found = seams.FindValidSpace(bsp, p, (int)radius, out offset);       // __CHP then fistp: truncation (the radius is whole anyway)
        }
        while (!found && radius < LastRadius);
        if (found)
        {
            p = new Vec3(p.X + offset.X, p.Y + offset.Y, p.Z + offset.Z);
        }
        c.Position = p;
        seams.EnterGrid(who);
        seams.PlaceCollisionBase(who);
        seams.SyncCreatureObject(who);
        if (c.Mount != NotRiding)
        {
            seams.Mount(who);
        }
        if (who == w.CameraMan)
        {
            seams.ResetSky();
        }
        seams.TellTranslate(who);
    }

    /// <summary>
    /// Looks for open air around <paramref name="point"/> (<paramref name="isOpen"/>: World2BspTrans_ then ValidBSPPoint_ on the BSP's own model): every offset of 0,
    /// +<paramref name="radius"/> and -<paramref name="radius"/> on each axis, z outermost, then x, then y; the first open one is <paramref name="offset"/>.
    /// </summary>
    // orig: FindValidBspSpace_ (events.c); as the original behaves; World2BspTrans_ then ValidBSPPoint_ with record flag 0 (BspArea.IsOpenAt in the walk)
    public static bool FindValidSpace(Vec3 point, int radius, out Vec3 offset, Func<Vec3, bool> isOpen)
    {
        foreach (var z in Steps)
        {
            foreach (var x in Steps)
            {
                foreach (var y in Steps)
                {
                    offset = new Vec3(radius * x, radius * y, radius * z);
                    if (isOpen(new Vec3(point.X + offset.X, point.Y + offset.Y, point.Z + offset.Z)))
                    {
                        return true;
                    }
                }
            }
        }
        offset = new Vec3(radius * -1f, radius * -1f, radius * -1f);       // the last offset tried stays in the caller's vector (a radius of 0 leaves -0.0)
        return false;
    }
}
