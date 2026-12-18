using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Composition;

/// <summary>
/// A member's change of form in the walk: its old body comes off (<see cref="MonsterRemoval.RemoveModel"/>), a body of its form's model comes in its place
/// (<see cref="MonsterModelReplacement"/>, the model read for the member's slot by <see cref="StartingGame.MemberModelOf"/>), and the creature takes its height
/// and its walk goal's lift (<see cref="MonsterPolymorph"/>); its portrait follows its form.
/// </summary>
// new: the composition of IPolymorphSeams, IModelReplacementSeams and IMonsterRemovalSeams over the walk's world
public sealed class WalkPolymorphSeams : IPolymorphSeams, IModelReplacementSeams, IMonsterRemovalSeams
{
    private readonly CreatureTable _table;
    private readonly ObjectWorld _world;
    private readonly WalkClearSeams _clear;
    private readonly Func<int, PartyMember?> _members;
    private readonly IReadOnlyList<Fight.ItemKind> _kinds;
    private readonly Func<MemberModelRead, StartingBodyModel?> _models;
    private readonly ModelTable _slots = new();
    private readonly Dictionary<uint, StartingBodyModel?> _loaded = [];
    private readonly Dictionary<WorldObject, float> _heights = [];
    private readonly MonsterRemoval _removal;
    private uint _nextHandle;

    /// <summary>The seams over the walk's creatures, objects and members; the member slots' models count as loaded, as the level's load left them.</summary>
    public WalkPolymorphSeams(CreatureTable table, ObjectWorld world, WalkClearSeams clear, Func<int, PartyMember?> members, IReadOnlyList<Fight.ItemKind> kinds,
        Func<MemberModelRead, StartingBodyModel?> models)
    {
        (_table, _world, _clear, _members, _kinds, _models) = (table, world, clear, members, kinds, models);
        _removal = new MonsterRemoval(table, _slots, new int[CreatureTable.PartySlots], this);
        for (var m = 0; m < CreatureTable.PartySlots; m++)
        {
            _slots[ModelTable.MemberSlot(m)] = ++_nextHandle;
        }
        Polymorph = new MonsterPolymorph(table, this);
        Replacement = new MonsterModelReplacement(table, _slots, new MonsterAppearance(table, new WalkAppearanceSeams(table)), this);
    }

    /// <summary>The change of a creature's model (<c>PolymorphMonsterModel_</c>).</summary>
    public MonsterPolymorph Polymorph { get; }

    /// <summary>The new body of a model (<c>ReplaceMonsterModelGFX_</c>).</summary>
    public MonsterModelReplacement Replacement { get; }

    /// <summary>The member gets off its mount (<c>DismountRider_</c>), set by the walk.</summary>
    public Action<int, int>? Dismount { get; set; }

    /// <summary>The member is dressed again (<see cref="WalkWorld.Dress"/>), set by the walk.</summary>
    public Action<int>? Redress { get; set; }

    /// <summary>The creature's object follows it (<c>SetMonsterGraphObject_</c>), set by the walk.</summary>
    public Action<int>? Follow { get; set; }

    // ---- IPolymorphSeams ----

    /// <inheritdoc/>
    // orig: MyPCModel_ (monster.c); C# (MemberForms.Model)
    public int MemberModel(int member) => _members(member) is { } m ? MemberForms.Model(m) : 0;

    /// <inheritdoc/>
    // orig: RemoveMonsterModel_ (monster.c); C# (MonsterRemoval.RemoveModel), single play
    public void RemoveModel(int mon) => _removal.RemoveModel(mon, multiPlayer: false, controller: true);

    /// <summary>
    /// A member leaves play (a session's player leaving the world: the controller's <c>ProcMsgPEXIT_</c>): its enchantments end, it dismounts, its body is
    /// detached and freed, its model freed, its slot empty, the pointer lets go of it.
    /// </summary>
    // orig: PCMonsterRemove_ (monster.c); C# (MonsterRemoval.RemoveMember), as the network game's controller
    public void RemoveMember(int member) => _removal.RemoveMember(member, multiPlayer: true, controller: true);

    /// <summary>A member brought into play in a slot (a session's player joining): its own model counts as loaded, as the level's load leaves a member's.</summary>
    // orig: ProcMsgADDPC_ (network.c); PCMonsterEntry_ (monster.c): LoadMonsterGFX_ loads the member's model in its slot
    public void MemberModelLoaded(int member) => _slots[ModelTable.MemberSlot(member)] = ++_nextHandle;

