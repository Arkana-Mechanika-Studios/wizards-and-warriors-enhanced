using System.Numerics;
using WW.Host.Common.Gpu;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

// The part of the renderer that draws the trees' crowns and the floating models' sprites apart from their models (
// "Float 1").
// orig: AddTreeSprite_ (tnew.c), Part_DrawSpriteLocY_ (model.c)
internal sealed unsafe partial class GpuRenderer
{
    // the view the crowns are moved towards: the drawn picture's (the frame's camera, or the debug or tactical view drawing it)
    private ViewPoint _crownView;

    // what an object draws apart from its model: a tree's crown, a floating model's sprite
    private void AddApart(in SceneObject o, SceneMatrix rotation, Vector3 offset, float brightness, int pick, bool pickable)
    {
        AddCrown(o, rotation, offset, brightness);
        AddFloated(o, rotation, offset, brightness, pick, pickable);
    }

    // A floating model's sprite (FloatSprite): placed with the object, moved towards the eye along the line from the object's place, masked, lit and picked as the
    // model's other sprites (Part_Draw_ draws it with them)
    // orig: Part_Draw_ (model.c), Part_DrawSpriteLocY_ (model.c)
    private void AddFloated(in SceneObject o, SceneMatrix rotation, Vector3 offset, float brightness, int pick, bool pickable)
    {
        if (_collectingBody || _assets.FloatedSprite(NameOf(o.ModelId), o.Frame, o.TexturePhases, o.HiddenGroups) is not { } sprite)
        {
            return;
        }
        var at = FloatSprite.Pulled(Transform(new Vector3(sprite.X, sprite.Y, sprite.Z), rotation) + offset, offset, _crownView.Eye);
        foreach (var part in _poses.Floated(NameOf(o.ModelId), o.Frame, o.TexturePhases, o.HiddenGroups))
        {
            Add(_arena.Mesh, part, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), at, brightness, 1f, pick, unlit: false, pickable,
                foliage: o.IsTree && _crownView.Subject?.Strategy is { Room: null } ? Foliage.Floated : Foliage.None);
        }
    }

    // A tree standing on a drawn tile (its light negative: RenderTile_ lights it from its tile, TreeLight) adds its model's crown, moved towards the eye and left
    // out when too near it (TreeCrown); masked and lit as the tree, picking nothing (the terrain's polygon it is in the original picks no object).
    // orig: RenderTile_ (tnew.c); its loop over the tile's objects: class 1 (+0x6C) only, the light byte then set negative, AddTreeSprite_ called
    // orig: AddTreeSprite_ (tnew.c); the crown placed by the object's rotation (+0x2C) and position (+0x08), the light byte negated for Terrain_AddPoly_
    // UNCERTAIN: the terrain polygon's light row taken as the tree's own (ModelLevel), and the polygon's depth as a model's (tested and written)
    private void AddCrown(in SceneObject o, SceneMatrix rotation, Vector3 offset, float brightness)
    {
        if (o.Light >= 0 || _collectingBody || _assets.TreeCrown(NameOf(o.ModelId), o.Frame, o.TexturePhases) is not { } crown)
        {
            return;
        }
        var at = TreeCrown.Pulled(Transform(new Vector3(crown.X, crown.Y, crown.Z), rotation) + offset, _crownView.Eye);
        if (!TreeCrown.Shown(at, _crownView.Eye))
        {
            return;
        }
        foreach (var part in _poses.Crown(NameOf(o.ModelId), o.Frame, o.TexturePhases))
        {
            Add(_arena.Mesh, part, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), at, brightness, 1f, ScenePick.None, unlit: false, pickable: false,
                foliage: _crownView.Subject?.Strategy is { Room: null } ? Foliage.Canopy : Foliage.None);
        }
    }

    // a model-space point turned by a placing's rows (row vector)
    // new: moved here from GpuRenderer.cs (its size ratchet)
    private static Vector3 Transform(Vector3 v, SceneMatrix m) => new(
        (v.X * m.M11) + (v.Y * m.M21) + (v.Z * m.M31),
        (v.X * m.M12) + (v.Y * m.M22) + (v.Z * m.M32),
        (v.X * m.M13) + (v.Y * m.M23) + (v.Z * m.M33));

    // row-vector product: a first, then b
    private static SceneMatrix Multiply(SceneMatrix a, SceneMatrix b)
    {
        var r1 = Transform(new Vector3(a.M11, a.M12, a.M13), b);
        var r2 = Transform(new Vector3(a.M21, a.M22, a.M23), b);
        var r3 = Transform(new Vector3(a.M31, a.M32, a.M33), b);
        return new SceneMatrix(r1.X, r1.Y, r1.Z, r2.X, r2.Y, r2.Z, r3.X, r3.Y, r3.Z);
    }
}
