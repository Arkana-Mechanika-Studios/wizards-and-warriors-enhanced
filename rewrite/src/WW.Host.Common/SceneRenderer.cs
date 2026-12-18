using System.Numerics;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;

namespace WW.Host.Common;

/// <summary>
/// Draws one <see cref="SceneFrame"/> into a <see cref="Framebuffer"/>: sky colour, terrain chunks near the camera, the buildings placed in the
/// world, then every object as a textured model posed at the frame it is told (attached objects at their parent's attachment slot), with its sprites (tree crowns, bushes)
/// as camera-facing squares; the spell effects' sprites; a moved door or lift of a building where the scene puts it. Water blends over the scene last.
/// </summary>
// orig: D6ProcessSpoke_ (d6spoke.c) draw half; Terrain_Draw_, Model_Draw_, Attachment_Draw_
// the last three (terrain.c, model.c) are what this stands in for
public sealed class SceneRenderer(SceneAssets assets, IReadOnlyList<string> modelNames, IReadOnlyList<string> bspNames)
{
    internal CameraSpace CameraSpace { get; } = new(assets, modelNames, bspNames);
    internal int? Clock { get; init; }

    private const float TerrainDrawTiles = 48f;
    private const float BuildingDrawDistance = 70000f;
    private const int ShadeRows = 32;
    // the effects' full alpha argument (drawSprite_'s 255)
    private const int FullAlpha = 255;
    private static readonly SceneMatrix Identity = new(1, 0, 0, 0, 1, 0, 0, 0, 1);
    private readonly int[] _squareIndices = [0, 1, 2, 0, 2, 3];
    private readonly TriangleRasterizer _rasterizer = new();
    private readonly List<PlacedBatch> _water = [];
    private MeshBatch? _waveTile;
    private readonly float[] _square = new float[4 * MeshBatch.Stride];

    /// <summary>Draws the frame.</summary>
    public void Render(in SceneFrame scene, Framebuffer target) => Render(scene, target, null);

    internal void Render(in SceneFrame scene, Framebuffer target, FollowSubject? subject)
    {
        target.Clear(0, 0, 0);                      // sky colour is not in the scene data yet (scene-files.md)
        _rasterizer.Room = subject?.Strategy?.Room;
        _rasterizer.FilterScenery = subject?.Strategy is not null;
        var view = ViewTransform.For(scene.Camera, target.Width, target.Height);
        if (_rasterizer.Room?.HasBuildingFloor != true)
        {
            DrawTerrain(scene, target, view);
        }
        _water.Clear();
        foreach (var placement in scene.PlacementSpan)
        {
            DrawBuilding(placement, scene, target, view);
        }
        _rasterizer.FilterScenery = false;
        DrawObjects(scene, target, view, subject);
        if (_water.Count > 0 || (scene.InteriorBspId < 0 && !scene.Water.TileSpan.IsEmpty))
        {
            assets.AdvanceWater(scene.TimeMs);
            _rasterizer.CurrentPick = ScenePick.None;
            foreach (var face in _water)
            {
                _rasterizer.Draw(target, view, face);
            }
            if (scene.InteriorBspId < 0)
            {
                DrawWaves(scene, target, view);
            }
        }
        _rasterizer.FinishCeiling(target);
    }

    private void DrawTerrain(in SceneFrame scene, Framebuffer target, in ViewTransform view)
    {
        if (assets.Terrain(scene.Spoke) is not { } terrain)
        {
            return;
        }
        _rasterizer.CurrentPick = ScenePick.None;
        var eye = scene.Camera.Position;
        var chunkSize = TerrainMesh.ChunkTiles * TerrainMesh.TileSize;
        var reach = TerrainDrawTiles * TerrainMesh.TileSize;
        var firstX = Math.Max(0, (int)((eye.X - reach) / chunkSize));
        var lastX = Math.Min((terrain.Width / TerrainMesh.ChunkTiles) - 1, (int)((eye.X + reach) / chunkSize));
        var firstZ = Math.Max(0, (int)((eye.Z - reach) / chunkSize));
        var lastZ = Math.Min((terrain.Height / TerrainMesh.ChunkTiles) - 1, (int)((eye.Z + reach) / chunkSize));
        for (var cz = firstZ; cz <= lastZ; cz++)
        {
            for (var cx = firstX; cx <= lastX; cx++)
            {
                foreach (var batch in terrain.Chunk(cx, cz))
                {
                    _rasterizer.Draw(target, view, new PlacedBatch(batch, Identity, new SceneVec3(0, 0, 0), 1f));
                }
            }
        }
    }