    /// <summary>Every enchantment on a member ends (<see cref="RemoveMember"/>), set by the walk.</summary>
    public Action<int>? EndEnchantments { get; set; }

    /// <inheritdoc/>
    // orig: ReplaceMonsterModelGFX_ (monster.c); C# (MonsterModelReplacement.Replace)
    public void ReplaceModel(int mon, int kind) => Replacement.Replace(mon, kind);

    /// <inheritdoc/>
    public WorldObject? ObjectOf(int mon) => _world.CreatureObjects.GetValueOrDefault(mon);

    /// <inheritdoc/>
    /// <remarks>The height its model was read with; a body this class did not make answers 0.</remarks>
    public float ModelHeight(WorldObject body) => _heights.GetValueOrDefault(body);

    /// <inheritdoc/>
    // orig: AddOList_ (olist.c); C# (ObjectGrid.Add)
    public void AddToObjectList(WorldObject body, Vec3 place) => _world.Grid.Add(body, place);

    /// <inheritdoc/>
    public void Dress(int member) => Redress?.Invoke(member);

    /// <inheritdoc/>
    // orig: ReadPCPortrait_ (deep6.c); its MyPCPortrait_ (monster.c): C# (MemberForms.Portrait); the picture's reading is the host's
    public void ReadPortrait(int member)
    {
        if (_members(member) is { } m)
        {
            m.Portrait = MemberForms.Portrait(m);
        }
    }

    /// <inheritdoc/>
    /// <remarks>Presentation: the left box's picture of the member's model is the host's drawing.</remarks>
    public void SnapPicture(int member)
    {
    }

    /// <inheritdoc/>
    /// <remarks>Presentation: the cards' cycle is the host's drawing.</remarks>
    public void UpdateCardCycle()
    {
    }

    /// <inheritdoc/>
    public void SetGraphObject(int mon) => Follow?.Invoke(mon);

    // ---- IModelReplacementSeams ----

    /// <inheritdoc/>
    /// <remarks>
    /// A member's slot (128 + member) reads the model of its form (<see cref="MemberModel"/>), a character body in robes its robe variant; a handle names what
    /// was read.
    /// </remarks>
    // orig: LoadMonsterModel_ (monster.c); for a member its kind is MyPCModel_'s, its robes PCInRobes_'s (StartingGame.MemberModelOf)
    public void LoadModel(int mon, int slot)
    {
        var handle = ++_nextHandle;
        _loaded[handle] = _models(new MemberModelRead(mon, MemberModel(mon), _members(mon) is { } m && MemberForms.InRobes(m, _kinds), FixUps: true));
        _slots[slot] = handle;
    }

    /// <summary>The rules the game plays with: switches 1.1.23 and 1.1.24 (Classic, the original's, unless set).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>
    /// A member's robes changed in the sheet: its slot's model is read again, plainly (no fix-ups), by the sheet's kind and its robes, and its body takes
    /// it in place (its sequences, attach points, frames' moves, lift and height; the body's own state, its parts and groups stay).
    /// </summary>
    // orig: PCMChangeModel_ (pcmodel.c); in the walk the sheet took the slot's model (PCMGetModel_: freeModelFlag 0), so its else
    // C: branch frees gModelPtr[128 + member], reads the new one (SetModelReadDefaults_ with 2, Model_Read_) and sets the body's +0x68 to it
    // C: LoadMonsterModel_'s fix-ups are not made, as in the original: the body walks with the file's own sequences. For a member in a creature form this
    // C: hides no animation: the character-body fix-ups (CopyAnimSeq_ of 0x50 to 0x67, 0x21 to 0x1F, the splits of 0xAB, 0xA8 made from 0x9F) are made only
    // C: for a kind under 17, and a form's kind (beast 58 or 59, shade 38: MemberForms.Model) is not one, so its body never has them, at the level's load or
    // C: after PolyMorph_ (MonsterModelLoad.FixUps). What a robe change does skip for a form is the original's skip too: the beast's sequence 70 (the bow's
    // C: shot) copied from 85, and the copies of the ready sequences 0xB5 and 0xC3
    public void ChangeModel(int member)
    {
        if (_members(member) is not { } m)
        {
            return;
        }
        var slot = ModelTable.MemberSlot(member);
        if (_slots[slot] is var old and not 0)
        {
            _loaded.Remove(old);
        }
        var handle = ++_nextHandle;
        // Fixed: the sheet's kind has the ship's form (1.1.24), and the model read again gets LoadMonsterModel_'s fix-ups (1.1.23)
        var facts = _loaded[handle] = _models(new MemberModelRead(member, MemberForms.SheetModel(m, GameRules), MemberForms.InRobes(m, _kinds),
            FixUps: GameRules.IsOn(RuleSets.RuleSwitches.RobesKeepAnimations)));
        _slots[slot] = handle;
        if (ObjectOf(member) is not { } body)
        {
            return;
        }
        body.ModelLift = facts?.ModelLift ?? 0f;
        body.ModelRadius = facts?.ModelRadius ?? 0f;
        body.Sequences = LevelLoad.Sequences(facts?.Animations);
        body.Animations = facts?.Animations;
        body.Attachments = facts?.Attachments;
        body.FrameMotion = facts?.FrameMotion;
        _heights[body] = facts?.Height ?? 0f;
    }

