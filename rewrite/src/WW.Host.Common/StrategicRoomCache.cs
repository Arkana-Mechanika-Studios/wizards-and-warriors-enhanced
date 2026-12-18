using System.Numerics;
using WW.HostApi;

namespace WW.Host.Common;

// new: An orbit or another draw of a guest frame can reuse the same cutaway.
// The game reuses its scene buffers, so remember their values, never their addresses.
internal sealed class StrategicRoomCache
{
    private StrategicRoom? _room;
    private int _spoke;
    private int _interior;
    private float _feet;
    private SceneBspPlacement[] _placements = [];
    private SceneBspModel[] _models = [];

    public StrategicRoom? Find(in SceneFrame scene, Vector3 eye, float feet) =>
        _room is not null && _room.Eye == eye && _feet == feet &&
        _spoke == scene.Spoke && _interior == scene.InteriorBspId &&
        scene.PlacementSpan.SequenceEqual(_placements) && scene.ModelSpan.SequenceEqual(_models)
            ? _room : null;

    public void Remember(in SceneFrame scene, float feet, StrategicRoom room)
    {
        _spoke = scene.Spoke;
        _interior = scene.InteriorBspId;
        _feet = feet;
        if (_placements.Length != scene.PlacementCount) _placements = new SceneBspPlacement[scene.PlacementCount];
        if (_models.Length != scene.ModelCount) _models = new SceneBspModel[scene.ModelCount];
        scene.PlacementSpan.CopyTo(_placements);
        scene.ModelSpan.CopyTo(_models);
        _room = room;
    }
}
