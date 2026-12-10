using WW.Core.Characters;

namespace WW.Core.Screens;

/// <summary>
/// A guild's role screen: the roles the guild offers the member who entered, five to a page (each with its state: <see cref="Training.Roles"/>);
/// a click on one takes it (<see cref="Training.NewRole"/>: its price, the guildmaster's answer), and the roles are weighed again; DONE back to the guild's
/// menu. The member stays steered.
/// </summary>
// orig: Deep6PAWNGUILDRole_, SetPAWNGUILDRoleButtons_, PAWNGUILDRoleReq_ (townpawn.c)
// orig: Deep6DOJOGUILDRole_, DOJOGUILDRoleReq_ (towndojo.c); the other guilds' loops are the pawn's code but the req
// orig: Deep6MAGEGUILDRole_, MAGEGUILDRoleReq_, SetMAGEGUILDRoleButtons_ (townmage.c)
// orig: Deep6TEMPLEGUILDRole_, TEMPLEGUILDRoleReq_, SetTEMPLEGUILDRoleButtons_ (towntmpl.c)
// orig: Deep6SMITGUILDRole_, SMITGUILDRoleReq_, SetSMITGUILDRoleButtons_ (townsmit.c); RoleNumPages_ and
// PressARROWButt_ inlined there, the same steps
// orig: NewROLEREQ_, RoleNumPages_ (townsmit.c); A.5
// tests: GuildScreensTests
public sealed class GuildRolesScreen : IListScreen
{
    /// <summary>The screen's operations: the role ball (it only glows), DONE.</summary>
    public const int RoleBall = 57, Done = 1;

    private readonly BuildingScreen _screen;
    private readonly int _guild;
    private readonly IReadOnlyList<string> _texts;

    /// <summary>The role screen <paramref name="screen"/> of guild <paramref name="guild"/>, its four balls' texts, over the guild's rules.</summary>
    // orig: Deep6PAWNGUILDRole_ (townpawn.c); its prologue: InitShopOp_, gShopOpGlow[0] = 1, PAWNGUILDRoleAscension_(gConPC), page 0
    public GuildRolesScreen(BuildingScreen screen, int guild, IReadOnlyList<string> texts, Training training, TownBuilding building)
    {
        (_screen, _guild, _texts, Training) = (screen, guild, texts, training);
        Refresh(building);
    }

    /// <summary>The guild's rules, with the roles as last weighed (<c>roleok</c>).</summary>
    public Training Training { get; }

    /// <inheritdoc/>
    public BuildingScreen Screen => _screen;

    /// <inheritdoc/>
    public bool KeepsMember => true;

    /// <inheritdoc/>
    // orig: SetPAWNGUILDRoleButtons_ (townpawn.c: ball 0 the role ascension; 4 the review; 5 the pool; 6 DONE)
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
        [new(0, RoleBall, _texts[0]), new(4, TownBuilding.Review, _texts[1]), new(5, TownBuilding.Pool, _texts[2]), new(6, Done, _texts[3])];

    /// <inheritdoc/>
    // orig: Deep6PAWNGUILDRole_ (townpawn.c); its ball click: DONE waits its press (gJumpModule 1), the role ball does nothing
    public bool Click(TownBuilding building, int operation) => operation == Done;

    /// <inheritdoc/>
    public void Act(TownBuilding building, int operation)
    {
        if (operation == Done)
        {
            building.CloseScreen();
        }
    }

    /// <summary>The roles offered (<c>roleok</c> above 0), in order.</summary>
    public IEnumerable<int> Offered() => Enumerable.Range(0, Training.Roles.Length).Where(r => Training.Roles[r] > 0);

    /// <inheritdoc/>
    // orig: NewROLEREQ_ (townsmit.c); the roles offered, page p after 5p of them, five at most
    public IReadOnlyList<int> Shown(int page) => [.. Offered().Skip(page * PerPage).Take(PerPage)];

    /// <inheritdoc/>
    // orig: RoleNumPages_ (townsmit.c: the roles offered less one by five, the C division)
    public int LastPage() => (Offered().Count() - 1) / PerPage;

    /// <inheritdoc/>
    // orig: Deep6PAWNGUILDRole_ (townpawn.c); the item's click: PAWNGUILDNewRole_(gConPC, role), then PAWNGUILDRoleAscension_ and the screen
    // again at the same page (no page step)
    public bool ClickItem(TownBuilding building, int entry)
    {
        // PressROLEREQButt_ when the new role was taken: sfxHandle[23] (its 200 ms press: TownBuilding.Pressing)
        var taken = Training.NewRole(building.Party.Steered, entry);
        _weighAgain |= taken;
        building.ItemPressed(taken);
        Refresh(building);
        return false;
    }

    /// <inheritdoc/>
    // orig: Deep6SMITGUILDRole_ (townsmit.c) and the other guilds' (the pawn's, dojo's, mage's, temple's); the top of its loop: after GMUpdate_,
    // when a role was taken ([esp+0x108], set by the item's click when ...NewRole_ took it), ...RoleAscension_ again (the guildmaster's script has marked
    // the role by then) and the list made again, the flag cleared
    public void AfterTalk(TownBuilding building)
    {
        if (_weighAgain)
        {
            _weighAgain = false;
            Refresh(building);
        }
    }

