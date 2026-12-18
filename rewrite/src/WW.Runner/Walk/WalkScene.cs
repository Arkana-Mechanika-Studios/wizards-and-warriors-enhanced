using WW.Core;
using WW.Core.Camera;
using WW.Core.Particles;
using WW.Core.Physics;
using WW.Core.SpellAnimation;
using WW.Core.PartyMovement;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.World;
using WW.HostApi;

namespace WW.Runner.Walk;

/// <summary>
/// Turns the walking world into the scene a host draws: the party's and the props' objects, and the buildings. The water's tiles and waves and the live effects' pieces and sprites are built here too
/// (the Water method and the Effects partial); the sky and the fog are not; the
/// props within <see cref="DrawRange"/> of the view, the same limit as the recorded scenes.
/// </summary>
// new: STAND-IN(D6ProcessSpoke_): the world drawing of D6ProcessSpoke_ (d6spoke.c); the scene builder of level3-architecture.md section 2.3, as far as the
// viewer draws
public sealed unsafe partial class WalkScene
{
    /// <summary>How far from the view a prop is drawn, in world units.</summary>
    public const float DrawRange = 12000f;

    /// <summary>The most items made while the walk runs that one frame draws (the world item list's 512 and the 32 missiles).</summary>
    public const int MostMadeDrawn = 544;

    /// <summary>The most objects hanging on bodies drawn in one frame.</summary>
    public const int MostHungDrawn = 256;

    // the most pieces the live effects draw: two for each of the 32 slots
    // the most creatures made while the walk runs drawn in one frame
    private const int MostMadeCreaturesDrawn = 64;

    // the creature slots a made creature's id can stand for
    private const int CreatureSlots = 4096;

    private const int EffectPiecesDrawn = EffectPieces.PiecesPerSlot * EffectPieces.SlotsDrawn;

    // the parts a body's hung objects are numbered by (the most attach points a model has, rounded up)
    private const int HungPartsPerBody = 32;

    /// <summary>
    /// Outdoors a host draws the world this many times as far as the game's far plane (the view distance, gViewDist x 1,024: 8 to 16 tiles, so 16 to 32), all
    /// round the eye as far as that plane reaches at the view's corners. Ours (Pop 2, play test 9): the original's distance is the
    /// rules' (the creatures' reach reads it) and stays theirs; the drawing reaches further, set by the same slider and keys. Under water and inside, the
    /// original's distance.
    /// </summary>
    public const int DrawnFurther = 2;

    /// <summary>
    /// How far from the view the far objects reach (<see cref="SceneFrame.FarObjects"/>), in world units: 64 tiles, past the farthest a host draws (Pop 2: 32
    /// tiles to a wide view's corners, 1.7 times that), so that nothing pops in at the edge of the view.
    /// </summary>
    public const float FarRange = 65536f;

    private const float Zoom = 2f;                     // the zoom of every recorded frame of the session
    private const int FullLight = 31;

    private readonly WalkWorld _world;
    private readonly int _partyCount;
    private readonly List<int> _modelIds;
    private readonly List<(int Slot, int ModelId, int Frame)> _creatures = [];
    private readonly List<(int ModelId, WorldObject Body, Mat3 Orientation)> _props = [];
    private readonly SceneObject[] _objects;
    private readonly SceneBspPlacement[] _placements;
    private readonly SceneObject* _objectsAt;
    private readonly SceneBspPlacement* _placementsAt;
    private readonly SceneBspModel[] _models;
    private readonly SceneBspModel* _modelsAt;
    private readonly int _spoke;
    private readonly int[] _interiorBsp;
    private readonly int[] _itemModelIds;
    private readonly int _madeIdBase;
    private readonly int _trees;                    // the first props are the foliage's trees (their light is the drawn tile's: TreeLight)
    private readonly int _hungIdBase;
    private readonly int _effectIdBase;
    private readonly Dictionary<string, int> _effectModelIds = [];
    private readonly int _madeCreatureIdBase;
    private readonly List<string> _names;
    private readonly Func<WW.Core.Characters.PartyMember, IReadOnlyList<WW.Core.Fight.ItemKind>, Screens.MemberLook?> _dress;
    private readonly Func<int, int, SceneFit> _helmFit;
    private readonly Func<int, string> _creatureModelOf;
    private readonly HashSet<WW.Core.Physics.WorldObject> _hung = [];
    private readonly Dictionary<int, uint> _hungTags = [];          // each hung object's own tag (its GRAPHOBJ +0x70) by its scene id
    private readonly SceneObject[] _far;
    private readonly SceneObject* _farAt;
    private readonly SceneWater _water;
    private readonly (SceneWaterTile[] Tiles, SceneWave[] Waves) _waterArrays;   // kept so the pinned arrays live as long as the scene

