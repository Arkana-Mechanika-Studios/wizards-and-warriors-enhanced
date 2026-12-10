using WW.Core.Fight;

namespace WW.Core.Characters;

/// <summary>
/// A member's body model and portrait by its form (pc +0x2762, <see cref="PartyMember.WisdomTest"/>): 0 its own, 1 a beast by its sex, 2 the shade, 3 the ship's
/// model; the portrait of the form 1 is the beast's, a member with the head item's bit 2 shows portrait 55.
/// </summary>
// orig: MyPCModel_, MyPCPortrait_ (monster.c)
public static class MemberForms
{
    private const int Beast = 1, Shade = 2, Ship = 3;
    private const short RobelessPicture = 12, FirstRobe = 40, LastRobe = 43;
    private const int BeastModel = 58, ShadeModel = 38, ShipModel = 119;
    private const short BeastPortrait = 49, MarkedPortrait = 55;
    private const byte PortraitMark = 2;

    /// <summary>The model kind of a member's body: the record's model picture (+0x130) in its own form.</summary>
    // orig: MyPCModel_ (monster.c); as the original behaves: the form word's switch, a she-beast one past the beast
    public static int Model(short form, short sex, short picture) => form switch
    {
        Beast => BeastModel + (sex != 0 ? 1 : 0),
        Shade => ShadeModel,
        Ship => ShipModel,
        _ => picture,
    };

    /// <summary>The model kind of a member's body (<see cref="Model(short, short, short)"/> of its record).</summary>
    public static int Model(PartyMember member) => Model(member.WisdomTest, member.Sex, member.ModelPicture);

    /// <summary>The model kind the sheet's model loader reads for a member: <see cref="Model(short, short, short)"/>, but the form 3 (the ship's) is the record's own picture.</summary>
    // orig: PCMMyPCModel_ (pcmodel.c); as the original behaves: its switch has cases 0, 1 and 2 only
    public static int SheetModel(PartyMember member) => member.WisdomTest == Ship ? member.ModelPicture : Model(member);

    /// <summary>The sheet's model kind under the game's rules: Fixed (1.1.24) gives the ship's form its ship (<see cref="Model(PartyMember)"/>), Classic <see cref="SheetModel(PartyMember)"/>.</summary>
    public static int SheetModel(PartyMember member, RuleSets.GameRules rules) => rules.IsOn(RuleSets.RuleSwitches.SheetShipForm) ? Model(member) : SheetModel(member);

    /// <summary>The portrait the panels show: 55 with the head item's bit 2 (+0x1FD4), the beast's by sex in form 1, else the one chosen (+0x132).</summary>
    // orig: MyPCPortrait_ (monster.c)
    public static short Portrait(PartyMember member) => (member.HeadItemFlags & PortraitMark) != 0 ? MarkedPortrait
        : member.WisdomTest == Beast ? (short)(BeastPortrait + (member.Sex != 0 ? 1 : 0)) : member.PortraitChoice;

    /// <summary>
    /// Whether a member wears robes, so that a character body (a model kind below 17) is read as its robe variant: a model picture (+0x130) other than 12
    /// and an item in the dress slot (+0x176C, <see cref="Items.Equipment.DressSlot"/>) whose kind's costume (+0x112) is 40 to 43.
    /// </summary>
    // orig: PCInRobes_ (pcmodel.c); tests: WW.FunctionTests Faith1Adapters
    // C: the item number is a signed word; a negative one or one past the kinds reads outside the item table in the original, here it is no robe
    public static bool InRobes(short picture, short dress, IReadOnlyList<ItemKind> kinds) =>
        picture != RobelessPicture && dress > 0 && dress < kinds.Count && kinds[dress].Costume is >= FirstRobe and <= LastRobe;

    /// <summary>Whether a member wears robes (<see cref="InRobes(short, short, IReadOnlyList{ItemKind})"/> of its record).</summary>
    public static bool InRobes(PartyMember member, IReadOnlyList<ItemKind> kinds) =>
        InRobes(member.ModelPicture, member.Items[Items.Equipment.DressSlot].Id, kinds);
}
