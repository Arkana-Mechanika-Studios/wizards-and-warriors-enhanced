using WW.Core;
using WW.Core.SpellAnimation;
using WW.Core.Composition;

namespace WW.Runner.Walk;

/// <summary>One thing the scene draws for a live spell effect: a model at a place, turned and at a frame.</summary>
/// <param name="Slot">The effect's slot (0 to 31), or 32 plus a storm record's.</param>
/// <param name="Part">0 the effect's body or polygon model; a storm record's piece.</param>
/// <param name="Model">The model's file.</param>
/// <param name="At">Where it is drawn.</param>
/// <param name="Turn">How it is turned.</param>
/// <param name="Frame">The model's frame.</param>
/// <param name="Translucency">How see-through the model is, 0 (solid) to 8 (<c>GraphObj_SetTL_</c>'s level).</param>
/// <param name="TexturePhases">Where the body's animated textures stand, 16 bits each (as <see cref="WW.HostApi.SceneObject.TexturePhases"/>).</param>
// new: the walk's view of an effect
public readonly record struct EffectPiece(int Slot, int Part, string Model, Vec3 At, Mat3 Turn, int Frame, int Translucency = 0, ulong TexturePhases = 0);

/// <summary>
/// What the scene draws of the live spell effects' models: an effect with a graphic object is drawn with its named model (or the burn's collapse) where the
/// object is, turned and at its frame; one with a polygon model with that model, as it was turned when made. What the draw halves draw (an explosion's
/// picture, the beams, the glows, the plasma's and the twisted master's pictures) are sprites (<see cref="EffectSprites"/>); a half that draws nothing gives
/// nothing. A storm record's model pieces (a storm's falling pieces, a ball's or bird's body) are drawn with the kind's model; its other pieces (flames, trails,
/// sparks) are sprites (<see cref="StormSprites"/>). A bubble set's bubbles and the glow trails are sprites (<see cref="EffectSprites"/>), no pieces.
/// </summary>
// orig: EFX_Model_Draw_ (spelleff.c); Model_Draw_ (model.c) of the effects' graphic objects and PModel_Draw_ of their polygon models
// new: the walk's pieces for the effects' models; the sprites the effects draw are EffectSprites', EffectHalfSprites', ExplosionSprites' and StormSprites'
public static class EffectPieces
{
    /// <summary>The ids reserved for one slot: an effect's two pieces (its place and its tip) or a storm record's pieces.</summary>
    public const int PiecesPerSlot = 2 + StormRecord.PieceCount;

    /// <summary>The slots drawn: the effects' 32, then the storm records' 32 (a storm record's pieces as its slot's parts).</summary>
    public const int SlotsDrawn = EffectTable.Slots + EffectTable.Slots;

