using WW.Core.Physics;

namespace WW.Core.Creatures;

/// <summary>What changing a creature's model asks of the model, the object lists and the member's panels.</summary>
// new: the boundary of MonsterPolymorph; each member names the original's call it stands for
public interface IPolymorphSeams
{
    /// <summary>The model a member's sheet asks for.</summary>
    // orig: MyPCModel_ (monster.c) seam: the models
    int MemberModel(int member);

    /// <summary>The creature's model comes off its body.</summary>
    // orig: RemoveMonsterModel_ (monster.c); C# (MonsterRemoval.RemoveModel)
    void RemoveModel(int mon);

    /// <summary>The creature gets a new body of the model's kind.</summary>
    // orig: ReplaceMonsterModelGFX_ (monster.c); C# (MonsterModelReplacement.Replace)
    void ReplaceModel(int mon, int kind);

    /// <summary>The creature's object, or null where it has none.</summary>
    // orig: _gMonster (monster.c); the record's pointer +4
    WorldObject? ObjectOf(int mon);

    /// <summary>The height of the body's model.</summary>
    // orig: CalcModelHeight_ (model.c) seam: the model; called with the object's model and 0
    float ModelHeight(WorldObject body);

    /// <summary>The object is put on the object list at a place.</summary>
    // orig: AddOList_ (olist.c) seam: the object lists
    void AddToObjectList(WorldObject body, Vec3 place);

    /// <summary>The member's model is dressed.</summary>
    // orig: SetPCCostume_ (monster.c); C# (MemberCostume.Dress); called with the member and its model slot
    void Dress(int member);

    /// <summary>The member's portrait is read again.</summary>
    // orig: ReadPCPortrait_ (deep6.c) seam: the panels
    void ReadPortrait(int member);

    /// <summary>The member's picture of its model is snapped for the card.</summary>
    // orig: PCMSnapPic_ (pcmodel.c) seam: the panels; called with the member's record, the member, -28 and 1
    void SnapPicture(int member);

    /// <summary>The cards' cycle is updated.</summary>
    // orig: Card_UpdateCycle_ (cardctrl.c) seam: the panels; called with 2
    void UpdateCardCycle();

    /// <summary>The creature's object is told to the rest of the game.</summary>
    // orig: SetMonsterGraphObject_ (monster.c) seam
    void SetGraphObject(int mon);
}

/// <summary>A creature takes another model: its old body goes, a new one of the kind comes, its height and the walk goal's height follow the model.</summary>
// orig: PolymorphMonsterModel_ (monster.c); as the original behaves; tests: WW.FunctionTests Logic1AdaptersB2
public sealed class MonsterPolymorph(CreatureTable table, IPolymorphSeams seams)
{
    // the model kinds whose height is a fixed 1580.0 (the original's constant 0x44C58000)
    private const int FixedHeightA = 0x3A, FixedHeightB = 0x3B, FixedHeightC = 0x4B;
    private const float FixedHeight = 1580f;

    /// <summary>
    /// Creature <paramref name="mon"/> takes the model <paramref name="kind"/> (a member's own model comes from its sheet): the walk goal's height moves by the
    /// difference of the two models' offsets, and a member's costume, portrait and picture are made again.
    /// </summary>
    // orig: PolymorphMonsterModel_ (monster.c); as the original behaves
    // C: the models' offset (model +0x6A0) is the body's ModelLift; the sum and the difference are taken at the x87's 53 bits and stored as a float
    public void Change(int mon, int kind)
    {
        var oldOffset = X87.Chop(seams.ObjectOf(mon)!.ModelLift);
        var member = mon < CreatureTable.PartySlots;
        if (member)
        {
            kind = seams.MemberModel(mon);
        }
        seams.RemoveModel(mon);
        seams.ReplaceModel(mon, kind);
        var c = table[mon];
        var body = seams.ObjectOf(mon)!;
        c.Height = seams.ModelHeight(body);
        if (kind is FixedHeightA or FixedHeightB or FixedHeightC)
        {
            c.Height = FixedHeight;
        }
        seams.AddToObjectList(body, c.Position);
        body.SetCollisionBase(c.Position);
        c.WalkGoal = c.WalkGoal with { Y = (float)((double)c.WalkGoal.Y + body.ModelLift - oldOffset) };
        if (member)
        {
            seams.Dress(mon);
            seams.ReadPortrait(mon);
            seams.SnapPicture(mon);
            seams.UpdateCardCycle();
        }
        seams.SetGraphObject(mon);
    }
}
