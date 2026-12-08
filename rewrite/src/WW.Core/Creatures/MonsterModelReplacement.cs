using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Creatures;

/// <summary>What giving a creature a new body object asks of the model loader, the objects and the creature's slot.</summary>
// new: the boundary of MonsterModelReplacement; each member names the original's call it stands for
public interface IModelReplacementSeams
{
    /// <summary>The model of a kind (a member's own in its slot) is read into a slot.</summary>
    // orig: LoadMonsterModel_ (monster.c) seam: the model loader (called with the creature and the slot)
    void LoadModel(int mon, int slot);

    /// <summary>The rotated-object trees of the creature's model are loaded.</summary>
    // orig: LoadModelRotObj_ (monster.c) seam: the model loader
    void LoadRotationObjects(int mon);

    /// <summary>A new object of the model in a slot, with the model's own facts (its sequences and loaded bits, its lift and radius).</summary>
    // orig: GraphObj_Create_ (graphobj.c) seam: the objects
    WorldObject CreateBody(uint model);

    /// <summary>The creature's object, or null where it has none.</summary>
    // orig: _gMonster (monster.c); the record's pointer +4
    WorldObject? ObjectOf(int mon);

    /// <summary>The creature's object is freed: the slot has none after it.</summary>
    // orig: GraphObj_Free_ (graphobj.c) seam: the objects
    void FreeObject(int mon);

    /// <summary>The creature's slot holds the object.</summary>
    // orig: _gMonster (monster.c); the record's pointer +4
    void SetObject(int mon, WorldObject body);
}

/// <summary>
/// A creature's body object is replaced by one of the model it is given: the model is read when its slot is empty, the new object takes the old one's flags,
/// visibility and state, the old object is freed, and the new one takes the creature's tag, its shadow and the first frame of the creature's animation.
/// </summary>
// orig: ReplaceMonsterModelGFX_ (monster.c); as the original behaves; tests: WW.FunctionTests Logic1AdaptersB2
public sealed class MonsterModelReplacement(CreatureTable table, ModelTable models, MonsterAppearance appearance, IModelReplacementSeams seams)
{
    private const byte CreatureObjectState = 2;

    /// <summary>Gives creature <paramref name="mon"/> a new object of the model of <paramref name="kind"/> (a member's: its own slot's).</summary>
    // orig: ReplaceMonsterModelGFX_ (monster.c); as the original behaves
    // C: the old object's word at +0x74 is copied whole and its dword at +0x78 too; the C# keeps the low byte of the word (ObjectFlags) and no reader of the dword
    public void Replace(int mon, int kind)
    {
        var slot = mon < CreatureTable.PartySlots ? ModelTable.MemberSlot(mon) : kind;
        if (models[slot] == 0)
        {
            seams.LoadModel(mon, slot);
        }
        seams.LoadRotationObjects(mon);
        var made = seams.CreateBody(models[slot]);
        var old = seams.ObjectOf(mon) ?? throw new InvalidOperationException($"creature {mon} has no object to replace");
        made.ObjectFlags = old.ObjectFlags;
        made.Visible = old.Visible;
        made.State = old.State;
        seams.FreeObject(mon);
        seams.SetObject(mon, made);
        appearance.SetShadow(mon, made);
        made.Flags108 = CreatureObjectState;
        made.ObjectTag = ObjectRef.Creature(mon).Value;
        var c = table[mon];
        if (made.Animations?.IsLoaded(c.AnimSeq) != true)
        {
            c.AnimSeq = 0;
        }
        made.Frame = made.Sequences[c.AnimSeq].First;
    }
}
