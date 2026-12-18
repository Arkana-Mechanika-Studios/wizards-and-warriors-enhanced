using System.Numerics;
using WW.HostApi;
using WW.Runner.Assets;

namespace WW.Host.Sdl.Gpu;

// new: the part of the renderer that draws the shadows the scene lays under its creatures
internal sealed unsafe partial class GpuRenderer
{
    // the shadow's darkness: the software drawing's shadowVal 4 and the card's translucency 0x8004, level 4 of 8 (UNCERTAIN: the card's blend of that level)
    private const float ShadowAlpha = 0.5f;

    private readonly HashSet<SceneObjectId> _drawn = [];
    private float[] _shadowVertices = new float[16 * MeshBatch.Stride];
    private int[] _shadowIndices = new int[3 * 14];

    private CameraSpace? _space;
    public CameraSpace CameraSpace => _space ??= new CameraSpace(_assets, _modelNames, _bspNames);

    private void AddPartyShadow(in SceneObject body, MeshBatch shadow, List<DrawItem>? projections)
    {
        var at = new Vector3(body.Position.X, body.Position.Y, body.Position.Z);
        // Negative keys reserve one streaming texture per party slot. Positive keys belong to spell effects.
        foreach (var part in _poses.Polygon((shadow.Vertices, shadow.Indices), shadow.Texture, changingKey: -1 - body.Id.Value))
        {
            // The party texture also holds the strategic view's coloured ground markers.
            Add(_arena.Mesh, part, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), at, 1f, 1f, ScenePick.None,
                unlit: true, pickable: false, shading: 2.5f, projections: projections);
        }
    }

    // Each shadow of the scene whose object this frame drew: its polygon (a fan from its first corner) with the shadow picture, black and half see-through, unlit,
    // with the translucent draws; its corners are already where the ground is.
    // orig: Shadow_Draw_, Shadow_TileSplitDraw_ (mshadow.c): clipDrawPoly_ of the polygon with s_no3DLight; the renderer's own blending
    private void AddShadows(in SceneFrame scene, bool following)
    {
        if (_shadowPicture is null)
        {
            return;
        }
        var corners = scene.ShadowVertexSpan;
        foreach (ref readonly var shadow in scene.ShadowSpan)
        {
            if ((following && shadow.Owner.Value < scene.PartyCount) || !_drawn.Contains(shadow.Owner) || shadow.VertexCount < 3)
            {
                continue;
            }
            foreach (var part in _poses.Polygon(Fan(corners.Slice(shadow.FirstVertex, shadow.VertexCount)), _shadowPicture))
            {
                Add(_arena.Mesh, part, new SceneMatrix(1, 0, 0, 0, 1, 0, 0, 0, 1), Vector3.Zero, 1f, ShadowAlpha, ScenePick.None, unlit: true, pickable: false, shading: 2);
            }
        }
    }

    // a polygon's corners as mesh vertices (place, picture u v, full brightness, no lightmap) and the triangles of its fan
    private (ReadOnlyMemory<float> Vertices, ReadOnlyMemory<int> Indices) Fan(ReadOnlySpan<SceneShadowVertex> polygon)
    {
        if (_shadowVertices.Length < polygon.Length * MeshBatch.Stride)
        {
            _shadowVertices = new float[polygon.Length * MeshBatch.Stride];
            _shadowIndices = new int[3 * polygon.Length];
        }
        for (var k = 0; k < polygon.Length; k++)
        {
            var c = polygon[k];
            var at = k * MeshBatch.Stride;
            (_shadowVertices[at], _shadowVertices[at + 1], _shadowVertices[at + 2], _shadowVertices[at + 3]) = (c.Position.X, c.Position.Y, c.Position.Z, c.U);
            (_shadowVertices[at + 4], _shadowVertices[at + 5], _shadowVertices[at + 6], _shadowVertices[at + 7]) = (c.V, 1f, 0f, 0f);
        }
        for (var k = 1; k < polygon.Length - 1; k++)
        {
            (_shadowIndices[3 * (k - 1)], _shadowIndices[(3 * (k - 1)) + 1], _shadowIndices[(3 * (k - 1)) + 2]) = (0, k, k + 1);
        }
        return (_shadowVertices.AsMemory(0, polygon.Length * MeshBatch.Stride), _shadowIndices.AsMemory(0, 3 * (polygon.Length - 2)));
    }
}
