namespace WW.HostApi;

/// <summary>
/// A shadow on the ground under a drawn object: a convex polygon of <see cref="VertexCount"/> vertices of the frame's shadow vertices, from
/// <see cref="FirstVertex"/>, laid on the floor below the object or on the outdoor ground's triangles, with the shadow picture spread over it. A host draws it
/// only when it draws its <see cref="Owner"/>. Presentation only: not part of the frame the game's rules know.
/// </summary>
/// <param name="Owner">The object it lies under.</param>
/// <param name="FirstVertex">Its first vertex in <see cref="SceneFrame.ShadowVertexSpan"/>.</param>
/// <param name="VertexCount">Its vertices, in order around it (3 or more).</param>
// orig: Shadow_Draw_, Shadow_TileSplitDraw_ (mshadow.c); the polygons they hand to clipDrawPoly_
// new: carries them to a host with no game types
public readonly record struct SceneShadow(SceneObjectId Owner, int FirstVertex, int VertexCount);

/// <summary>A corner of a shadow's polygon: its place and where on the shadow picture it lies (0 to 1 across, 0 to 1 down).</summary>
/// <param name="Position">The place, in world units.</param>
/// <param name="U">Across the picture: 0 its left column, 1 its right.</param>
/// <param name="V">Down the picture: 0 its top row, 1 its bottom.</param>
// orig: Shadow_Draw_ (mshadow.c); its polygon's five floats (x, y, z, u, v), u and v in texels up to the picture's width and height less one
public readonly record struct SceneShadowVertex(SceneVec3 Position, float U, float V);