    /// <summary>The scene of one walk; the models' names are <see cref="ModelNames"/>, the buildings' <see cref="BspNames"/>.</summary>
    /// <param name="world">The world drawn.</param>
    /// <param name="start">The walk's start.</param>
    /// <param name="names">Share the leader's model ids across seats (v19c), or use a private list when null.</param>
    public WalkScene(WalkWorld world, WalkStart start, List<string>? names = null)
    {
        _world = world;
        _spoke = start.Game.Spoke;
        _partyCount = start.MemberModels.Count;
        _names = names ?? [];
        _creatureModelOf = start.CreatureModelOf;
        _dress = start.MemberLook;
        _helmFit = start.HelmFitOf;
        _modelIds = [.. start.MemberModels.Select(name => NameOf(name ?? ""))];
        foreach (var (slot, creature) in start.CreatureModels)
        {
            _creatures.Add((slot, NameOf(creature.ModelName), creature.Frame));
        }
        // the props the world placed (LevelProps), in its order: the trees first, each of the kind the world drew as the level loaded, then the saved objects
        var placed = 0;
        foreach (var tree in start.Foliage)
        {
            if (tree.ByKind[world.FoliageKinds[tree.Record]] is { } scenic)
            {
                _props.Add((NameOf(scenic.ModelName), world.PlacedProps[placed++], Matrix(scenic.Angles)));
            }
        }
        _trees = _props.Count;
        foreach (var scenic in start.Objects)
        {
            _props.Add((NameOf(scenic.ModelName), world.PlacedProps[placed++], Matrix(scenic.Angles)));
        }
        // every item model is named up front (the renderer loads a model when first drawn), so an item made while the walk runs is drawn with its own
        _itemModelIds = [.. start.ItemModels.Select(name => name.Length == 0 ? -1 : NameOf(name))];
        // the effects' models and the storms', named up front as the items' are
        foreach (var name in EffectModels.Files.Values.Append(EffectModels.BurnCollapse).Append(EffectModels.FireStorm)
                     .Append(EffectModels.RockStorm).Append(EffectModels.IceStorm).Append(EffectModels.Viper).Append(EffectModels.IceRaven).Distinct())
        {
            _effectModelIds[name] = NameOf(name);
        }
        NameTheLooks();
        _madeIdBase = _partyCount + _creatures.Count + _props.Count;
        ModelNames = _names;
        BspNames = [.. start.Level.Interiors.Interiors.Select(p => p.Name)];
        _interiorBsp = [.. Enumerable.Range(0, BspNames.Count)];
        // what hangs on a body (an item in the hand, a stuck arrow) has an id of its own past the made items': the parent's id times the parts, plus its part
        _hungIdBase = _madeIdBase + WW.Core.Items.LevelObjects.Capacity;
        // a live effect's pieces have ids past the hung objects': two a slot (its place and its tip)
        _effectIdBase = _hungIdBase + _madeIdBase * HungPartsPerBody;
        // a creature made while the walk runs (a summoned one) has an id past the effects', by its slot
        _madeCreatureIdBase = _effectIdBase + EffectPiecesDrawn;
        _objects = GC.AllocateArray<SceneObject>(_madeIdBase + MostMadeDrawn + MostHungDrawn + EffectPiecesDrawn + MostMadeCreaturesDrawn, pinned: true);
        _placements = GC.AllocateArray<SceneBspPlacement>(BspNames.Count, pinned: true);
        _models = GC.AllocateArray<SceneBspModel>(Math.Max(1, world.Events?.Doors.Values.Sum(d => d.Models.Length) ?? 0), pinned: true);
        _links = PassageLinks();
        _passages = GC.AllocateArray<ScenePassage>(Math.Max(1, _links.Length), pinned: true);
        fixed (ScenePassage* passages = _passages) _passagesAt = passages;
        _far = GC.AllocateArray<SceneObject>(Math.Max(1, _creatures.Count + _props.Count), pinned: true);
        fixed (SceneObject* o = _objects)
        fixed (SceneBspPlacement* p = _placements)
        fixed (SceneBspModel* m = _models)
        fixed (SceneObject* f = _far)
        {
            // the arrays are pinned for this object's life, so the addresses stay valid after the fixed block
            _objectsAt = o;
            _placementsAt = p;
            _modelsAt = m;
            _farAt = f;
            PinEffectBuffers();
        }
        (_water, _waterArrays) = Water(start.Level.Water);
        var interiors = start.Level.Interiors.Interiors;
        for (var i = 0; i < _placements.Length; i++)
        {
            _placements[i] = new SceneBspPlacement(i, Vec3(interiors[i].Origin), interiors[i].Box.MinX, interiors[i].Box.MinZ, interiors[i].Box.MaxX, interiors[i].Box.MaxZ);
        }
    }

