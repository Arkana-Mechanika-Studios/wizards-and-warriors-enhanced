using WW.Core.Items;
using WW.Core.World;

namespace WW.Core.Events;

/// <summary>A box of places: its low corner and its high corner.</summary>
/// <param name="Low">The corner with the smallest coordinates.</param>
/// <param name="High">The corner with the largest coordinates.</param>
// new: the obelisk level's bounds are six floats each (low x, y, z, then high x, y, z)
public readonly record struct PlaceBox(Vec3 Low, Vec3 High);

/// <summary>The obelisk level's fixed places, relative to the origin of its second BSP space, as the EXE holds them.</summary>
/// <param name="Beams">The 13 points the light beams run between.</param>
/// <param name="Obelisks">The 10 boxes in which an obelisk object lights its beam.</param>
/// <param name="Altar">The altar's box, which no creature may stand in.</param>
/// <param name="Proximity">The box a party member must stand in beside the altar.</param>
// orig: _gBeamFixed, _ObeliskFixed, _AltarFixed, _AltarProxFixed (events.c)
public sealed record ObeliskPlaces(IReadOnlyList<Vec3> Beams, IReadOnlyList<PlaceBox> Obelisks, PlaceBox Altar, PlaceBox Proximity);

/// <summary>The work of the obelisk level's rules that lies outside them: its light beams (effects), and a log line.</summary>
// orig: EFX_Init_, EFX_End_ (efx.c), D6Debug_ (deep6.c); a beam is an effect record of kind 45
public interface IObeliskSeams
{
    /// <summary>How many BSPs are loaded (<c>bspListN</c>).</summary>
    // orig: _bspListN (bspfile.c)
    int BspCount { get; }

    /// <summary>Whether BSP slot <paramref name="bsp"/> is loaded (<c>bspListBSP[n] != 0</c>).</summary>
    // orig: _bspListBSP (bspfile.c)
    bool BspLoaded(int bsp);

    /// <summary>The origin of the second BSP space in the world (its BSPFILE +0x118EC).</summary>
    // orig: _bspListBSP (bspfile.c)
    Vec3 ShrineOrigin();

    /// <summary>Starts a beam between two points; its effect slot.</summary>
    // orig: EFX_Init_ (particle.c); kind 0x2D, the two points through stack locals
    int StartBeam(Vec3 from, Vec3 to);

    /// <summary>A beam's effect ends.</summary>
    // orig: EFX_End_ (efx.c)
    void EndBeam(int effect);

    /// <summary>The creature a beam's effect has hit (<c>gEffect[slot]</c> +0x74): below 0 none yet (-2) or none in range (-1).</summary>
    // orig: _gEffect (efx.c)
    int BeamTarget(int effect);

    /// <summary>The second BSP space is not loaded, so the shrine's places cannot be set.</summary>
    // orig: D6Debug_ "DEEP6: INIT_OBELISK SHRINE BSP NOT LOADED!"
    void ShrineNotLoaded();
}

/// <summary>
/// The obelisk level (spoke 10): its places in the world, which of its 13 light beams are lit (an obelisk object standing in its box lights the next beam),
/// and the altar's world state once the last beam is lit and nobody stands at the altar.
/// </summary>
// orig: InitObelisks_, HandleObelisks_, ObeliskInBounds_, AltarClear_ (events.c); as the original behaves
public sealed class Obelisks(EventWorld w, EventDeedState state, LevelObjects objects, IObeliskSeams seams, ObeliskPlaces places)
{
    /// <summary>How many beams (and their points less one).</summary>
    public const int BeamCount = 13;
    /// <summary>How many obelisk boxes.</summary>
    public const int ObeliskCount = 10;