    // a role was taken this turn: weigh the roles again after the next guildmaster frame
    private bool _weighAgain;

    /// <inheritdoc/>
    // orig: PAWNGUILDRoleAscension_ (townpawn.c), DOJOGUILDRoleAscension_ (towndojo.c); C#: Training.OfferRoles
    public void Refresh(TownBuilding building) => Training.OfferRoles(building.Party.Steered, _guild);

    private const int PerPage = 5;
}

/// <summary>
/// A guild's training screen: what the guild offers the member who entered at its rank (abilities, skills, traits), five to a page; a click on
/// one trains it (<see cref="Training.Train"/>: once per guild and level, its price, the guildmaster's answer), and the offers are made again; DONE back to
/// the guild's menu. The member stays steered.
/// </summary>
// orig: Deep6PAWNGUILDTrain_, SetPAWNGUILDTrainButtons_, PAWNGUILDTrainReq_ (townpawn.c)
// orig: Deep6DOJOGUILDTrain_, DOJOGUILDTrainReq_ (towndojo.c); the other guilds' loops are the pawn's code but the guild number
// orig: Deep6MAGEGUILDTrain_, MAGEGUILDTrainReq_, SetMAGEGUILDTrainButtons_ (townmage.c)
// orig: Deep6TEMPLEGUILDTrain_, TEMPLEGUILDTrainReq_, SetTEMPLEGUILDTrainButtons_ (towntmpl.c)
// orig: Deep6SMITGUILDTrain_, SMITGUILDTrainReq_, SetSMITGUILDTrainButtons_ (townsmit.c); PressARROWButt_ inlined
// orig: NewTRAINREQ_ (townsmit.c); A.5
// tests: GuildScreensTests
public sealed class GuildTrainingScreen : IListScreen
{
    /// <summary>The screen's operations: the training ball (it only glows), DONE.</summary>
    public const int TrainBall = 58, Done = 1;

    private readonly BuildingScreen _screen;
    private readonly int _guild;
    private readonly IReadOnlyList<string> _texts;

    /// <summary>The training screen <paramref name="screen"/> of guild <paramref name="guild"/>, its four balls' texts, over the guild's rules.</summary>
    // orig: Deep6PAWNGUILDTrain_ (townpawn.c); its prologue: InitShopOp_, gShopOpGlow[1] = 1, PAWNGUILDTrainReq_(1, 0) (GetTrainFlags_ inside)
    public GuildTrainingScreen(BuildingScreen screen, int guild, IReadOnlyList<string> texts, Training training, TownBuilding building)
    {
        (_screen, _guild, _texts, Training) = (screen, guild, texts, training);
        Refresh(building);
    }

    /// <summary>The guild's rules, with the offers as last made (<c>trainType</c>).</summary>
    public Training Training { get; }

    /// <summary>The guild's number: its bit in the trainings' word.</summary>
    public int Guild => _guild;

    /// <inheritdoc/>
    public BuildingScreen Screen => _screen;

    /// <inheritdoc/>
    public bool KeepsMember => true;

    /// <inheritdoc/>
    // orig: SetPAWNGUILDTrainButtons_ (townpawn.c: ball 1 the training; 4 the review; 5 the pool; 6 DONE)
    public IReadOnlyList<BuildingBall> Balls(TownBuilding building) =>
        [new(1, TrainBall, _texts[0]), new(4, TownBuilding.Review, _texts[1]), new(5, TownBuilding.Pool, _texts[2]), new(6, Done, _texts[3])];

    /// <inheritdoc/>
    // orig: Deep6PAWNGUILDTrain_ (townpawn.c); its ball click: DONE waits its press, the training ball does nothing
    public bool Click(TownBuilding building, int operation) => operation == Done;

    /// <inheritdoc/>
    public void Act(TownBuilding building, int operation)
    {
        if (operation == Done)
        {
            building.CloseScreen();
        }
    }

    /// <inheritdoc/>
    // orig: NewTRAINREQ_ (townsmit.c); offers 5p to 5p + 4, while below trainTypeN
    public IReadOnlyList<int> Shown(int page) => [.. Enumerable.Range(0, Training.Offers.Count).Skip(page * PerPage).Take(PerPage)];

    /// <inheritdoc/>
    // orig: Deep6PAWNGUILDTrain_ (townpawn.c); the arrows' pages (trainTypeN - 1) / 5, idiv
    public int LastPage() => (Training.Offers.Count - 1) / PerPage;

    /// <inheritdoc/>
    // orig: Deep6PAWNGUILDTrain_ (townpawn.c); the item's click: GUILDTrain_(gConPC, entry, guild), then the screen again at the same page
    public bool ClickItem(TownBuilding building, int entry)
    {
        // PressROLEREQButt_ when the training was bought: sfxHandle[23] (its 200 ms press: TownBuilding.Pressing)
        building.ItemPressed(Training.Train(building.Party.Steered, entry, _guild));
        Refresh(building);
        return false;
    }

    /// <inheritdoc/>
    // orig: GetTrainFlags_ (towntmpl.c) in PAWNGUILDTrainReq_; C#: Training.Offer
    public void Refresh(TownBuilding building) => Training.Offer(building.Party.Steered, _guild);

    private const int PerPage = 5;
}