    /// <summary>The pieces of every live effect, slot by slot.</summary>
    // orig: EFX_Model_Draw_ (spelleff.c); the effects' graphic objects and polygon models
    public static IReadOnlyList<EffectPiece> Pieces(WalkEffects effects)
    {
        var pieces = new List<EffectPiece>();
        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            if (effects.Table[slot] is not { } e)
            {
                continue;
            }
            if (e.Body is { } body && effects.Seams.Bodies.TryGetValue(body, out var look))
            {
                var model = look.Collapsing ? EffectModels.BurnCollapse : EffectModels.Files[look.Model];
                pieces.Add(new EffectPiece(slot, 0, model, body.Position, body.Orientation, body.Frame, look.SeeThrough, WalkScene.Phases(body)));
            }
            else if (e.Model is { } polygons && effects.Seams.Models.TryGetValue(polygons.Handle, out var kind))
            {
                pieces.Add(new EffectPiece(slot, 0, EffectModels.Files[kind], polygons.Position, polygons.Orientation, polygons.Frame));
            }
        }
        AddStorms(pieces, effects.Table, effects.Seams.StormTicks, effects.Seams.ModelFrames, effects.Seams.TextureFrames);
        return pieces;
    }

    // The storm records' models: a storm's every alive piece (a fire, rock or ice storm's falling flame, rock or shard) and piece 0 of a ball or bird (the fireball, the
    // ice and rock balls, the viper, the ice raven); the rock and ice kinds are turned half about the vertical (rows 0 and 2 of the record's matrix negated). The other
    // pieces are sprites (StormSprites); a record of another kind draws no model. The slot is 32 plus the record's.
    // orig: StormSpell_Draw_ (spelleff.c), Model_Draw_ (model.c)
    // C: the kind's model is _g_FireStorm, _g_RockStorm, _g_IceStorm, _g_Viper or _g_IceRaven, drawn at the piece's place, at that object's frame and texture phases
    private static void AddStorms(List<EffectPiece> pieces, EffectTable table, long ticks, Func<EffectModelKind, bool, (int First, int Last)> frames,
        IReadOnlyDictionary<EffectModelKind, IReadOnlyList<int>> textureFrames)
    {
        for (var r = 0; r < EffectTable.Slots; r++)
        {
            var storm = table.Storms[r];
            if (storm.InUse == 0 || StormModel(storm.Kind) is not { } look)
            {
                continue;
            }
            var (frame, phases) = Animated(look.Kind, ticks, frames, textureFrames);
            var sign = look.Turned ? -1f : 1f;
            var turn = new Mat3(sign * storm.Side.X, sign * storm.Side.Y, sign * storm.Side.Z, storm.Up.X, storm.Up.Y, storm.Up.Z,
                sign * storm.Forward.X, sign * storm.Forward.Y, sign * storm.Forward.Z);
            for (var k = 0; k < (look.AllPieces ? StormRecord.PieceCount : 1); k++)
            {
                if ((storm.Pieces[k].Flags & StormPiece.Alive) != 0)
                {
                    pieces.Add(new EffectPiece(EffectTable.Slots + r, k, look.Model, storm.Pieces[k].Position, turn, frame, 0, phases));
                }
            }
        }
    }

    // a storm kind's model, whether it is turned and whether every piece is one; null for a kind whose pieces are sprites only
    // orig: StormSpell_Draw_ (spelleff.c); its compares of the kind (+0x86C)
    private static (EffectModelKind? Kind, string Model, bool Turned, bool AllPieces)? StormModel(int kind) => kind switch
    {
        StormKinds.FireStorm => (EffectModelKind.FireStorm, EffectModels.FireStorm, false, true),
        StormKinds.RockStorm => (EffectModelKind.RockStorm, EffectModels.RockStorm, true, true),
        StormKinds.IceStorm => (EffectModelKind.IceStorm, EffectModels.IceStorm, true, true),
        StormKinds.Fireball => (EffectModelKind.FireStorm, EffectModels.FireStorm, false, false),
        StormKinds.IceBall => (EffectModelKind.IceStorm, EffectModels.IceStorm, true, false),
        StormKinds.RockBall => (EffectModelKind.RockStorm, EffectModels.RockStorm, true, false),
        StormKinds.Viper => (null, EffectModels.Viper, false, false),
        StormKinds.IceRaven => (EffectModelKind.IceRaven, EffectModels.IceRaven, false, false),
        _ => null,
    };

    // orig: StormSpell_Animate_ (spelleff.c); the ice raven's frame steps by 3
    private const int RavenStep = 3;

    // The frame and texture phases of a storm model's drawing object after the walk's effect ticks, as StormSpell_Animate_ steps it from frame 0 each tick: the
    // storms' objects one frame (past the second range's last, its first) and every texture one phase (past its last frame, 0); the raven's three frames in its first
    // range, its textures not stepped; the viper's not at all.
    // orig: StormSpell_Animate_ (spelleff.c), GraphObj_UpdateAnimTextures_ (graphobj.c)
    // C: the frames run over the model's words +0x88/+0x8A (+0x82/+0x84 for the raven)
    private static (int Frame, ulong Phases) Animated(EffectModelKind? kind, long ticks, Func<EffectModelKind, bool, (int First, int Last)> frames,
        IReadOnlyDictionary<EffectModelKind, IReadOnlyList<int>> textureFrames)
    {
        if (kind is not { } k)
        {
            return (0, 0);
        }
        var raven = k == EffectModelKind.IceRaven;
        var (first, last) = frames(k, !raven);
        var frame = Stepped(ticks, raven ? RavenStep : 1, first, last);
        ulong phases = 0;
        if (!raven && textureFrames.TryGetValue(k, out var counts))
        {
            for (var i = 0; i < Math.Min(counts.Count, WalkScene.MostPhases); i++)
            {
                phases = WalkScene.WithPhase(phases, i, counts[i] > 0 ? ticks % counts[i] : 0);
            }
        }
        return (frame, phases);
    }

    // the frame after a number of steps of a size from 0: on while not past the last, then back to the first (a range that is empty stays where it got to)
    private static int Stepped(long ticks, int step, int first, int last)
    {
        if (ticks * step <= last || last < first)
        {
            return (int)Math.Min(ticks * step, Math.Max(last, 0));
        }
        var firstWrap = (last / step) + 1;
        var cycle = ((last - first) / step) + 1;
        return first + (step * (int)((ticks - firstWrap) % cycle));
    }
}