    private const int Spoke = 10, ShrineBsp = 1, ObeliskData = 0x49, ObeliskOccupied = 4, AltarOccupied = 3;
    // orig: HandleObelisks_ (events.c): the level's world states by their index in the whole array (WState + 2613, 2611, 2660)
    private const int ObeliskLitState = 2613, AltarLitState = 2611, AltarDoneState = 2660;
    private const int AltarBeam = 11;
    // orig: AltarClear_ (events.c): a creature's height counts twice (the float)
    private const float HeightTwice = 2f;
    private const int AliveBelow = 3;

    /// <summary>Per beam, two bytes: lit, and its effect slot plus one (0 none) (<c>gLightBeam</c>, 26 bytes).</summary>
    // orig: _gLightBeam (events.c)
    public byte[] LightBeam { get; } = new byte[2 * BeamCount];

    /// <summary>The beams' points in the world (<c>gBeamVec</c>).</summary>
    // orig: _gBeamVec (events.c)
    public Vec3[] BeamPoints { get; } = new Vec3[BeamCount];

    /// <summary>The obelisk boxes in the world (<c>ObeliskBound</c>).</summary>
    // orig: _ObeliskBound (events.c)
    public PlaceBox[] ObeliskBounds { get; } = new PlaceBox[ObeliskCount];

    /// <summary>The altar's box in the world (<c>AltarBound</c>).</summary>
    // orig: _AltarBound (events.c)
    public PlaceBox AltarBound { get; set; }

    /// <summary>The box beside the altar, in the world (<c>AltarProx</c>).</summary>
    // orig: _AltarProx (events.c)
    public PlaceBox AltarProx { get; set; }

    /// <summary>The level starts: the beams are dark, and on the obelisk level its places are fixed to the second BSP's origin.</summary>
    // orig: InitObelisks_ (events.c); as the original behaves: each float is the fixed one plus the origin's, stored as a float
    public void Init()
    {
        Array.Clear(LightBeam);
        if (w.States.Spoke != Spoke)
        {
            return;
        }
        if (seams.BspCount <= ShrineBsp || !seams.BspLoaded(ShrineBsp))
        {
            seams.ShrineNotLoaded();
            return;
        }
        var origin = seams.ShrineOrigin();
        for (var i = 0; i < BeamCount; i++)
        {
            BeamPoints[i] = Moved(places.Beams[i], origin);
        }
        for (var i = 0; i < ObeliskCount; i++)
        {
            ObeliskBounds[i] = Moved(places.Obelisks[i], origin);
        }
        AltarBound = Moved(places.Altar, origin);
        AltarProx = Moved(places.Proximity, origin);
    }

    private static Vec3 Moved(Vec3 v, Vec3 origin) => new((float)((double)v.X + origin.X), (float)((double)v.Y + origin.Y), (float)((double)v.Z + origin.Z));

    private static PlaceBox Moved(PlaceBox b, Vec3 origin) => new(Moved(b.Low, origin), Moved(b.High, origin));

    /// <summary>
    /// One frame of the obelisk level: the beams' lights follow the world (the first is always lit, the second when the obelisk slot is occupied, each next one
    /// while an obelisk object stands in its box); a lit beam without an effect starts one (one beam a frame: the frame's work ends there), a beam gone dark
    /// ends its effect, a beam whose effect hit a creature darkens the rest; with the altar lit and the last beam on, an empty altar sets its state.
    /// </summary>
    // orig: HandleObelisks_ (events.c); as the original behaves
    // C: the original's clearing loop skips beam 0 and clears one byte past the table; the original clears the even bytes 0 to 24
    public void Handle()
    {
        var s = w.States.All;
        s[ObeliskLitState] = (byte)(state.Occupied[Spoke * EventDeedState.SlotsPerSpoke + ObeliskOccupied] != 0 ? 1 : 0);
        s[AltarLitState] = (byte)(state.Occupied[Spoke * EventDeedState.SlotsPerSpoke + AltarOccupied] != 0 ? 1 : 0);
        DarkenFrom(0);
        LightBeam[0] = 1;
        if (s[ObeliskLitState] != 0)
        {
            LightBeam[2] = 1;
            for (int i = 0, at = 0; i < ObeliskCount && ObeliskInBounds(i); i++)
            {
                at += 2;
                LightBeam[2 + at] = 1;
            }
        }
        for (var n = 0; n < BeamCount; n++)
        {
            var lit = LightBeam[2 * n];
            var effect = LightBeam[2 * n + 1];
            if (lit == 0)
            {
                if (effect != 0)
                {
                    seams.EndBeam(effect - 1);
                    LightBeam[2 * n + 1] = 0;
                }
                DarkenFrom(n + 1);
            }
            else if (effect == 0)
            {
                LightBeam[2 * n + 1] = (byte)(seams.StartBeam(BeamPoints[n], BeamPoints[n + 1]) + 1);
                return;
            }
            else
            {
                if (seams.BeamTarget(effect - 1) >= 0)
                {
                    DarkenFrom(n + 1);
                }
                if (n == AltarBeam && s[AltarLitState] != 0 && AltarClear())
                {
                    s[AltarDoneState] = 1;
                }
            }
        }
    }