    /// <inheritdoc/>
    /// <remarks>Nothing: a member has no type, so no turning object's tree (only a template's ship, raft or wreck flags load one).</remarks>
    // orig: LoadModelRotObj_ (monster.c); its tests of the type's +0x131 and +0x132 bits, through the record's type pointer (0 for a member)
    public void LoadRotationObjects(int mon)
    {
    }

    /// <inheritdoc/>
    // orig: GraphObj_Create_ (graphobj.c); as LevelLoad makes a member's body: the model's facts, the group table, the parts' places
    public WorldObject CreateBody(uint model)
    {
        var facts = _loaded.GetValueOrDefault(model);
        var body = new WorldObject
        {
            ModelLift = facts?.ModelLift ?? 0f,
            ModelRadius = facts?.ModelRadius ?? 0f,
            TileX = -1,
            Sequences = LevelLoad.Sequences(facts?.Animations),
            Animations = facts?.Animations,
            Attachments = facts?.Attachments,
            FrameMotion = facts?.FrameMotion,
            Parts = new WorldObject?[LevelLoad.PartsOf(facts?.Attachments)],
        };
        body.CreatePolygonGroups(facts?.EyeParts ?? 0, false);
        _heights[body] = facts?.Height ?? 0f;
        return body;
    }

    /// <inheritdoc/>
    public void FreeObject(int mon)
    {
        if (ObjectOf(mon) is { } body)
        {
            _heights.Remove(body);
        }
        _clear.FreeObject(mon);
    }

    /// <inheritdoc/>
    public void SetObject(int mon, WorldObject body)
    {
        body.Creature = _table[mon];
        _world.CreatureObjects[mon] = body;
    }

    // ---- IMonsterRemovalSeams: RemoveModel's ----

    /// <inheritdoc/>
    // orig: DismountRider_ (combat.c); C# (KillBookkeeping.Dismount) through the walk
    public void DismountRider(int mon, int mount) => Dismount?.Invoke(mon, mount);

    /// <inheritdoc/>
    public void FreeModel(uint handle) => _loaded.Remove(handle);

    /// <inheritdoc/>
    /// <remarks>Reached only by a member's removal from play (<see cref="RemoveMember"/>); a change of form keeps them.</remarks>
    public void RemoveAllEnchantments(int member) => (EndEnchantments ?? throw new InvalidOperationException("a change of form does not remove the member"))(member);

    /// <inheritdoc/>
    /// <remarks>C: the member's talk window (pctalk.c) is the drawing's: the walk keeps none, nothing to let go.</remarks>
    public void FreePartyTalk(int member)
    {
    }

    /// <inheritdoc/>
    public void DeleteHoldTriggers(int mon) => _clear.DeleteHoldTriggers(mon);

    /// <inheritdoc/>
    public void NpcDone(int mon) => _clear.NpcDone(mon);

    /// <inheritdoc/>
    public List<int> ActiveNpcs => _clear.ActiveNpcs;

    /// <inheritdoc/>
    public void ClearAttackQueue(int mon) => _clear.ClearAttackQueue(mon);

    /// <inheritdoc/>
    public void FreeAttachments(int mon) => _clear.FreeAttachments(mon);

    /// <inheritdoc/>
    public void RemoveFromObjectList(WorldObject body, Vec3 place) => _clear.RemoveFromObjectList(body, place);

    /// <inheritdoc/>
    public void RemoveFromRegistry(WorldObject body) => _clear.RemoveFromRegistry(body);

    /// <inheritdoc/>
    public uint Target => _clear.Target;

    /// <inheritdoc/>
    public void ClearTarget() => _clear.ClearTarget();
}
