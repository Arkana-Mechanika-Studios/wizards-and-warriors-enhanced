using WW.Core;
using WW.Core.Atmosphere;
using WW.Core.Camera;
using WW.Core.Particles;
using WW.Core.SpellAnimation;
using WW.HostApi;

namespace WW.Runner.Walk;

// new: the live spell effects' part of the scene: their models, sprites and lights
public sealed unsafe partial class WalkScene
{
    // the most sprites one frame draws: 8 trails of 16 sets of 8 points and their heads, 32 bubble sets of 32 bubbles, the 32 effects' own (a beam's segments and
    // glows among them), the 32 storm records' pieces, the bursts' particles and their glows, the emitters' particles (a steered one's ring counted as 8), the props',
    // the rain's drops and the snow's flakes
    private const int MostSpritesDrawn = (ParticleTrails.Count * ((16 * 8) + 1)) + (BubbleSet.Count * BubbleSet.Bubbles) + (EffectTable.Slots * EffectSpritesEach)
        + (EffectTable.Slots * StormRecord.PieceCount) + (Bursts.PoolSize * 2) + (EmitterSystem.PoolSize * 8) + PropParticlesDrawn + Rain.DropCount + Rain.FlakeCount;

    // new: our own bounds on what one effect's draw half and the props' particles give (more are not drawn)
    private const int EffectSpritesEach = 64, PropParticlesDrawn = 4096;

    // the most effect lights one frame carries (the walk's seams keep as many)
    private const int MostLightsDrawn = 64;

    // orig: SpellEff_AddDynamicLight_ (spelleff.c); the lights' strength 5.0 (their reaches are the seams')
    private const float LightIntensity = 5f;

    private readonly SceneSprite[] _sprites = GC.AllocateArray<SceneSprite>(MostSpritesDrawn, pinned: true);
    private readonly SceneLight[] _lights = GC.AllocateArray<SceneLight>(MostLightsDrawn, pinned: true);
    private readonly SceneBitmap[] _bitmaps = GC.AllocateArray<SceneBitmap>(PlasmaBitmap.Count, pinned: true);
    private SceneSprite* _spritesAt;
    private SceneLight* _lightsAt;
    private SceneBitmap* _bitmapsAt;

    // the arrays are pinned for this object's life, so their addresses stay valid after the fixed block
    private void PinEffectBuffers()
    {
        fixed (SceneSprite* sp = _sprites)
        fixed (SceneLight* lp = _lights)
        fixed (SceneBitmap* bp = _bitmaps)
        {
            _spritesAt = sp;
            _lightsAt = lp;
            _bitmapsAt = bp;
        }
    }

    // The plasma bitmaps' pixels of this frame, by their numbers (a plasma's sprite names its bitmap: SceneSprite.Bitmap): all 32, each with its shade table.
    // orig: Plasma_Draw_ (spelleff.c) draws g_plasma_bitmaps[n] through its palette (+0x10: g_plasma_palettes[kind], set by CreatePlasmaBitmap_)
    // new: the bitmaps copied for a host
    private int Bitmaps()
    {
        var plasmas = _world.Effects.Table.Plasmas;
        for (var n = 0; n < plasmas.Length; n++)
        {
            ref var bitmap = ref _bitmaps[n];
            bitmap.Shades = plasmas[n].Kind == PlasmaKind.Blood ? SceneBitmapShades.Blood : SceneBitmapShades.Smoke;
            fixed (byte* pixels = bitmap.Pixels)
            {
                plasmas[n].Pixels.AsSpan(0, SceneBitmap.Side * SceneBitmap.Side).CopyTo(new Span<byte>(pixels, SceneBitmap.Side * SceneBitmap.Side));
            }
        }
        return plasmas.Length;
    }

    // the live spell effects' sprites (EffectSprites) within DrawRange of the view, as many as the array holds
    // new: the sprite half of the effects' scene
    private int Sprites(Vec3 eye, CameraState camera)
    {
        var count = 0;
        foreach (var sprite in EffectSprites.Of(_world.Effects, camera))
        {
            var at = sprite.Position;
            if (count < _sprites.Length && Near(new Vec3(at.X, at.Y, at.Z), eye))
            {
                _sprites[count++] = sprite;
            }
        }
        // the weather's, all near the view (the drops in front of it, the flakes within 2,048 of it)
        foreach (var sprite in WeatherSprites.Of(_world.Weather.Rain, camera))
        {
            if (count < _sprites.Length)
            {
                _sprites[count++] = sprite;
            }
        }
        return count;
    }

    // the lights the spell effects cast this frame (WalkEffectSeams.Lights) within DrawRange of the view, as many as the array holds
    // orig: SpellEff_AddDynamicLight_ (spelleff.c)
    // new: the light half of the effects' scene
    private int Lights(Vec3 eye)
    {
        var count = 0;
        foreach (var light in _world.Effects.Seams.Lights)
        {
            var at = light.At;
            if (count < _lights.Length && Near(at, eye))
            {
                _lights[count++] = new SceneLight(new SceneVec3(at.X, at.Y, at.Z), light.ObjectReach, light.WorldReach, LightIntensity);
            }
        }
        return count;
    }

    // the live spell effects' models (EffectPieces); an id is the base plus PiecesPerSlot a slot plus the piece
    private int Effects(int count, Vec3 eye)
    {
        foreach (var piece in EffectPieces.Pieces(_world.Effects))
        {
            if (count >= _objects.Length)
            {
                break;
            }
            if (!Near(piece.At, eye))
            {
                continue;
            }
            _objects[count++] = new SceneObject(new SceneObjectId(_effectIdBase + EffectPieces.PiecesPerSlot * piece.Slot + piece.Part), SceneObjectKind.Effect, _effectModelIds[piece.Model], Vec3(piece.At),
                Matrix(piece.Turn), piece.Frame, piece.Translucency, true, FullLight, 0, SceneObjectId.None, -1, piece.TexturePhases);
        }
        return count;
    }
}