    // a prop loaded while the walk runs (a smashed prop's replacement) is drawn in the smashed one's place, with its id, so a pick still names it
    // orig: LoadPropObject_ (scenload.c)
    private void ReplaceSmashedProps()
    {
        for (; _replacedProps < _world.Crates.Made.Count; _replacedProps++)
        {
            var made = _world.Crates.Made[_replacedProps];
            var at = _props.FindIndex(p => p.Body.Slot == made.Slot);
            var model = _names.IndexOf(made.ModelName);
            if (model < 0)
            {
                model = _names.Count;
                _names.Add(made.ModelName);
            }
            if (at >= 0)
            {
                _props[at] = (model, made.Body, Matrix(made.Angles));
            }
        }
    }

    private int _replacedProps;

    /// <summary>The model files by id.</summary>
    public IReadOnlyList<string> ModelNames { get; }

    /// <summary>The static water for this level, available even while a player is shopping.</summary>
    public SceneWater LevelWater => _water;

    // the list the models are named in (a session's other scenes over this world name theirs in it too)
    internal List<string> Names => _names;

    /// <summary>The buildings by id.</summary>
    public IReadOnlyList<string> BspNames { get; }

    /// <summary>Where the buildings stand, for tests that place the party.</summary>
    public IReadOnlyList<SceneBspPlacement> Placements => _placements;

    /// <summary>The party's leader, for a host that reports where the walk ended.</summary>
    public SceneObject Leader => Creature(0, _world.World.CreatureObjects[0], null);

    /// <summary>The view's height over the leader, for the same report.</summary>
    public float ViewHeight => _world.Camera.Position.Y - _world.World.CreatureObjects[0].Creature!.Position.Y;

    /// <summary>
    /// The game's object tag of a host's pick (<see cref="ScenePick"/>), 0 for nothing: a creature's <c>0x20000000 | slot</c>, a prop's or item's own tag, a BSP model's
    /// <c>0x80000000 | bsp &lt;&lt; 16 | entity id</c> when an entity moves it.
    /// </summary>
    // orig: drawTri_, drawTriPerspec_ (mpoly.c)
    // the tags the draw routines leave in gTargetId: GRAPHOBJ.flags for a model, the entity id + (BSP << 16) + 0x80000000 for a
    // BSP surface (d_span.c's spans). STAND-IN(drawTri_, drawTriPerspec_): a surface of a model with no entity (the building itself) gives 0; in the original
    // such a surface keeps the tag an earlier
    // draw left (psurf +16 decides, meaning UNCERTAIN), so a wall in front of a hit hides it here and not there
    public uint TagOf(int pick)
    {
        if (pick >= ReplacementBase && !ScenePick.IsBspModel(pick) && _world.InSession && !LegacyItemPicks)
        {
            return MadeItemTag(pick, (pick - ReplacementBase) % WW.Core.Items.LevelObjects.Capacity);
        }
        if (pick >= _madeCreatureIdBase && pick < _madeCreatureIdBase + CreatureSlots && !ScenePick.IsBspModel(pick))
        {
            return ObjectRef.Creature(pick - _madeCreatureIdBase).Value;   // a made creature picks itself
        }
        if (pick >= _effectIdBase && !ScenePick.IsBspModel(pick))
        {
            return 0;                                                   // an effect is not a thing to click
        }
        if (pick >= _hungIdBase && !ScenePick.IsBspModel(pick))
        {
            // a hung object picks its own tag (drawTri_ reads the drawn object's +0x70): a ship's wheel the ship's part (LoadShipWheelAttachObject_), an item
            // 0x10000000 + its number (LoadAttachItemObject_), which ProcessAction_ ignores; a member's worn look has no object and picks the body (UNCERTAIN)
            return _hungTags.TryGetValue(pick, out var own) ? own : TagOf((pick - _hungIdBase) / HungPartsPerBody);
        }
        if (ScenePick.IsBspModel(pick))
        {
            var bsp = ScenePick.BspOf(pick);
            var model = ScenePick.ModelOf(pick);
            if (_world.Events?.Doors.TryGetValue(bsp, out var doors) == true)
            {
                foreach (var e in doors.Entities)
                {
                    if (e.Model == model && model != 0 && e.Type > 0)
                    {
                        return ObjectRef.EntityTag | (uint)(bsp << 16) | (uint)(e.EntityId & 0xFFFF);
                    }
                }
            }
            return 0;
        }
        if (pick < 0)
        {
            return 0;
        }
        if (pick < _partyCount + _creatures.Count)
        {
            var slot = pick < _partyCount ? pick : _creatures[pick - _partyCount].Slot;
            return ObjectRef.Creature(slot).Value;
        }
        if (pick >= _madeIdBase)
        {
            return MadeItemTag(pick, pick - _madeIdBase);
        }
        var prop = pick - _partyCount - _creatures.Count;
        return prop < _props.Count ? OriginalTag(_props[prop].Body) : 0;
    }


