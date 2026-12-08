using WW.Content;
using WW.Content.Bsp;
using WW.Core.Collision;
using WW.Core.Composition;
using WW.Core.Physics;
using WW.Runner.Assets;

namespace WW.Runner.Walk;

/// <summary>The models of the ships', rafts' and wrecks' turning objects, each loaded once for the creature that first needs it, as the original keeps them.</summary>
// new: holds g_RotObjBSP, g_RotObjBSP2 and g_RotObjBSP1 (monster.c) for the load; the ship's and the wreck's are two loads of the same file
internal sealed class TurningModels(IGameFiles files, ClipHullSizes hulls)
{
    private const string ModelRoot = "models/", WarshipModel = ModelRoot + "monster/WARSHIP.BSP", RaftModel = ModelRoot + "monster/RAFT.BSP";
    private const int ShipBit = 0x40, WreckBit = 0x80, RaftBit2 = 1;
    private const uint ShipKind = 2, WreckKind = 1;
    private const int Ship = 0, Raft = 1, Wreck = 2;
    private readonly TurningModel?[] _loaded = new TurningModel?[3];

    /// <summary>
    /// The turning object a creature of <paramref name="type"/> is made with, and what the save kept of it: a ship's (template bit 0x40), a raft's (+0x132 bit 1)
    /// or a wreck's (bit 0x80); null for any other creature.
    /// </summary>
    // orig: LoadMonsterGFX_ (monster.c); its three NewRotObject_ calls, in order: the last that applies is the object's
    // orig: LoadModelRotObj_ (monster.c); as the original behaves: each model loaded once (Load_RotObjectBSP_), a missing file is fatal (D6Err_)
    public StartingTurning? For(CreatureType type, SavedTurning? saved)
    {
        StartingTurning? made = null;
        if ((type.KindFlags & ShipBit) != 0)
        {
            made = new StartingTurning(Model(Ship, WarshipModel), ShipKind, saved);
        }
        if ((type.KindFlags2 & RaftBit2) != 0)
        {
            made = new StartingTurning(Model(Raft, RaftModel), ShipKind, saved);
        }
        if ((type.KindFlags & WreckBit) != 0)
        {
            made = new StartingTurning(Model(Wreck, WarshipModel), WreckKind, saved);
        }
        return made;
    }

    // orig: Load_RotObjectBSP_ (bspfile.c); the model's own collision, as a level's interior's
    private TurningModel Model(int global, string name)
    {
        if (_loaded[global] is not { } model)
        {
            var bsp = files.Exists(name) ? BspLevel.Parse(files.Read(name)) : throw new ContentFormatException($"DEEP6: Unable To Load {name[ModelRoot.Length..]}");
            _loaded[global] = model = new TurningModel(name, new BspMover(bsp.ToCollisionHull(), bsp.ToPlacedModels(), hulls));
        }
        return model;
    }
}
