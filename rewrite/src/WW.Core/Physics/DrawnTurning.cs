namespace WW.Core.Physics;

/// <summary>
/// The part of the terrain's drawing that writes the rules' state: the turning objects near the camera are drawn each frame, and a ship's body takes its
/// rocking from its turning object as it is drawn (its roll and pitch, and a drawing matrix built from them). A ship out of the camera's cells stays level.
/// </summary>
// new: holds the rule half of Terrain_Draw_'s turning objects and of Model_Draw_'s ship tilt; the drawing itself is presentation's
public static class DrawnTurning
{
    private const uint ShipKind = 2;
    private const int SkippedLight = 8;

    /// <summary>The turning objects gathered around the camera are drawn: each body whose light level (the high four bits of +0x75) is not 8.</summary>
    // orig: Terrain_Draw_ (terrain.c); its GatherRotObjects_ and post objects' Model_Draw_ calls, as the original behaves (both its paths reach them)
    // C: the bodies join gPostObjs, which the drawing may have filled already, and are drawn last to first; UNCERTAIN: no other post object has a
    // turning object in the sessions recorded (the tilt only reads the body's own); GraphObj_GetTL_ is the word at +0x74's high four bits
    public static void Run(TurningObjects turning, Vec3 camera)
    {
        var near = turning.Gather(camera);
        for (var i = near.Count - 1; i >= 0; i--)
        {
            if (near[i].Body.LightFlags >> 4 != SkippedLight)
            {
                Tilt(near[i].Body);
            }
        }
    }

    /// <summary>A drawn body with a ship's turning object takes its roll and pitch, and its matrix is built from its heading, roll and pitch.</summary>
    // orig: Model_Draw_ (model.c); as the original behaves, tests: WW.FunctionTests Faithful1Adapters
    // C: its head: the visible byte +0x7D, the roll +0x1C from the ROTOBJ's +0x14,
    // C: the pitch +0x14 from its +0x1C, Mat3_Identity_ then the computed turns about y, z and x into +0x2C; UNCERTAIN: its prop effect status
    // C: (PropEFX_ModelDrawSTATUS_ for a word at +0xA8 other than -1) and the camera's own object too close (scam_ObjTooClose_) are taken as drawn
    public static void Tilt(WorldObject body)
    {
        if (body.Visible == 0 || !Rocks(body))
        {
            return;
        }
        var t = body.Turning!;
        body.Roll = t.Roll;
        body.Pitch = t.Pitch;
        body.Orientation = Mat3.TurnXComputed(Mat3.TurnZComputed(Mat3.TurnYComputed(Mat3.Identity, body.Heading), body.Roll), body.Pitch);
    }

    /// <summary>Whether the body is a ship's: its turning object rocks it, so its drawing matrix is its own, not its creature's angles.</summary>
    // orig: Model_Draw_ (model.c); its test of the ROTOBJ's flag bit 2 (+8)
    public static bool Rocks(WorldObject body) => body.Turning is { } t && (t.Flags & ShipKind) != 0;
}