    /// <summary>The scene of the frame just stepped; valid until the next call.</summary>
    public SceneFrame Build(uint timeMs, int? member = null)
    {
        var camera = _world.Camera;
        var count = 0;
        _hung.Clear();
        _hungTags.Clear();
        for (var slot = 0; slot < _partyCount; slot++)
        {
            if (_world.World.CreatureObjects.TryGetValue(slot, out var body))
            {
                var look = Look(slot);
                _objects[count++] = Creature(slot, body, look);
                count = Hung(count, new SceneObjectId(slot), body);
                count = Worn(count, slot, body, look);
            }
        }
        ReplaceSmashedProps();
        var eye = camera.Position;
        for (var i = 0; i < _creatures.Count; i++)
        {
            var (slot, modelId, _) = _creatures[i];
            // a cleared creature has no object any more (MonsterClear_); a slot made again in play is drawn by MadeCreatures with its new kind's model
            if (!Remade(slot) && _world.World.CreatureObjects.TryGetValue(slot, out var body) && Near(body.Position, eye))
            {
                _objects[count++] = new SceneObject(new SceneObjectId(_partyCount + i), SceneObjectKind.Creature, modelId, Vec3(body.Position), Turned(body), body.Frame, 0, Seen(body), body.Light, 0, SceneObjectId.None, -1, Phases(body), Hidden(body));
                count = Hung(count, new SceneObjectId(_partyCount + i), body);
            }
        }
        count = MadeCreatures(count, eye);
        count = NearbyProps(count, eye);
        count = MadeItems(count, eye);
        count = Effects(count, eye);
        var area = _world.Published.CameraArea;
        var interior = area >= 0 && area < _interiorBsp.Length ? _interiorBsp[area] : -1;
        var published = _world.Published;
        var atmosphere = SkyScene.With(new SceneAtmosphere(default, 0, (int)_world.Simulation.Clock.Hhmm)
        {
            WavePhase = published.WavePhase,
            SkyType = published.SkyType,
            Underwater = published.Underwater,
            SpriteLightHeld = _world.GameRules.IsOn(Core.RuleSets.RuleSwitches.SpriteLightRange),
        }, _world.Sky);
        var (shadows, shadowCorners) = Shadows(count);
        return new SceneFrame(timeMs, _spoke, interior, Camera(camera), atmosphere, _objectsAt, count, _placementsAt, _placements.Length, _modelsAt, MovedModels())
        {
            FarObjects = _farAt,
            Passages = _passagesAt,
            PassageCount = NearbyPassages(eye, member ?? _world.Steered),
            FarObjectCount = FarObjects(eye),
            Sprites = _spritesAt,
            SpriteCount = Sprites(eye, camera),
            Bitmaps = _bitmapsAt,
            BitmapCount = Bitmaps(),
            Lights = _lightsAt,
            LightCount = Lights(eye),
            Shadows = ShadowsAt,
            ShadowCount = shadows,
            ShadowVertices = ShadowCornersAt,
            ShadowVertexCount = shadowCorners,
            Water = _water,
            PartyCount = _partyCount,
        };
    }