    // A building's faces at its origin, model by model (each its own pick); a model the scene lists as moved (a door, a lift) is drawn turned and shifted as it says.
    private void DrawBuilding(SceneBspPlacement placement, in SceneFrame scene, Framebuffer target, in ViewTransform view)
    {
        var eye = scene.Camera.Position;
        // distance from the eye to the building's ground box (x, z), 0 when the eye is over it
        var dx = Math.Max(Math.Max(placement.MinX - eye.X, eye.X - placement.MaxX), 0f);
        var dz = Math.Max(Math.Max(placement.MinZ - eye.Z, eye.Z - placement.MaxZ), 0f);
        if ((placement.BspId != scene.InteriorBspId && dx * dx + dz * dz > BuildingDrawDistance * BuildingDrawDistance)
            || assets.Building(bspNames[placement.BspId]) is not { } building)
        {
            return;
        }
        for (var model = 0; model < building.ModelBatches.Count; model++)
        {
            var (rotation, offset) = (Identity, placement.Origin);
            foreach (var m in scene.ModelSpan)
            {
                if (m.BspId == placement.BspId && m.Model == model)
                {
                    (rotation, offset) = (m.Rotation, Add(placement.Origin, m.Offset));
                }
            }
            _rasterizer.CurrentPick = ScenePick.BspModel(placement.BspId, model);
            foreach (var batch in building.ModelBatches[model])
            {
                var placed = new PlacedBatch(batch, rotation, offset, 1f);
                if ((batch.Style & MeshStyle.Translucent) != 0)
                {
                    // Draw through the water to the floor and any submerged objects first.
                    if (scene.InteriorBspId >= 0 || !WaterTiles.InteriorOnly(batch, model, scene.Water, offset))
                    {
                        _water.Add(placed);
                    }
                }
                else
                {
                    _rasterizer.Draw(target, view, placed);
                }
            }
        }
        // the faces drawn as terrain, laid with the tiles (in world units)
        _rasterizer.CurrentPick = ScenePick.None;
        foreach (var batch in assets.Floor(scene.Spoke, bspNames[placement.BspId], placement.Origin))
        {
            _rasterizer.Draw(target, view, new PlacedBatch(batch, Identity, new SceneVec3(0, 0, 0), 1f));
        }
    }

    private void DrawWaves(in SceneFrame scene, Framebuffer target, in ViewTransform view)
    {
        var quad = _waveTile ??= WaterTiles.Quad(assets.Water);
        var tile = new PlacedBatch(quad, Identity, default, 1f);
        var x = (int)(scene.Camera.Position.X / TerrainMesh.TileSize);
        var z = (int)(scene.Camera.Position.Z / TerrainMesh.TileSize);
        var reach = (int)TerrainDrawTiles;
        for (var row = Math.Max(0, z - reach); row < Math.Min(scene.Water.Height, z + reach); row++)
        {
            for (var col = Math.Max(0, x - reach); col < Math.Min(scene.Water.Width, x + reach); col++)
            {
                if (WaterTiles.Fill(scene.Water, col, row, quad.Vertices))
                {
                    WaterTiles.ApplyWaves(quad.Vertices, scene.Atmosphere.WavePhase);
                    _rasterizer.Draw(target, view, tile);
                }
            }
        }
    }

