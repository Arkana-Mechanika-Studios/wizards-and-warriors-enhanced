using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// The level's load from a save: the party's and the creatures' records and bodies, the props and items placed, the load's random draws. Run once,
/// as the world is built; a creature made while the level runs and a scene's prop are placed through it later.
/// </summary>
// orig: RestoreCurrentGame_, SegRead_MonsterData_ (segwrite.c); LoadPropObject_ (scenload.c): the parts listed below
public sealed partial class LevelLoad(StartingGame start, GameState state, TerrainRegistry registry, WorldMover mover, WalkLevel level, IAnimationSets animations,
    WalkItemObjects objects, CreatureAttachments attachments, CreatureEntry entry, CreatureDecisions decisions, bool ownsTheWorld)
{
    private const float MoveBudgetScale = 32f;          // InitPCToMonster_: 16 * 2 times the walking speed
    private const int AirAbility = 5;                   // InitPCToMonster_: the record's word +0x28, the sixth ability
    private const byte DefaultObjectFlags = 2;          // GraphObj_Create_: the word at +0x74 starts as 2
    private const byte CreatureFlags108 = 2;            // LoadMonsterGFX_ (monster.c): +0x6C
    private const byte ShipKind = 0x40;                 // SegRead_SetMonAttachments_: the type's byte +0x131, a ship
    private const float CornerOffset = 640f, CornerSink = -192f;
    private const int AttachPlaces = 16;               // STAND-IN(-): a body's attach places (GRAPHOBJ +0x5C): 16, or its model's count where more
    private const int SequenceSlots = 256;              // a model's animation table

    private readonly CreatureTable _roster = state.Creatures;
    // the bodies' shadows (SetMonsterShadow_), over the creature table's types
    private readonly MonsterAppearance _appearance = new(state.Creatures, new WalkAppearanceSeams(state.Creatures));
    private readonly ObjectWorld _world = state.World;
    private readonly PartyMotion _motion = state.Motion;
    private readonly GameRandom _random = state.Random;
    private readonly Dictionary<int, WalkVoice> _voices = [];
    private readonly Dictionary<int, CreatureTemplate?> _templates = [];

    /// <summary>The type record's facts of the creature in a slot (the record's +0), null where the slot's creature has none.</summary>
    public CreatureTemplate? TemplateOf(int slot) => _templates.GetValueOrDefault(slot);

    /// <summary>
    /// Loads the party and the creatures in the original's order. The load's random draws are the game's first and come in this order: the members'
    /// look timers, the trees' kinds, the props' animated textures, then each creature's set-up. A draw added before or between them shifts every
    /// later one (the session replay shows it at its first frame), so the order is this method's, and the generator must be untouched when it starts.
    /// </summary>
    /// <param name="order">The turn order, set as the level starts.</param>
    /// <param name="steered">The member the player steers.</param>
    /// <param name="items">The item table: the bodies' weapon reach.</param>
    /// <returns>The kind each record of the level's foliage list drew (an index into the list's kinds).</returns>
    // new: the order of the load's parts, as Deep6Spoke_ and RestoreCurrentGame_ call them
    public IReadOnlyList<int> Run(TurnOrder order, int steered, IReadOnlyList<ItemKind> items)
    {
        if (_random.Seed != start.RandomSeed)
        {
            throw new InvalidOperationException("the level load's draws must be the game's first: the generator was drawn before the load");
        }
        PlaceTheParty(order, steered, entry);
        // a party from another segment keeps its timers: NewSpokeSegment_ runs no InitPartyMonsters_ (six draws fewer)
        if (!start.FromOtherSegment)
        {
            PartyTimers();
        }
        // orig: LoadStaticObjects_ (scenload.c), SegRead_ObjectData_ (segwrite.c); C# (LevelLoadDraws)
        var foliage = LevelLoadDraws.Foliage(start.Foliage, _random);
        PropPhases.Drawn(LevelLoadDraws.PropTextures(start.PropTextureFrames, _random));
        PlaceTheCreatures(entry);
        // a restored save keeps its creatures' ramping (RestoreCurrentGame_ holds gRetainMonsterRamping at 1 around its segment's read); a level never
        // visited reads no segment
        if (!start.RestoredFromSave && start.FreshEntries is null)
        {
            EndRamping();
        }
        ArmTheBodies(items);
        return foliage;
    }

    // orig: RestoreCurrentGame_ (segwrite.c); the member loop, what the moving reads
    private void PlaceTheParty(TurnOrder order, int steered, CreatureEntry? entry)
    {
        _world.Party.AddRange(start.PartySlots);
        // a session's new adventure's world, set aside with nobody in it (v18d), has no turn order to set
        if (!start.FromOtherSegment && _world.Party.Count > 0)
        {
            order.Init(steered, _world.Party);   // Deep6Spoke_ sets the turn order as the level starts (InitPCAOPNextOrder_); a segment change keeps it
        }
        for (var i = 0; i < start.BannerLeaders.Count; i++)
        {
            _motion.BannerLeader[i] = start.BannerLeaders[i];
        }
        for (var i = 0; i < start.CameraRotation.Count; i++)
        {
            _motion.CameraRotation[i] = start.CameraRotation[i];
        }
        foreach (var m in start.Members)
        {
            PlaceMember(m, entry, start.FromOtherSegment);
        }
    }

    /// <summary>
    /// A member's creature record set from its start and its body made (filed in the grid unless it comes from another segment, whose move files it): the
    /// load's member loop, and a member a session's player brings into the running level (the controller's <c>ProcMsgADDPC_</c>, its record laid in a slot).
    /// </summary>
    // orig: RestoreCurrentGame_ (segwrite.c); the member loop's body; ProcMsgADDPC_ (network.c) for a joining player's member
    internal void PlaceMember(StartingMember m, CreatureEntry? entry, bool fromOtherSegment)
    {
        var c = _roster[m.Slot];
        c.Position = m.Position;
        c.Angles = m.Angles;
        c.LastStep = m.LastStep;
        c.WalkGoal = m.WalkGoal;
        c.WalkSpeed = m.WalkSpeed;
        c.MoveBudget = m.WalkSpeed * MoveBudgetScale;
        c.Height = m.Height;
        c.Target = m.Target;
        c.Riding = m.Riding;
        c.Mount = m.Mount;
        c.Flags = m.Flags;
        c.Flags2 = m.Flags2;
        c.ImpulseDirection = m.ImpulseDirection;
        c.ImpulseSpeed = m.ImpulseSpeed;
        c.DeathState = m.DeathState;
        c.AiFlags = m.AiFlags;
        c.InUse = 1;
        c.Group = m.Group;
        c.PartyFollow = m.PartyFollow;
        c.Player = m.Record.Player = m.Player;
        c.MemberMass = m.Record.BodySize;
        m.Fight?.Restore(c, m.Record);
        // InitPCToMonster_ does not write the spell and item words (+0xF4, +0xF8): the record's zeros; the man record goes over the rest
        c.CurrentSpell = 0;
        c.CurrentItem = 0;
        // its air from the record's sixth ability (the saved man record's air then goes over the amounts; the lungs' words stay)
        entry?.MemberAir(m.Slot, m.Record.Abilities[AirAbility]);
        m.RestoreMan?.Invoke(c);
        c.EyeParts = m.EyeParts;
        if (m.EyesShutAtLoad)
        {
            WW.Core.Creatures.CreatureTurn.ShutEyes(c);
        }
        CreatureMotion.UpdateMatrix(c);
        var body = MemberBody(m, c);
        body.SetCollisionBase(m.Position);
        _world.CreatureObjects[m.Slot] = body;
        // a party from another segment is filed by the move, once its places are world places (NewSpokeSegment_'s AddOList_)
        if ((m.AiFlags & CreatureFlags.Gone) == 0 && !fromOtherSegment)
        {
            _world.Grid.Add(body, m.Position);
        }
        _roster.Count = m.Slot >= _roster.Count ? m.Slot + 1 : _roster.Count;
    }

    // a member's object, not yet placed: its model's facts, its group table, its shadow
    // orig: LoadMonsterGFX_ (monster.c); a member's body, before RestoreCurrentGame_ files it
    private WorldObject MemberBody(StartingMember m, Creature c)
    {
        var body = new WorldObject
        {
            ObjectTag = ObjectRef.Creature(m.Slot).Value,
            Frame = m.Frame,
            State = m.State,
            FallTime = m.FallTime,
            Visible = (byte)(m.Visible ? 1 : 0),
            ModelLift = m.ModelLift,
            ModelRadius = m.ModelRadius,
            TileX = -1,
            Creature = c,
            Sequences = Sequences(m.Animations),
            Animations = m.Animations,
            Attachments = m.Attachments,
            FrameMotion = m.FrameMotion,
            Parts = new WorldObject?[PartsOf(m.Attachments)],
        };
        body.CreatePolygonGroups(m.EyeParts, false);        // GraphObj_Create_'s group table, as a creature's
        _appearance.SetShadow(m.Slot, body);                 // LoadMonsterGFX_'s SetMonsterShadow_: a member has no template, so texture 0
        return body;
    }

    // a body's attach places: 16, or its model's count where it has more
    internal static int PartsOf(ModelAttachments? points) => points is { Count: > AttachPlaces } ? points.Count : AttachPlaces;

    // each loaded body's weapon reach, which the turn's InWeaponRange_ reads: the item table's reach of the weapon in its first hand; a creature made later gets its
    // own where it is dressed (CreatureEntry.Equip), a swap where the hands change (WeaponChoice.SwapCreature)
    // orig: InWeaponRange_ (trange.c); its read of Item[+0x126].range
    private void ArmTheBodies(IReadOnlyList<ItemKind> items)
    {
        for (var slot = 0; slot < _roster.Count; slot++)
        {
            var c = _roster[slot];
            var weapon = c.Equipment[0];
            c.WeaponReach = weapon >= 0 && weapon < items.Count ? items[weapon].Reach : 0;
        }
    }

    // orig: SegRead_MonsterData_ (segwrite.c)
    // for each creature of the segment: its record set up from its template at the saved place (InitMONSToMonster_, which rolls its hit points), then the saved
    // fields over it (StartingCreature.Restore: the man record and the segment's own words), its object made and filed
    private void PlaceTheCreatures(CreatureEntry? entry)
    {
        // every slot past the party is cleared before the creatures are read (the read's memset of gMonster[6..n)): a slot the segment leaves empty is zeros
        var slots = start.CreatureCount > _roster.Count ? start.CreatureCount : _roster.Count;
        for (var slot = CreatureTable.PartySlots; slot < slots; slot++)
        {
            _roster[slot].Clear();
        }
        foreach (var s in start.Creatures)
        {
            if (entry is not null && s.Template is { } template)
            {
                // the place and angles are read before the set-up: taken from the saved fields laid on a scratch record
                var saved = new Creature();
                s.Restore(saved);
                entry.Init(s.Slot, s.RecordId, template, saved.Position, saved.Angles);
            }
            PlaceCreature(s, s.Slot);
        }
        _roster.Count = slots;
    }

    // a creature the save caught in action 12 (as its action or its argument) is set back to standing ready: its action, argument and gait 0,
    // the ready animation (asked 47) as its action's animation and its sequence, its phase clock 0, and that animation played
    // orig: SegRead_Segment_ (segwrite.c)
    // its tail while gRetainMonsterRamping is 0, which Deep6Spoke_ clears; Anim_Ready_ and IntrMonsterAnimSet_ are AnimationSets'
    // orig: RestoreCurrentGame_ (segwrite.c); it sets gRetainMonsterRamping to 1 before its InitSpoke_ and back to 0 after
    private const int ReadyAsked = 47, NoSequence = -1;

    private void EndRamping()
    {
        for (var slot = 0; slot < _roster.Count; slot++)
        {
            var c = _roster[slot];
            if (c.InUse == 0 || (c.Action != CreatureAction.Waiting && c.ActionArg != CreatureAction.Waiting) || !_world.CreatureObjects.ContainsKey(slot))
            {
                continue;
            }
            c.Action = 0;
            c.ActionArg = 0;
            c.Gait = 0;
            var ready = (short)animations.ReadyAnimation(slot, ReadyAsked);
            c.ActionAnimation = ready;
            c.AnimSeq = ready;
            c.PhaseClock = 0;
            animations.PlayAnimation(slot, c.ActionAnimation, NoSequence, NoSequence, NoSequence);
        }
    }

    // every member slot's timers as a level loads: the ready wait 3 s, the ready look 5 to 12 s (its draw)
    // orig: InitPartyMonsters_ (monster.c); as the original behaves: for each of the six slots gPCReadyWait 3,000, gPCReadyLook (Random_(8) + 5) * 1,000
    // C: it also clears each slot's pack words, gPCAop's player word, the party's direction and the hold trigger's monster; the walk keeps none of them
    private void PartyTimers()
    {
        const int ReadyWaitMs = 3000, LookRange = 8, LookBase = 5, Ms = 1000;
        for (var m = 0; m < PartyMotion.Members; m++)
        {
            _motion.ReadyWait[m] = ReadyWaitMs;
            _motion.ReadyLook[m] = (_random.Next(LookRange) + LookBase) * Ms;
        }
    }

    // a creature restored in its slot, its object made and filed, and what the save says hung on it hung again
    // orig: SegRead_MonsterData_ (segwrite.c); its object half, as PlaceTheCreatures' loop body; C# (CreatureAttachments.Restore)
    private void PlaceCreature(StartingCreature s, int slot)
    {
        s.Restore(_roster[slot]);
        MakeBody(s, slot);
        FileBody(s, slot, null);
        if (_roster[slot].Type is { } type && (type.KindFlags & ShipKind) != 0)
        {
            attachments.HangWheel(slot);
        }
        else
        {
            attachments.Restore(slot, s.AttachedItems);
        }
        if (s.Template is { } template)
        {
            entry.LookRestored(slot, template, s.AttachedItems);
            entry.ScaleRestoredExperience(_roster[slot], template);
        }
        // orig: SegRead_MonsterData_ (segwrite.c); as the original behaves:, the saved shadow word -1 clears the object's +0x7E last
        if (s.Body.ShadowGone)
        {
            _world.CreatureObjects[slot].ShadowTexture = WorldObject.NoShadow;
        }
    }

    /// <summary>A creature's object is made in its slot, not yet placed: its model's facts, its turning object with what the save kept of it, and nothing hanging on it.</summary>
    // orig: LoadMonsterGFX_ (monster.c); the object, before the record is set; its NewRotObject_ calls
    // orig: SegRead_MonsterData_ (segwrite.c); its RObj_Read_ into the object's turning object
    public void MakeBody(StartingCreature s, int slot)
    {
        _templates[slot] = s.Template;
        _world.CreatureObjects[slot] = new WorldObject
        {
            ObjectTag = ObjectRef.Creature(slot).Value,
            ObjectFlags = DefaultObjectFlags,
            Flags108 = CreatureFlags108,
            State = s.Body.State,
            FallTime = s.Body.FallTime,
            Visible = s.Body.Visible,
            ModelLift = s.Body.ModelLift,
            ModelRadius = s.Body.ModelRadius,
            TileX = -1,
            Creature = _roster[slot],
            Sequences = Sequences(s.Animations),
            Animations = s.Animations,
            Frame = s.Frame,
            Attachments = s.Attachments,
            FrameMotion = s.FrameMotion,
            Parts = new WorldObject?[PartsOf(s.Attachments)],
        };
        // GraphObj_Create_'s group table: as long as the model's first part has groups, group 0 shown
        _world.CreatureObjects[slot].CreatePolygonGroups(s.EyeParts, false);
        // orig: LoadMonsterGFX_ (monster.c); as the original behaves: SetMonsterShadow_, the record's type already restored
        _appearance.SetShadow(slot, _world.CreatureObjects[slot]);
        _world.MonsterTextures.Register(slot, _world.CreatureObjects[slot], s.TextureFrames, _random);
        if (s.Turning is { } t)
        {
            var body = _world.CreatureObjects[slot];
            body.Turning = TurningObject.Make(t.Model, body, t.Flags);
            if (t.Saved is { } saved)
            {
                body.Turning.Restore(saved);
            }
        }
    }

    /// <summary>A creature's object is filed in the world: a made creature's at its place, turned; its voice, eyes and matrix.</summary>
    // orig: SegRead_MonsterData_ (segwrite.c)
    // orig: MonsterEntry_ (monster.c); for a made one (AddOList_, GraphObj_CalcCollBase_)
    public void FileBody(StartingCreature s, int slot, (Vec3 At, Vec3 Angles)? place)
    {
        var c = _roster[slot];
        if (place is { } p)
        {
            c.Position = p.At;
            c.Angles = p.Angles;
        }
        if (!_voices.TryGetValue(s.RecordId, out var voice))
        {
            _voices[s.RecordId] = voice = new WalkVoice { Kinds = s.Sounds };
        }
        c.Voice = voice;
        c.EyeParts = s.EyeParts;
        WW.Core.Creatures.CreatureTurn.ShutEyesAtLoad(c);
        CreatureMotion.UpdateMatrix(c);
        var position = place is { } q ? q.At : s.Body.Position;
        var body = _world.CreatureObjects[slot];
        body.SetCollisionBase(position);
        if (s.Body.OnTheGrid)
        {
            _world.Grid.Add(body, position);
        }
        // the object is only listed (AddOList_) and its base set: it stays where it was made (0, 0, 0, on no tile) until SetMonsterGraphObject_ puts it, at a
        // save's load or in the next world frame's drawing
    }

    /// <summary>The first frames of the placed objects' animated textures, drawn by the load and handed to their objects.</summary>
    public PropTexturePhases PropPhases { get; } = new();

    /// <summary>Files a prop or item of the level's list: on the ground as its record says, in the registry, which lights it, and in the object grid.</summary>
    // orig: LoadPropObject_ (scenload.c), LoadItemObject_ (scenload.c)
    // as the original behaves: the placing; the emitters, sounds and animations of the record are not here
    public WorldObject PlaceObject(StartingObject placed)
    {
        var body = new WorldObject
        {
            Position = placed.Position,
            ObjectTag = placed.Tag,
            ObjectFlags = placed.ObjectFlags,
            LightFlags = placed.LightFlags,
            Flags108 = placed.Kind108,
            Frame = placed.Frame,
            Animations = placed.Animations,
            Sequences = placed.Animations?.Sequences ?? [],
            PropMass = placed.PropMass,
            PropFloats = placed.PropFloats,
            ModelLift = placed.ModelLift,
            ModelRadius = placed.ModelRadius,
            Visible = placed.Visible,
            Heading = placed.Angles.Y,
            TileX = -1,
            TextureFrames = placed.TextureFrames,
        };
        body.Position = OnTheGround(placed);
        registry.Move(body, body.Position);
        _world.Grid.Add(body, body.Position);
        body.SetCollisionBase(body.Position);
        // filed among the terrain objects, items as props, and the item rules' view of it (a box's type bits are its prop record's)
        var propFlags = new ObjectRef(placed.Tag).IsProp && start.Props.TryGetValue(body.Slot, out var prop) ? prop.Kind : (byte)0;
        body.CreatePolygonGroups(placed.Groups, (propFlags & 0x10) != 0);
        objects.File(body, placed.Angles, placed.Data, propFlags, placed.ModelHeight);
        // SegRead_ObjectData_: a saved item's extension comes back with it (a dropped item keeps its instance)
        if (placed.Instance is { } instance)
        {
            objects.KeepInstance(body.Slot, instance);
        }
        if (body.TextureFrames.Count > 0)
        {
            PropPhases.Owner(body);
        }
        return body;
    }

    // orig: LoadPropObject_ (scenload.c);: a prop in a building goes on its floor only if its record says so
    // outdoors one with a height of zero goes on the ground; one that rests on four corners takes the lowest and sinks by 192
    private Vec3 OnTheGround(StartingObject placed)
    {
        var at = placed.Position;
        if (!placed.Ground.Adjusts)
        {
            return at;
        }
        if (level.AreaAt(at) != -1)
        {
            return placed.Ground.SnapsToInterior ? mover.AdjustBase(at, 0f) : at;
        }
        // C: the test is on the bits without the sign
        if (at.Y != 0f)
        {
            return at;
        }
        at = mover.AdjustBase(at, placed.Ground.OutdoorLift);
        if (!placed.Ground.FollowsTerrain)
        {
            return at;
        }
        at = LowestCorner(at, -CornerOffset, 0f);
        at = LowestCorner(at, CornerOffset, 0f);
        at = LowestCorner(at, 0f, -CornerOffset);
        at = LowestCorner(at, 0f, CornerOffset);
        return at with { Y = (float)(at.Y + (double)CornerSink) };
    }

    // orig: LoadPropObject_ (scenload.c); one corner:
    private Vec3 LowestCorner(Vec3 at, float dx, float dz)
    {
        var corner = mover.AdjustBase(at with { X = at.X + dx, Z = at.Z + dz }, 0f);
        return X87.Below(corner.Y, at.Y) ? at with { Y = corner.Y } : at;
    }

    // every body carries the 256 sequences the fight's animation indexes (a body without a model has empty ones)
    internal static IReadOnlyList<AnimationSequence> Sequences(ModelAnimations? animations) => animations?.Sequences ?? new AnimationSequence[SequenceSlots];
}