    // a prop's light this frame: a tree's from the tile it stands on (TreeLight: RenderTile_ sets it each frame), any other's its own
    // orig: RenderTile_ (tnew.c); its loop over the tile's objects: kind 1 (a tree) only
    // a FULLBRIGHT prop (its record's +0x21 bit 0x02: LevelContents puts it in the light flags' bit 1) is drawn at the brightest row
    // orig: Part_Draw_ (model.c); GRAPHOBJ +0x75 bit 1 tested before the light
    private static bool FullyLit(WorldObject body) => (body.LightFlags & FullBrightFlag) != 0;

    private const byte FullBrightFlag = 0x02;

    private sbyte PropLight(int prop, WorldObject body) =>
        prop < _trees && _world.Terrain is { } tiles && TreeLight.Of(tiles, body.TileX, body.TileZ, _world.Sky.LightAdjust) is var light and not 0 ? light : body.Light;

    // The level's creatures and props past DrawRange and within FarRange, for a host that sees further (presentation only: the frame's hash and rules never see them).
    // Built as the near ones are, without what hangs on them, the made items and the effects (all small and near).
    private int FarObjects(Vec3 eye)
    {
        var count = 0;
        for (var i = 0; i < _creatures.Count; i++)
        {
            if (!Remade(_creatures[i].Slot) && _world.World.CreatureObjects.TryGetValue(_creatures[i].Slot, out var body) && !Near(body.Position, eye) && Within(body.Position, eye, FarRange))
            {
                _far[count++] = new SceneObject(new SceneObjectId(_partyCount + i), SceneObjectKind.Creature, _creatures[i].ModelId, Vec3(body.Position), Turned(body), body.Frame, 0,
                    body.Visible != 0, body.Light, 0, SceneObjectId.None, -1, Phases(body), Hidden(body));
            }
        }
        var mover = _world.World.CreatureObjects.GetValueOrDefault(_world.Steered);
        for (var i = 0; i < _props.Count; i++)
        {
            var body = _props[i].Body;
            if (!Near(body.Position, eye) && Within(body.Position, eye, FarRange) && _world.ItemObjects.Exists(body.Slot))
            {
                _far[count++] = PlacedProp(i, mover);
            }
        }
        return count;
    }

    // The outdoor water as a host draws it: each tile's kind of water and whether its first corner waves, decoded as the rules' surface test reads the map.
    // orig: Terrain_IsUnderwater_ (terrain.c)
    // the table choice (kinds past the sixth share the first) and the corner rule (a corner waves only between four wet tiles) of
    // TerrainWater.IsUnderwater
    private static (SceneWater Water, (SceneWaterTile[], SceneWave[]) Arrays) Water(WW.Core.Physics.TerrainWater water)
    {
        const int firstSharedTable = 7, sharedTable = 1;
        var tiles = GC.AllocateArray<SceneWaterTile>(Math.Max(1, water.Width * water.Height), pinned: true);
        var waves = GC.AllocateArray<SceneWave>(Math.Max(1, water.Tables.Length), pinned: true);
        byte At(int x, int z) => (long)z * water.Width + x is var i && i >= 0 && i < water.Water.Length ? water.Water[i] : (byte)0;
        for (var z = 0; z < water.Height; z++)
        {
            for (var x = 0; x < water.Width; x++)
            {
                var here = At(x, z);
                var waves4 = (here & 1) != 0 && At(x - 1, z) != 0 && At(x, z - 1) != 0 && At(x - 1, z - 1) != 0;
                tiles[(z * water.Width) + x] = new SceneWaterTile(here == 0 ? (byte)0 : here >= firstSharedTable ? (byte)sharedTable : here, waves4);
            }
        }
        for (var k = 0; k < water.Tables.Length; k++)
        {
            var t = water.Tables[k];
            waves[k] = new SceneWave(t.Base, t.Amplitude, t.SpeedX, t.SpeedZ);
        }
        fixed (SceneWaterTile* t = tiles)
        fixed (SceneWave* w = waves)
        {
            // pinned for the scene's life, as the frame's arrays
            return (new SceneWater(water.Width, water.Height, t, w, water.Tables.Length), (tiles, waves));
        }
    }