    // Draw the local member's ring last on the stone so it stays gold
    // at a crossing. Then draw all actors over the projections.
    private void DrawIndoorProjections(in SceneFrame scene, Framebuffer target, in ViewTransform view, FollowSubject? subject)
    {
        (SceneObject Body, SceneVec3? Motion)? selected = null;
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (obj.Kind != SceneObjectKind.Creature || (uint)obj.Id.Value >= scene.PartyCount ||
                subject?.Strategy?.Hides(obj) == true) continue;
            var member = FollowSubject.ForDrawing(obj, scene.PartyCount, subject, out var local);
            var motion = assets.MemberMotion(member, scene.PartyCount, modelNames, following: local);
            if (local) selected = (member, motion);
            else DrawProjection(scene, member, subject, target, view, motion);
        }
        if (selected is { } own) DrawProjection(scene, own.Body, subject, target, view, own.Motion);
    }

    private void DrawObjects(in SceneFrame scene, Framebuffer target, in ViewTransform view, FollowSubject? subject)
    {
        var indoor = subject?.Strategy?.Room?.HasBuildingFloor == true;
        if (indoor) DrawIndoorProjections(scene, target, view, subject);
        var placed = new Dictionary<SceneObjectId, (SceneMatrix Rotation, SceneVec3 Offset, int ModelId, int Frame)>();
        var canopy = subject?.Strategy is { Room: null } focus
            ? Vector3.Distance(focus.Eye, Gpu.ViewPoint.Of(scene.Camera).Eye) * focus.Amount : 0;
        foreach (ref readonly var obj in scene.ObjectSpan)
        {
            if (subject?.Strategy?.Hides(obj) == true)
            {
                continue;
            }
            var o = FollowSubject.ForDrawing(obj, scene.PartyCount, subject, out var local);
            var motion = assets.MemberMotion(o, scene.PartyCount, modelNames, following: local);
            var rotation = o.Orientation;
            var offset = motion is { } move ? Add(o.Position, Transform(move, rotation)) : o.Position;
            if (!o.Parent.IsNone && placed.TryGetValue(o.Parent, out var parent) && (uint)parent.ModelId < (uint)modelNames.Count
                && assets.AttachPoint(modelNames[parent.ModelId], o.AttachPoint, parent.Frame) is { } point)
            {
                var slot = o.Fit.Within(point);         // a helmet's fit laid in (SceneFit)
                // local * slot rotation * parent rotation + (slot offset * parent rotation + parent position)
                rotation = Multiply(slot.Rotation, parent.Rotation);
                offset = Add(Transform(slot.Offset, parent.Rotation), parent.Offset);
            }
            placed[o.Id] = (rotation, offset, o.ModelId, o.Frame);
            if (!o.Visible || (uint)o.ModelId >= modelNames.Count)
            {
                continue;
            }
            _rasterizer.CurrentPick = local ? ScenePick.None : ScenePick.Object(o.Id);
            // The game can lower the eye to the feet at a step. Keep the whole controlled body and its gear.
            _rasterizer.Room = local ? null : subject?.Strategy?.Room;
            // orig: Part_Draw_ (model.c); the face's row, a negative light its own fixed row (SpriteLight.Level, not faded: per-pixel colouring)
            var light = SpriteLight.Level(o.Light, o.PointLight, o.FullyLit, 0f, 0f, 0f, perPixel: true, held: scene.Atmosphere.SpriteLightHeld);
            var brightness = (light + 1) / (float)ShadeRows;
            _rasterizer.TreeDepth = o.IsTree ? canopy : 0;
            foreach (var batch in assets.PosedModel(modelNames[o.ModelId], o.Frame, o.TexturePhases, o.HiddenGroups, keep: true, member: motion.HasValue))
            {
                _rasterizer.Draw(target, view, new PlacedBatch(batch, rotation, offset, brightness));
            }
            _rasterizer.CutCanopy = _rasterizer.TreeDepth > 0;
            foreach (var sprite in assets.PosedSprites(modelNames[o.ModelId], o.Frame, o.TexturePhases, o.HiddenGroups, apart: true))
            {
                DrawSprite(sprite, rotation, offset, o.Light + o.PointLight, o.FullyLit, scene.Atmosphere, target, view);
            }
            DrawCrown(o, rotation, offset, scene, target, view);
            // A sequoia also draws a separate upright sprite. It needs
            // the same filtering but keeps its original click mask.
            _rasterizer.CutCanopy = false;
            DrawFloated(o, rotation, offset, scene, target, view);
            _rasterizer.TreeDepth = 0;
            _rasterizer.Room = subject?.Strategy?.Room;
            if (subject.HasValue && !indoor) DrawProjection(scene, o, subject, target, view, motion);
        }
        DrawEffectSprites(scene, target, view);
    }

    private void DrawProjection(in SceneFrame scene, in SceneObject body, FollowSubject? subject,
        Framebuffer target, in ViewTransform view, SceneVec3? motion)
    {
        if (CameraSpace.Shadow(scene, body, motion, Clock, subject) is not { } shadow) return;
        _rasterizer.CurrentPick = ScenePick.None;
        _rasterizer.Draw(target, view, new PlacedBatch(shadow, Identity, body.Position, 1f));
    }

    // A tree standing on a drawn tile (its light negative: RenderTile_ lights it from its tile) adds its model's crown, moved towards the eye and left out when too
    // near it (TreeCrown), drawn as the model's sprites are.
    // orig: AddTreeSprite_ (tnew.c); called by RenderTile_ (tnew.c) for the tile's objects of class 1
    private void DrawCrown(in SceneObject o, SceneMatrix rotation, SceneVec3 offset, in SceneFrame scene, Framebuffer target, in ViewTransform view)
    {
        if (o.Light >= 0 || assets.TreeCrown(modelNames[o.ModelId], o.Frame, o.TexturePhases) is not { } crown)
        {
            return;
        }
        var centre = Add(Transform(new SceneVec3(crown.X, crown.Y, crown.Z), rotation), offset);
        var eye = scene.Camera.Position;
        var at = TreeCrown.Pulled(new Vector3(centre.X, centre.Y, centre.Z), new Vector3(eye.X, eye.Y, eye.Z));
        if (TreeCrown.Shown(at, new Vector3(eye.X, eye.Y, eye.Z)))
        {
            DrawSprite(crown with { X = 0, Y = 0, Z = 0 }, Identity, new SceneVec3(at.X, at.Y, at.Z), o.Light + o.PointLight, false, scene.Atmosphere, target, view);
        }
    }

    // A floating model's sprite (FloatSprite): placed with the object, moved towards the eye along the line from the object's place, drawn as the model's sprites are.
    // orig: Part_Draw_ (model.c), Part_DrawSpriteLocY_ (model.c)
    private void DrawFloated(in SceneObject o, SceneMatrix rotation, SceneVec3 offset, in SceneFrame scene, Framebuffer target, in ViewTransform view)
    {
        if (assets.FloatedSprite(modelNames[o.ModelId], o.Frame, o.TexturePhases, o.HiddenGroups) is not { } sprite)
        {
            return;
        }
        var centre = Add(Transform(new SceneVec3(sprite.X, sprite.Y, sprite.Z), rotation), offset);
        var eye = scene.Camera.Position;
        var at = FloatSprite.Pulled(new Vector3(centre.X, centre.Y, centre.Z), new Vector3(offset.X, offset.Y, offset.Z), new Vector3(eye.X, eye.Y, eye.Z));
        DrawSprite(sprite with { X = 0, Y = 0, Z = 0 }, Identity, new SceneVec3(at.X, at.Y, at.Z), o.Light + o.PointLight, o.FullyLit, scene.Atmosphere, target, view);
    }

    // The spell effects' sprites: each its picture's square at its place, upright on the screen (see DrawSprite) and turned by its angle, or a strip from its place
    // to its end facing the eye; its colour index 0 see-through. A glow is added to what is behind, a translucent or glow picture blended; a square or glow fades with
    // its depth as the original's light fade takes a sprite's light (dark, then nothing), from LightFullOff to LightFadeOff; a glow picture, drawn after the fog, does not.
    // orig: drawSprite_, drawSpriteRotated_, Lightning_DrawSegment_ (spelleff.c), Alpha_DisplaySprite_ (alpha.c)
    // orig: terrain_lightfade_ (wlight.c): light times 1 - max(0, depth - g_terrainoffset) * g_terrainfadeoff; the renderer's own drawing
    // The models' glows (SceneAssets.GlowSprites) are drawn the same way, after the effects.
    // orig: Model_Draw_ (model.c); its glows through Alpha_DrawSpriteFixedSize_ (alpha.c)
    private void DrawEffectSprites(in SceneFrame scene, Framebuffer target, in ViewTransform view)
    {
        _rasterizer.CurrentPick = ScenePick.None;
        foreach (var sprite in scene.SpriteSpan)
        {
            DrawEffectSprite(sprite, scene, target, view);
        }
        var camera = Gpu.ViewPoint.Of(scene.Camera);
        _glows.Clear();
        assets.GlowSprites(scene, modelNames, bspNames, camera.Eye, camera.Forward, _glows);
        foreach (var glow in _glows)
        {
            DrawEffectSprite(glow, scene, target, view);
        }
    }

    private readonly List<SceneSprite> _glows = [];

    private void DrawEffectSprite(in SceneSprite sprite, in SceneFrame scene, Framebuffer target, in ViewTransform view)
    {
        if (assets.EffectSprite(sprite, scene) is not { } picture)
        {
            return;
        }
        var air = scene.Atmosphere;
        var at = view.ToCamera(sprite.Position.X, sprite.Position.Y, sprite.Position.Z);
        var fade = sprite.Blend == SceneSpriteBlend.Blended ? 1f : LightFade(at.Z, air.LightFullOff, air.LightFadeOff);
        // mode 4: the light fade darkens the colour, the alpha takes 255 - alpha off every texel's weight (_a_fadeValue)
        var (style, brightness, cut) = sprite.Blend switch
        {
            SceneSpriteBlend.IndexWeighted => (MeshStyle.Masked | MeshStyle.IndexWeighted, fade, FullAlpha - (int)(Math.Clamp(sprite.Alpha, 0f, 1f) * FullAlpha)),
            SceneSpriteBlend.Translucent or SceneSpriteBlend.Blended => (MeshStyle.Masked | MeshStyle.Blended, Math.Clamp(sprite.Alpha, 0f, 1f) * fade, 0),
            _ => (MeshStyle.Masked, fade, 0),
        };
        if (sprite.Shape == SceneSpriteShape.Strip)
        {
            DrawStrip(sprite, new MeshBatch(_square, _squareIndices, picture, null, style, cut), brightness, target, view);
        }
        else
        {
            DrawSquare(at, sprite.Width / 2f, sprite.Height / 2f, sprite.Turn, new MeshBatch(_square, _squareIndices, picture, null, style, cut), brightness, target, view);
        }
    }

    // the light fade's factor at a depth: 1 up to the full distance, 0 at the fade distance (1 throughout when the scene gives no fade)
    private static float LightFade(float depth, float full, float fadeOff) =>
        fadeOff > full ? Math.Clamp(1f - ((depth - full) / (fadeOff - full)), 0f, 1f) : 1f;

    // a strip's four corners, start and end each moved half its width either way across it (across its length and the eye's line), in camera space
    // orig: Lightning_DrawSegment_ (spelleff.c); the corners start + w, end + w, end - w, start - w
    private void DrawStrip(in SceneSprite sprite, MeshBatch batch, float brightness, Framebuffer target, in ViewTransform view)
    {
        SceneVec3 start = sprite.Position, end = sprite.To;
        float lx = end.X - start.X, ly = end.Y - start.Y, lz = end.Z - start.Z;
        float ex = view.Eye.X - ((start.X + end.X) / 2f), ey = view.Eye.Y - ((start.Y + end.Y) / 2f), ez = view.Eye.Z - ((start.Z + end.Z) / 2f);
        float wx = (ly * ez) - (lz * ey), wy = (lz * ex) - (lx * ez), wz = (lx * ey) - (ly * ex);
        var length = MathF.Sqrt((wx * wx) + (wy * wy) + (wz * wz));
        if (length < 1e-3f)
        {
            return;
        }
        var half = sprite.Width / 2f / length;
        (wx, wy, wz) = (wx * half, wy * half, wz * half);
        StripCorner(0, view.ToCamera(start.X + wx, start.Y + wy, start.Z + wz), 0f, 0f, brightness);
        StripCorner(1, view.ToCamera(start.X - wx, start.Y - wy, start.Z - wz), 1f, 0f, brightness);
        StripCorner(2, view.ToCamera(end.X - wx, end.Y - wy, end.Z - wz), 1f, 1f, brightness);
        StripCorner(3, view.ToCamera(end.X + wx, end.Y + wy, end.Z + wz), 0f, 1f, brightness);
        _rasterizer.DrawCameraSpace(target, view, batch, _square, 4);
    }

    private void StripCorner(int k, (float X, float Y, float Z) c, float u, float v, float brightness)
    {
        var at = k * MeshBatch.Stride;
        (_square[at], _square[at + 1], _square[at + 2], _square[at + 3]) = (c.X, c.Y, c.Z, u);
        (_square[at + 4], _square[at + 5], _square[at + 6], _square[at + 7]) = (v, brightness, 0f, 0f);
    }

    // a square around a camera-space centre, upright on the screen (the camera's roll undone) and turned by an angle on top
    private void DrawSquare((float X, float Y, float Z) at, float halfWidth, float halfHeight, float turn, MeshBatch batch, float brightness, Framebuffer target,
        in ViewTransform view)
    {
        var (rollSin, rollCos) = SpriteRoll.Of(view.Axes.M21, view.Axes.M22);
        var (turnSin, turnCos) = MathF.SinCos(turn);
        // the roll's turn (clockwise by the roll) and the sprite's (counter-clockwise by its angle) taken together
        float cos = (rollCos * turnCos) + (rollSin * turnSin), sin = (rollSin * turnCos) - (rollCos * turnSin);
        Corner(0, at.X, at.Y, at.Z, -halfWidth, halfHeight, cos, sin, 0f, 0f, brightness);
        Corner(1, at.X, at.Y, at.Z, halfWidth, halfHeight, cos, sin, 1f, 0f, brightness);
        Corner(2, at.X, at.Y, at.Z, halfWidth, -halfHeight, cos, sin, 1f, 1f, brightness);
        Corner(3, at.X, at.Y, at.Z, -halfWidth, -halfHeight, cos, sin, 0f, 1f, brightness);
        _rasterizer.DrawCameraSpace(target, view, batch, _square, 4);
    }

    // The sprite's centre goes to camera space; the square is built there, upright on the screen and as wide and high as the sprite says, the texture's top row at its top.
    // It is lit by the object's light faded by its depth (SpriteLight.Level; a negative light is its own level, not faded); a scene without a fade keeps the light.
    // orig: Part_DrawSprite_ (model.c); the corners turned by the camera's roll (SpriteRoll); its light SpriteLight.Level
    // C: the fade is the scene's (SetWorldFadeOff_ of gLightFadeOff, gLightFullOff); g_tlightadj is 0 (every sky sets it so: Sky.LightAdjust)
    // C: its pull of the part's special polygon (z less 1,024, part flag 0x80) never happens: no retail model stores the flag and no code sets it
    // C: the full-light object (+0x75 bit 1, FULLBRIGHT: SceneObject.FullyLit) is at level 31, not faded
    private void DrawSprite(MeshSprite sprite, SceneMatrix rotation, SceneVec3 offset, int light, bool fullyLit, in SceneAtmosphere air, Framebuffer target,
        in ViewTransform view)
    {
        var centre = Add(Transform(new SceneVec3(sprite.X, sprite.Y, sprite.Z), rotation), offset);
        var (cx, cy, cz) = view.ToCamera(centre.X, centre.Y, centre.Z);
        var (start, slope) = SpriteLight.Fade(air.LightFadeOff, air.LightFullOff);
        var level = fullyLit ? SpriteLight.Brightest
            : air.LightFadeOff > air.LightFullOff ? SpriteLight.Level(unchecked((sbyte)light), 0, false, cz, start, slope, held: air.SpriteLightHeld) : light < 0 ? -light : light;
        var brightness = (Math.Clamp(level, 0, ShadeRows - 1) + 1) / (float)ShadeRows;
        float halfWidth = sprite.Width / 2f, halfHeight = sprite.Height / 2f;
        if (sprite.YLocked)
        {
            // upright in the world, its right across the line from the object's place to the eye (UprightSprite)
            var right = UprightSprite.Right(new Vector3(offset.X, offset.Y, offset.Z), new Vector3(view.Eye.X, view.Eye.Y, view.Eye.Z),
                new Vector3(view.Axes.M11, view.Axes.M21, view.Axes.M31));
            UprightCorner(0, centre, right, -halfWidth, halfHeight, 0f, 0f, brightness, view);
            UprightCorner(1, centre, right, halfWidth, halfHeight, 1f, 0f, brightness, view);
            UprightCorner(2, centre, right, halfWidth, -halfHeight, 1f, 1f, brightness, view);
            UprightCorner(3, centre, right, -halfWidth, -halfHeight, 0f, 1f, brightness, view);
            _rasterizer.DrawCameraSpace(target, view, new MeshBatch(_square, _squareIndices, sprite.Texture, null, MeshStyle.Masked), _square, 4);
            return;
        }
        var (sin, cos) = SpriteRoll.Of(view.Axes.M21, view.Axes.M22);
        // corners: top left, top right, bottom right, bottom left; u runs left to right, v top to bottom; each turned by the camera's roll about the centre
        Corner(0, cx, cy, cz, -halfWidth, halfHeight, cos, sin, 0f, 0f, brightness);
        Corner(1, cx, cy, cz, halfWidth, halfHeight, cos, sin, 1f, 0f, brightness);
        Corner(2, cx, cy, cz, halfWidth, -halfHeight, cos, sin, 1f, 1f, brightness);
        Corner(3, cx, cy, cz, -halfWidth, -halfHeight, cos, sin, 0f, 1f, brightness);
        _rasterizer.DrawCameraSpace(target, view, new MeshBatch(_square, _squareIndices, sprite.Texture, null, MeshStyle.Masked), _square, 4);
    }

    // a corner at (dx, dy) from the centre, turned by the roll as Vec2_MulMat2_ turns it: the square's right becomes the world's right
    private void Corner(int k, float cx, float cy, float z, float dx, float dy, float cos, float sin, float u, float v, float brightness)
    {
        var at = k * MeshBatch.Stride;
        (_square[at], _square[at + 1], _square[at + 2], _square[at + 3]) = (cx + (dx * cos) + (dy * sin), cy - (dx * sin) + (dy * cos), z, u);
        (_square[at + 4], _square[at + 5], _square[at + 6], _square[at + 7]) = (v, brightness, 0f, 0f);
    }

    // an upright sprite's corner at (dx along its right, dy up) from its world centre, taken to camera space
    // orig: Part_DrawSpriteLocY_ (model.c); the corners built in world space, then Camera_TransformVert_
    private void UprightCorner(int k, SceneVec3 centre, Vector3 right, float dx, float dy, float u, float v, float brightness, in ViewTransform view)
    {
        var (x, y, z) = view.ToCamera(centre.X + (right.X * dx), centre.Y + dy, centre.Z + (right.Z * dx));
        StripCorner(k, (x, y, z), u, v, brightness);
    }

    private static SceneVec3 Add(SceneVec3 a, SceneVec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

    private static SceneVec3 Transform(SceneVec3 v, SceneMatrix m) => new(
        (v.X * m.M11) + (v.Y * m.M21) + (v.Z * m.M31),
        (v.X * m.M12) + (v.Y * m.M22) + (v.Z * m.M32),
        (v.X * m.M13) + (v.Y * m.M23) + (v.Z * m.M33));

    // Row-vector product: a first, then b.
    private static SceneMatrix Multiply(SceneMatrix a, SceneMatrix b)
    {
        var r1 = Transform(new SceneVec3(a.M11, a.M12, a.M13), b);
        var r2 = Transform(new SceneVec3(a.M21, a.M22, a.M23), b);
        var r3 = Transform(new SceneVec3(a.M31, a.M32, a.M33), b);
        return new SceneMatrix(r1.X, r1.Y, r1.Z, r2.X, r2.Y, r2.Z, r3.X, r3.Y, r3.Z);
    }
}
