namespace WW.HostApi;

/// <summary>
/// The host's answer to "what is under the cursor", carried as <see cref="Value"/> in <see cref="FrameInput.PickedObjectId"/>: a scene object, a model of a placed BSP,
/// or nothing. The runner turns it into the game's own object tag; the host never sees game tags.
/// </summary>
/// <param name="Value">The code: -1 nothing, a scene object's id, or a BSP model's code (<see cref="BspModel"/>).</param>
// new: replaces gTargetId as the original's draw routines leave it (drawTri_, drawTriPerspec_, the BSP span routines; Card_FindSelectedModel_ on a card)
public readonly record struct ScenePick(int Value)
{
    /// <summary>The code of nothing under the cursor (the sky, the terrain).</summary>
    public const int None = -1;

    private const int BspModelBit = 0x40000000;
    private const int ModelMask = 0xFFFF;
    private const int BspShift = 16;
    private const int BspMask = 0x3FFF;

    /// <summary>The code of a scene object.</summary>
    public static int Object(SceneObjectId id) => id.Value;

    /// <summary>The code of model <paramref name="model"/> of the placement of BSP <paramref name="bspId"/>.</summary>
    public static int BspModel(int bspId, int model) => BspModelBit | ((bspId & BspMask) << BspShift) | (model & ModelMask);

    /// <summary>Whether a code is a BSP model's.</summary>
    public static bool IsBspModel(int pick) => pick >= 0 && (pick & BspModelBit) != 0;

    /// <summary>The BSP id of a BSP model's code.</summary>
    public static int BspOf(int pick) => (pick >> BspShift) & BspMask;

    /// <summary>The model number of a BSP model's code.</summary>
    public static int ModelOf(int pick) => pick & ModelMask;
}