    // the lit bytes of the beams from n on are cleared, when n is below 13 (the original's loop runs once at least)
    private void DarkenFrom(int n)
    {
        if (n < BeamCount)
        {
            for (var at = 2 * n; at < 2 * BeamCount; at += 2)
            {
                LightBeam[at] = 0;
            }
        }
    }

    /// <summary>Whether a prop object of the obelisk kind stands in obelisk box <paramref name="n"/> (low corner included, high corner not).</summary>
    // orig: ObeliskInBounds_ (events.c); as the original behaves: the objects from gFirstTerrObject on; fcomp then jb or jae, so a NaN fails the low test
    public bool ObeliskInBounds(int n)
    {
        var box = ObeliskBounds[n];
        for (var slot = objects.First; slot < objects.End; slot++)
        {
            if (w.Objects.TerrainObjects.GetValueOrDefault(slot) is not { } o || objects.Data[slot] != ObeliskData || !ObjectRef.Of(unchecked((int)o.ObjectTag)).IsProp)
            {
                continue;
            }
            var p = o.Position;
            if (p.X >= box.Low.X && !(p.X >= box.High.X) && p.Y >= box.Low.Y && !(p.Y >= box.High.Y) && p.Z >= box.Low.Z && !(p.Z >= box.High.Z))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// The altar is clear: no living creature stands in its box (its radius and its doubled height counted), and a living party member stands in the box beside it.
    /// </summary>
    // orig: AltarClear_ (events.c); as the original behaves
    // C: the last test of a creature is "jb": below the high edge, or a NaN, is in the box and ends the search
    public bool AltarClear()
    {
        var box = AltarBound;
        for (var i = 0; i < w.Creatures.Count; i++)
        {
            var c = w.Creatures[i];
            if (c.InUse == 0 || c.DeathState >= AliveBelow)
            {
                continue;
            }
            var body = w.Objects.CreatureObjects[i];
            var r = body.ModelRadius;
            var h = (float)((double)body.ModelLift * HeightTwice);
            var p = c.Position;
            if (!((double)p.X + r >= box.Low.X) || (double)p.X - r >= box.High.X || !((double)p.Y + h >= box.Low.Y) || p.Y >= box.High.Y || !((double)p.Z + r >= box.Low.Z))
            {
                continue;
            }
            if (!((double)p.Z - r >= box.High.Z))
            {
                return false;
            }
        }
        foreach (var slot in w.Party)
        {
            var c = w.Creatures[slot];
            var p = c.Position;
            var near = AltarProx;
            if (c.InUse != 0 && c.DeathState < AliveBelow && p.X >= near.Low.X && !(p.X >= near.High.X) && p.Y >= near.Low.Y && !(p.Y >= near.High.Y) && p.Z >= near.Low.Z
                && !(p.Z >= near.High.Z))
            {
                return true;
            }
        }
        return false;
    }
}