    // the items made while the walk runs, each with its kind's model (a kind with none is not drawn, as the original makes no object for it); a missile in
    // flight turns as it flies. MadeItemPick distinguishes reused slots in a session. An item hanging on a body uses the body's pick (Hung).
    private int MadeItems(int count, Vec3 eye)
    {
        foreach (var made in _world.ItemObjects.Made)
        {
            if (count >= _objects.Length)
            {
                break;
            }
            var body = made.Body;
            if (!Near(body.Position, eye) || body.Visible == 0 || _hung.Contains(body))
            {
                continue;
            }
            var model = ItemModel(made.Kind);
            if (model < 0)
            {
                continue;
            }
            var flying = _world.Deeds.Launcher?.Flight.Missiles.Slots.FirstOrDefault(s => s.Active && s.Body?.Object == body);
            var orientation = flying?.Body is { } m ? m.Orientation : Matrix(new Vec3(0f, body.Heading, 0f));
            _objects[count++] = new SceneObject(new SceneObjectId(MadeItemPick(made.Slot)), SceneObjectKind.Item, model, Vec3(body.Position), Matrix(orientation), 0, 0, true, body.Light, 0,
                SceneObjectId.None, -1);
        }
        return count;
    }

    // A slot of the level's loaded creatures that was made again while the walk runs (an encounter's, a summons' or the fauna's slot a save brought back, taken by a
    // new creature): its load's model is no longer its own. 1.1.2 drew both models on the one body (issue #4: a skeleton on a worgur, a bird on a butterfly).
    // orig: RECreateMonsterObject_ (scenload.c), MonsterEntry_ (monster.c); the slot's one object takes the new kind's model
    private bool Remade(int slot) => _world.MadeCreatures.Contains(slot);

    // the creatures made while the walk runs (summoned), each with its template's body model, named when first drawn (the renderer reads the names by id)
    private int MadeCreatures(int count, Vec3 eye)
    {
        foreach (var slot in _world.MadeCreatures)
        {
            if (count >= _objects.Length || !_world.World.CreatureObjects.TryGetValue(slot, out var body) || body.Creature is not { } c || !Near(body.Position, eye))
            {
                continue;
            }
            var name = _creatureModelOf(c.Kind);
            if (name.Length == 0)
            {
                continue;
            }
            var model = _names.IndexOf(name);
            if (model < 0)
            {
                model = _names.Count;
                _names.Add(name);
            }
            var id = new SceneObjectId(_madeCreatureIdBase + slot);
            _objects[count++] = new SceneObject(id, SceneObjectKind.Creature, model, Vec3(body.Position), Turned(body), body.Frame, 0, Seen(body), body.Light, 0,
                SceneObjectId.None, -1, Phases(body), Hidden(body));
            count = Hung(count, id, body);
        }
        return count;
    }

    // the model id of an item kind's model, or -1
    private int ItemModel(int kind)
    {
        var kinds = _world.Inventory.Kinds;
        return ItemModelId(kind > 0 && kind < kinds.Count ? kinds[kind].Model : -1);
    }

    // the model id of an item model number, or -1
    private int ItemModelId(int model) => model >= 0 && model < _itemModelIds.Length ? _itemModelIds[model] : -1;

    // Every door, lift or turning part that stands away from where the file has it, as the collision holds it: a sliding one is shifted by its origin, a
    // turning one turned about its pivot. BSP units become world units (x 16, Bsp2WorldTrans_).
    // orig: MoveEntity_ (entity.c)
    // it leaves BSPMODEL.origin, and the entity's rot and matrix, which the BSP drawing reads; FromModelSpace in BspMover is the same turn
    private int MovedModels()
    {
        if (_world.Events is not { } events)
        {
            return 0;
        }
        var count = 0;
        foreach (var (bsp, doors) in events.Doors)
        {
            for (var m = 1; m < doors.Models.Length; m++)
            {
                var model = doors.Models[m];
                if (!model.Moves)
                {
                    continue;
                }
                if (model.Turns && model.Turn != Mat3.Identity)
                {
                    // point * R + (pivot - pivot * R): the turn about the pivot
                    var pivot = Scale(model.Pivot);
                    var turned = Times(pivot, model.Turn);
                    _models[count++] = new SceneBspModel(bsp, m, Matrix(model.Turn), new SceneVec3(pivot.X - turned.X, pivot.Y - turned.Y, pivot.Z - turned.Z));
                }
                else if (!model.Turns && model.Origin != default)
                {
                    _models[count++] = new SceneBspModel(bsp, m, Matrix(Mat3.Identity), Vec3(Scale(model.Origin)));
                }
            }
        }
        return count;
    }

