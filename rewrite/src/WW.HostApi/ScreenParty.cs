namespace WW.HostApi;

/// <summary>
/// One member's party panel on a town screen: what the original's panel shows of the member's record while the party is in a town (no creature
/// stands for it there). Read only: the drawing reads it, no rule does.
/// </summary>
/// <param name="nameStart">Where its name starts in <see cref="ScreenParty.Names"/>.</param>
/// <param name="nameLength">The name's length in characters.</param>
/// <param name="portrait">Its portrait's number (<c>portrait/PCHEADnn</c>).</param>
/// <param name="deadPortrait">Its dead portrait's number (<c>portrait/PCDEADnn</c>) when it is dead, else -1.</param>
/// <param name="hitPoints">Its hit points.</param>
/// <param name="mostHitPoints">Its largest hit points.</param>
/// <param name="secondBar">The second bar now.</param>
/// <param name="mostSecondBar">The second bar's most.</param>
/// <param name="role">Its role's icon number.</param>
/// <param name="armour">Its armour class.</param>
/// <param name="jewel">Its group's jewel number.</param>
/// <param name="lifeIcon">Its life's status icon number (1 to 5), 0 for none.</param>
/// <param name="levelUp">It may go up a level (1) or not (0).</param>
/// <param name="steered">It is the member the player steers (1) or not (0).</param>
// new: what PCPartyBox_ and PCBox_ (d6pc.c) draw of a town's member, LPCStatusUpdate_'s boxes, handed to a host
public readonly struct ScreenMember(int nameStart, int nameLength, int portrait, int deadPortrait, int hitPoints, int mostHitPoints, int secondBar,
    int mostSecondBar, int role, int armour, int jewel, int lifeIcon, bool levelUp, bool steered)
{
    /// <summary>Where its name starts in the party's names.</summary>
    public int NameStart { get; } = nameStart;

    /// <summary>The name's length in characters.</summary>
    public int NameLength { get; } = nameLength;

    /// <summary>Its portrait's number.</summary>
    public int Portrait { get; } = portrait;

    /// <summary>Its dead portrait's number when it is dead, else -1.</summary>
    public int DeadPortrait { get; } = deadPortrait;

    /// <summary>Its hit points.</summary>
    public int HitPoints { get; } = hitPoints;

    /// <summary>Its largest hit points.</summary>
    public int MostHitPoints { get; } = mostHitPoints;

    /// <summary>The second bar now (in a town the original draws it full).</summary>
    public int SecondBar { get; } = secondBar;

    /// <summary>The second bar's most.</summary>
    public int MostSecondBar { get; } = mostSecondBar;

    /// <summary>Its role's icon number.</summary>
    public int Role { get; } = role;

    /// <summary>Its armour class.</summary>
    public int Armour { get; } = armour;

    /// <summary>Its group's jewel number.</summary>
    public int Jewel { get; } = jewel;

    /// <summary>Its life's status icon number (1 to 5), 0 for none.</summary>
    public int LifeIcon { get; } = lifeIcon;

    /// <summary>It may go up a level (1) or not (0).</summary>
    public byte LevelUp { get; } = levelUp ? (byte)1 : (byte)0;

    /// <summary>It is the member the player steers (1) or not (0).</summary>
    public byte Steered { get; } = steered ? (byte)1 : (byte)0;
}

/// <summary>
/// The party a town screen shows at the right, in its places, and their names; empty on a frame of the world (its panels are the world's).
/// The arrays are owned by the runner and valid until the next <c>Advance</c>.
/// </summary>
/// <param name="members">First of <paramref name="count"/> members.</param>
/// <param name="count">Number of members.</param>
/// <param name="names">First of <paramref name="namesLength"/> characters: the members' names.</param>
/// <param name="namesLength">Number of characters.</param>
// new: replaces LPCStatusUpdate_'s drawing of the town's party boxes (d6pc.c)
public readonly unsafe struct ScreenParty(ScreenMember* members, int count, char* names, int namesLength)
{
    /// <summary>First member.</summary>
    public ScreenMember* Members { get; } = members;

    /// <summary>Number of members.</summary>
    public int Count { get; } = count;

    /// <summary>The members' names, one after the other.</summary>
    public char* Names { get; } = names;

    /// <summary>Number of characters.</summary>
    public int NamesLength { get; } = namesLength;

    /// <summary>The frame carries a town's party (it may have no member yet); false on a frame of the world.</summary>
    public bool Given => Members != null;

    /// <summary>The members as a span (valid until the next frame is produced).</summary>
    public ReadOnlySpan<ScreenMember> MemberSpan => Members == null ? default : new ReadOnlySpan<ScreenMember>(Members, Count);

    /// <summary>A member's name (valid until the next frame is produced).</summary>
    public ReadOnlySpan<char> NameOf(in ScreenMember member) =>
        Names == null || member.NameLength == 0 ? default : new ReadOnlySpan<char>(Names + member.NameStart, member.NameLength);
}
