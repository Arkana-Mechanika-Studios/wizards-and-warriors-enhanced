namespace WW.HostApi;

/// <summary>A sliding door or lift in world units. The centre and horizontal radii describe the closed
/// doorway or the platform footprint. Only a lift has vertical Travel. Control is the pick of an
/// available switch. LiftButton keeps the association for a second rider while the car is moving.</summary>
// new: A guest needs the same association between the moving model and its control as the host.
public readonly record struct ScenePassage(int Pick, int Mate, int Control, SceneVec3 Centre,
    float HalfX, float HalfZ, float Travel, float Offset, bool Automatic, bool Running, bool RimOccupied = false,
    bool NeedsKey = false, bool MissingKey = false, int LiftButton = ScenePick.None);