    private const float WorldPerBspUnit = 16f;

    private static Vec3 Scale(Vec3 v) => new(v.X * WorldPerBspUnit, v.Y * WorldPerBspUnit, v.Z * WorldPerBspUnit);

    private static Vec3 Times(Vec3 v, Mat3 m) => new(
        (v.X * m.M00) + (v.Y * m.M10) + (v.Z * m.M20), (v.X * m.M01) + (v.Y * m.M11) + (v.Z * m.M21), (v.X * m.M02) + (v.Y * m.M12) + (v.Z * m.M22));

    // a member's body: its dressed model (else its plain one) with the hair and eye groups its look shows, the eyes' as the body has them
    private SceneObject Creature(int slot, WorldObject body, (Screens.MemberLook Look, int ModelId)? look)
    {
        var c = body.Creature!;
        var hidden = look is { } l ? (l.Look.HiddenGroups & ~EyeGroups) | (Hidden(body) & EyeGroups) : 0;
        return new SceneObject(new SceneObjectId(slot), SceneObjectKind.Creature, look?.ModelId ?? _modelIds[slot], Vec3(c.Position), Matrix(c.Orientation), MemberFrame(body), 0,
            Shown(slot, body), FullLight, 0, SceneObjectId.None, -1, HiddenGroups: hidden);
    }

    private static bool Near(Vec3 a, Vec3 b) => Within(a, b, DrawRange);

    private static bool Within(Vec3 a, Vec3 b, float range) => Math.Abs(a.X - b.X) <= range && Math.Abs(a.Z - b.Z) <= range;

    // where each of a body's animated textures stands, 16 bits each; a body has few (the most any model of the game has is two)
    // orig: GraphObj_UpdateAnimTextures_ (graphobj.c); the shorts at the graph object's +0x9C
    internal static ulong Phases(WW.Core.Physics.WorldObject body)
    {
        ulong phases = 0;
        for (var i = 0; i < Math.Min(body.TexturePhases.Length, MostPhases); i++)
        {
            phases = WithPhase(phases, i, body.TexturePhases[i]);
        }
        return phases;
    }

    /// <summary>The most animated textures a scene object's phases hold.</summary>
    internal const int MostPhases = 4;

    // the packed phases with texture i's phase laid in: 16 bits each, the first texture's lowest (SceneObject's texture phases)
    internal static ulong WithPhase(ulong phases, int i, long phase) => phases | ((ulong)(ushort)phase << (16 * i));

    // the polygon groups the body's table does not show, a bit each; a body without a table draws all its groups
    // orig: Part_Draw_ (model.c); the object's group table (+0x64) it reads for each polygon
    private static uint Hidden(WW.Core.Physics.WorldObject body)
    {
        uint hidden = 0;
        var groups = body.PolygonGroups;
        if (groups.Length == 0)
        {
            return 0;
        }
        for (var g = 0; g < 32; g++)
        {
            if (g >= groups.Length || groups[g] == 0)
            {
                hidden |= 1u << g;
            }
        }
        return hidden;
    }

    private static SceneCamera Camera(CameraState c) => new(Vec3(c.Position), Matrix(c.View), Zoom);

    // orig: GraphObj_UpdateMatrix_ (graphobj.c); the heading, then roll, then pitch, as the creature's orientation is built
    private static Mat3 Matrix(Vec3 angles)
    {
        var trig = TrigTables.Game;
        var m = trig.TurnY(Mat3.Identity, X87.Chop(angles.Y));
        m = trig.TurnZ(m, X87.Chop(angles.Z));
        return trig.TurnX(m, X87.Chop(angles.X));
    }

    // a creature's body is drawn turned by its creature's matrix, a ship's by its own, which its turning object rocked as it was drawn (DrawnTurning)
    // orig: Model_Draw_ (model.c); the object's matrix +0x2C, built by SetMonsterGraphObject_ from the creature's angles, rebuilt by a ship's tilt
    private static SceneMatrix Turned(WorldObject body) => Matrix(DrawnTurning.Rocks(body) ? body.Orientation : body.Creature!.Orientation);

    private static SceneMatrix Matrix(Mat3 m) => new(m.M00, m.M01, m.M02, m.M10, m.M11, m.M12, m.M20, m.M21, m.M22);

    private static SceneVec3 Vec3(Vec3 v) => new(v.X, v.Y, v.Z);
}
