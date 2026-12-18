using WW.Host.Common.Gpu;
using WW.HostApi;

namespace WW.Host.Common;

// new: Regular play and the moving world behind a host menu must use the same camera.
internal sealed partial class WalkSession
{
    private readonly FollowCamera _follow;
    private readonly StrategicWalk _walk = new();
    private (int X, int Y) _drawnCursor;
    private (int Width, int Height) _drawnPixels;

    private FrameInput WalkInput(FrameInput input)
    {
        if (!_options.Scripted && !InScreen && _drawnPixels == _window.Pixels)
        {
            return _walk.Input(input, Drawing, _window.MousePixel, _window.Pixels);
        }
        _walk.Reset();
        return input;
    }

    // A moved click belongs to the last displayed projection, even if a camera key was pressed this turn.
    private void RefreshWorldPick()
    {
        // A scene's object pointers expire on the next step. Benchmark runs can skip drawing intermediate steps.
        if (_options.DrawEvery == 1 && !InScreen && _lastWorld.View.Subject.HasValue && Drawing.Scene.ObjectCount > 0 &&
            (_drawnCursor != _window.MousePixel || _drawnPixels != _window.Pixels))
        {
            _pick = Drawing.PickAt(_window.MousePixel);
        }
    }

    private void SelectCamera(CameraMode mode)
    {
        _walk.Reset();
        if (mode == CameraMode.Shoulder)
        {
            _follow.Select(mode);
            return;
        }
        if (!FollowCamera.IsPlayMode(mode) && !(DebugViews && Drawing.DrawsDebugViews))
        {
            return;
        }
        _follow.Select(mode);
        _startMode = CameraMode.Party;
        if (_party is { } eye)
        {
            _camera.Select(FollowCamera.IsPlayMode(mode) ? CameraMode.Party : mode, eye);
        }
    }

    private void PrepareWorld(in SceneFrame scene, uint elapsed, bool quiet)
    {
        var eye = ViewPoint.Of(scene.Camera);
        (_party, Drawing.Scene) = (eye, scene);
        StartCamera();
        var overlay = Files is null ? _game.LastOverlay : (_models ??= new Runner.Screens.ScreenModels(Files)).WithBody(_game.LastOverlay, _game);
        var keys = quiet ? default : _window.HeldCameraKeys();
        var wheel = quiet ? 0f : _window.TakeWheel();
        var view = _follow.Enabled
            ? _follow.View(scene, overlay, Drawing.CameraSpace, keys, elapsed / 1000f, wheel, _game.SoloPoseFrame)
            : _camera.View(eye, keys, elapsed / 1000f, wheel);
        var tactical = _camera.IsTactical && Drawing.DrawsDebugViews && TacticalPick;
        _pickSource = view.Subject.HasValue || tactical ? PickSource.Tactical : PickSource.Classic;
        _window.EnableOrbit(!quiet && view.Subject?.Strategy is not null);
        if (quiet || (TakesEscape && !overlay.CanResumeFight) || _options.Scripted || _options.DrawEvery != 1) _walk.Reset();
        else view = _walk.Show(scene, view, overlay);
        _lastWorld = (overlay, view, _camera.Label);
    }
}
