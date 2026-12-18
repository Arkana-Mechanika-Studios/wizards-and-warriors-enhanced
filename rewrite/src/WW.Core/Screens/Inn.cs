using WW.Core.Sound;
using WW.Core.Characters;
using WW.Core.Items;

namespace WW.Core.Screens;

/// <summary>The named commands of the inn.</summary>
// new: Deep6TownInn_'s field groups (pccreate.c) as commands; the argument is the field's value
public enum InnCommand
{
    /// <summary>Nothing under the cursor.</summary>
    None = 0,
    /// <summary>A party member's name bar (registered; the inn does nothing with it).</summary>
    DragMember = 1,
    /// <summary>A party member's portrait (the argument its place): a click steers it, a right click opens its sheet.</summary>
    Member = 2,
    /// <summary>A ball (the argument its <see cref="InnBall"/> number).</summary>
    Ball = 3,
    /// <summary>A roster picture (the argument the record's slot): a click takes the member into the party.</summary>
    Roster = 4,
    /// <summary>The step buttons (0 previous, 1 next).</summary>
    StepMember = 5,
}

/// <summary>The inn's balls, by their number; the value each acts by is <see cref="Inn.Operation"/>.</summary>
// orig: SetTINNButtons_ (pccreate.c); the ball indexes of SetSHOPOPField_
public enum InnBall
{
    /// <summary>Create a character (op 39), while the roster has room and the town is the village.</summary>
    Create = 0,
    /// <summary>Take the steered member out of the party (op 72).</summary>
    Remove = 1,
    /// <summary>The steered member's sheet (op 37).</summary>
    Review = 2,
    /// <summary>All the party's gold to the steered member (op 68).</summary>
    Pool = 3,
    /// <summary>Leave the inn (op 20).</summary>
    Exit = 4,
    /// <summary>Revert the game to the start of the last adventure (op 40), when the archive is there.</summary>
    Revert = 6,
}

/// <summary>Where the inn's elements are: a replacement layout implements it; the original's is <see cref="ClassicInnLayout"/>.</summary>
// new: the door between the inn's rules and their places
public interface IInnLayout
{
    /// <summary>The fields: the party's name bars and portraits, the balls offered, the roster's pictures (slot, in order), the step buttons.</summary>
    ScreenLayout Build(int partyCount, IReadOnlyList<InnBall> balls, IReadOnlyList<int> roster);
}

/// <summary>What the inn opens that is another screen or the game's: each ends by calling back.</summary>
// new: the seams of the inn, by the original callee each stands for
public interface IInnSeams
{
    /// <summary>Party creation for a roster slot; <paramref name="done"/> when it ends (the roster's file has the record if one was made).</summary>
    // orig: CreateChar_ (pccreate.c): C# (PartyCreation)
    void Create(int slot, Action done);

    /// <summary>The steered member's sheet, opened from the inn (where a member can be deleted); <paramref name="done"/> when it closes.</summary>
    // orig: InnPCReview_ (pccreate.c), PCStatusSwitchBox_ (pcstatus.c)
    void Review(int slot, Action done);

    /// <summary>A warning (one button) or a yes/no question; <paramref name="answered"/> with 1 yes (or the warning's button), 0 no.</summary>
    // orig: D6Warn_, YNReq_ (msgreq.c): C# (ButtonRequest)
    void Ask(string text, bool question, Action<int> answered);

    /// <summary>The game reverted to the start of the last adventure: the archive restored, the snapshots deleted.</summary>
    // orig: RestoreArchive_ (segwrite.c)
    void Revert();
}

/// <summary>The inn's texts (the string table's <c>pccrstr</c>).</summary>
/// <param name="PartyAway">"Your Party Is On An Adventure~..." (77).</param>
/// <param name="RevertWarning">"This Option Reverts~The Game To The~Start Of The Last Adventure" (78).</param>
/// <param name="RevertQuestion">"Do You Wish To~Revert The Game?" (79).</param>
/// <param name="AtTheMorgue">"You May Not Leave The Inn~With Characters At The Morgue" (87).</param>
// orig: _pccrstr (pccreate.c): string 2700 + n
public sealed record InnTexts(string PartyAway, string RevertWarning, string RevertQuestion, string AtTheMorgue)
{
    /// <summary>The texts from the string table, by id.</summary>
    public static InnTexts From(Func<int, string> text) =>
        new(text(CreationTexts.First + 77), text(CreationTexts.First + 78), text(CreationTexts.First + 79), text(CreationTexts.First + 87));
}

/// <summary>
/// The town's inn: the roster's members as pictures, the party being made on the right, the balls on the left (create, remove, review, pool the
/// gold, exit, revert). A roster member who is at the inn and in this town joins the party with a click (at most six); the remove ball writes the steered
/// member back to its slot. A ball acts 200 ms after its press. Leaving takes the party to the town's hub; a member at the morgue, or a party out on an
/// adventure, keeps it in.
/// </summary>
// orig: Deep6TownInn_ (pccreate.c); as the original behaves (the lead's reading); TInnReq_, SetTINNButtons_,
// orig: D6Roster_ (pccreate.c), PoolPCGold_ (townsmit.c); the roster's statuses: RosterStatus; C# (Inventory.PoolGold); the drawing,
// the info line's texts, the sounds and the portraits' snapshots (PCMSnapshot_) are the host's
// tests: InnTests, CreationReplayTests (the replay: screen trace hook 20)
public sealed class Inn
{
    /// <summary>How long a ball shows pressed before it acts (ms).</summary>
    public const int PressMs = 200;

    /// <summary>A roster value: at the inn; in the party being made; out on an adventure.</summary>
    public const int AtTheInn = 0, OutOnAdventure = 1, InTheParty = 2;

    private const int Create = 39, Remove = 72, Review = 37, Pool = 68, Exit = 20, Revert = 40, Leave = 1, None = -1;
    private readonly IRoster _roster;
    private readonly IInnLayout _layout;
    private readonly IInnSeams _seams;
    private readonly InnTexts _texts;
    private readonly Inventory _inventory;
    private readonly int _town, _player, _room;
    private readonly SoundCues? _sounds;

    /// <summary>The inn of town <paramref name="town"/> over the roster, for the party of this machine's player <paramref name="player"/>.</summary>
    /// <param name="roster">The roster's file.</param>
    /// <param name="party">The town's party (empty when a game begins).</param>
    /// <param name="layout">Where the elements are.</param>
    /// <param name="seams">The screens the inn opens.</param>
    /// <param name="texts">The warnings' texts.</param>
    /// <param name="inventory">The pack's rules (the gold pooled).</param>
    /// <param name="town">The town (0 the village: only there are characters made).</param>
    /// <param name="player">This machine's player (<c>gLocalPlayer</c>): written in a record that joins.</param>
    /// <param name="revertOffered">The revert ball is offered (<c>gInnRecallFlag</c>: the game folder has the archive).</param>
    /// <param name="sounds">Where the interface sounds go; none for an inn without sound.</param>
    /// <param name="multiPlayer">A network game (<c>gMultiPlayer</c>): the party has room for one member, the player's one character.</param>
    // orig: Deep6TownInn_ (pccreate.c); its set-up before the loop: gCreateFlag 1 but with a full roster or outside the village
    public Inn(IRoster roster, TownParty party, IInnLayout layout, IInnSeams seams, InnTexts texts, Inventory inventory, int town, int player, bool revertOffered,
        SoundCues? sounds = null, bool multiPlayer = false)
    {
        // orig: Deep6TownInn_ (pccreate.c); the room test of a roster click: 1 when gMultiPlayer, else 6
        _room = multiPlayer ? 1 : TownParty.Size;
        _sounds = sounds;
        _roster = roster;
        Party = party;
        _layout = layout;
        _seams = seams;
        _texts = texts;
        _inventory = inventory;
        _town = town;
        _player = player;
        RevertOffered = revertOffered;
        CreateOffered = RosterRules.Listed(roster).Count != RosterRules.Slots && town == 0;
    }

    /// <summary>The town's party.</summary>
    public TownParty Party { get; }

    /// <summary>The create ball is offered (<c>gCreateFlag</c>).</summary>
    public bool CreateOffered { get; }

    /// <summary>The revert ball is offered (<c>gInnRecallFlag</c>).</summary>
    public bool RevertOffered { get; }

    /// <summary>The operation a ball's press runs when it acts (<c>gJumpModule</c>), -1 none; and its time left (<c>gJumpTime</c>).</summary>
    public int Pending { get; private set; } = None;

    /// <summary>The pending operation's time left (ms).</summary>
    public int PendingLeft { get; private set; }

    /// <summary>The inn is left for the town's hub (<c>gGameState</c> 2).</summary>
    public bool Left { get; private set; }

    /// <summary>Another screen is open over the inn (creation, the sheet, a question): the inn's turns wait for it.</summary>
    public bool Busy { get; private set; }

    /// <summary>The layout as last built.</summary>
    public ScreenLayout Layout { get; private set; } = ScreenLayout.Empty;

    /// <summary>The roster's statuses as the last layout's drawing found them (<c>pcSelect</c>, <c>pcStatus</c>, <c>gPartyOut</c>).</summary>
    public RosterStatus Status { get; private set; } = RosterStatus.Empty;

    /// <summary>Called once a turn where the original's screen trace writes the inn's line; null in a game.</summary>
    // new: an observer, no work of the original's
    public Action? InputRead { get; set; }

    /// <summary>The balls offered now, in the original's order.</summary>
    // orig: SetTINNButtons_ (pccreate.c); as the original behaves: the exit ball always
    public IReadOnlyList<InnBall> Balls()
    {
        var balls = new List<InnBall>();
        if (CreateOffered)
        {
            balls.Add(InnBall.Create);
        }
        if (Party.Count > 0)
        {
            balls.Add(InnBall.Remove);
            balls.Add(InnBall.Review);
            balls.Add(InnBall.Pool);
        }
        balls.Add(InnBall.Exit);
        if (RevertOffered)
        {
            balls.Add(InnBall.Revert);
        }
        return balls;
    }

    /// <summary>The operation a ball runs.</summary>
    public static int Operation(InnBall ball) => ball switch
    {
        InnBall.Create => Create, InnBall.Remove => Remove, InnBall.Review => Review, InnBall.Pool => Pool, InnBall.Exit => Exit, _ => Revert,
    };

    /// <summary>One turn: the screen built and the pointer read; a pending ball counts down and acts; else the click's group.</summary>
    public void Turn(ScreenPointer pointer, int elapsedMs)
    {
        if (Busy || Left)
        {
            return;
        }
        Status = RosterStatus.Of(_roster, _town);
        Layout = _layout.Build(Party.Count, Balls(), RosterRules.Listed(_roster));
        var field = Layout.Field(Layout.FieldAt(pointer.X, pointer.Y));
        InputRead?.Invoke();
        if (Pending != None)
        {
            if (PendingLeft > elapsedMs)
            {
                PendingLeft -= elapsedMs;
                return;
            }
            var operation = Pending;
            Pending = None;
            PendingLeft = 0;
            Act(operation);
            return;
        }
        if (field is null)
        {
            return;
        }
        switch ((InnCommand)field.Command)
        {
            case InnCommand.Roster when pointer.Clicked:
                Join(field.Argument);
                break;
            case InnCommand.Member when pointer.Clicked && Party.Count > 0:
                // orig: Deep6TownInn_ (pccreate.c); sfxHandle[43] on a portrait's click
                _sounds?.Play(InterfaceSounds.SelectMember);
                Party.Steered = Party.Member(field.Argument);
                break;
            case InnCommand.Member when pointer.RightClicked && Party.Count > 0:
                // orig: Deep6TownInn_ (pccreate.c); sfxHandle[43] when the portrait right-clicked is another member
                if (Party.Member(field.Argument) != Party.Steered)
                {
                    _sounds?.Play(InterfaceSounds.SelectMember);
                }
                Party.Steered = Party.Member(field.Argument);
                Open(done => _seams.Review(Party.Steered, done));
                break;
            case InnCommand.StepMember when pointer.Clicked && Party.Count > 0:
                // orig: Deep6TownInn_ (pccreate.c); sfxHandle[42] on a step button's click, then sfxHandle[43] when the step lands on another member
                _sounds?.Play(InterfaceSounds.NextMember);
                var stepped = Party.Step(Party.Steered, field.Argument == 1);
                if (stepped != Party.Steered)
                {
                    _sounds?.Play(InterfaceSounds.SelectMember);
                }
                Party.Steered = stepped;
                break;
            case InnCommand.Ball when pointer.Clicked:
                // orig: Deep6TownInn_ (pccreate.c); sfxHandle[23] when a ball is pressed
                _sounds?.Play(InterfaceSounds.Click);
                Press((InnBall)field.Argument);
                break;
        }
    }

    // a ball pressed: create, remove and exit wait 200 ms; the others act at once
    // orig: Deep6TownInn_ (pccreate.c); as the original behaves
    private void Press(InnBall ball)
    {
        switch (Operation(ball))
        {
            case Create when CreateOffered:
                Wait(Create);
                break;
            case Remove when Party.Count > 0:
                Wait(Remove);
                break;
            case Revert when RevertOffered:
                Open(done => _seams.Ask(_texts.RevertWarning, false, _ => _seams.Ask(_texts.RevertQuestion, true, yes =>
                {
                    if (yes == 1)
                    {
                        Wait(Revert);
                    }
                    done();
                })));
                break;
            case Review:
                Open(done => _seams.Review(Party.Steered, done));
                break;
            case Pool when Party.Count > 0:
                _inventory.PoolGold(Party.Records[Party.Steered]!, Inventory.None, Party.Members);
                break;
            case Exit:
                LeaveOrWarn();
                break;
        }
    }

    // the exit ball: refused while the party is out on an adventure or a member is not alive
    // orig: Deep6TownInn_ (pccreate.c);: gPartyOut with a party gives pccrstr[77], a member's life word not 0 gives [87]
    private void LeaveOrWarn()
    {
        if (Status.PartyOut && Party.Count > 0)
        {
            Open(done => _seams.Ask(_texts.PartyAway, false, _ => done()));
            return;
        }
        if (Party.Members.Any(m => m.Petrified != 0))
        {
            Open(done => _seams.Ask(_texts.AtTheMorgue, false, _ => done()));
            return;
        }
        Wait(Leave);
    }

    private void Wait(int operation)
    {
        Pending = operation;
        PendingLeft = PressMs;
    }

    private void Open(Action<Action> screen)
    {
        Busy = true;
        screen(() => Busy = false);
    }

    // a pending operation acts
    // orig: Deep6TownInn_ (pccreate.c); as the original behaves
    private void Act(int operation)
    {
        switch (operation)
        {
            case Create:
                var slot = RosterRules.FreeSlot(_roster);
                if (slot >= 0)
                {
                    Open(done => _seams.Create(slot, done));
                }
                break;
            case Remove:
                TakeOut();
                break;
            case Revert:
                RevertGame();
                break;
            case Leave:
                Left = true;
                break;
        }
    }

    // a roster member joins: at the inn and in this town, and the party has room (six members; one in a network game: each player plays one character)
    // orig: Deep6TownInn_ (pccreate.c); as the original behaves: rosterVal 2, the header written, the record read, its group byte 0 and
    // its player this machine's
    private void Join(int rosterSlot)
    {
        if (!Status.Selectable[rosterSlot])
        {
            return;
        }
        if (Party.Count >= _room)
        {
            // orig: Deep6TownInn_ (pccreate.c); sfxHandle[22] when a member that can join finds the party full
            _sounds?.Play(InterfaceSounds.Refuse);
            return;
        }
        // orig: PressPCButt_ (pccreate.c); sfxHandle[23] when a member joins
        _sounds?.Play(InterfaceSounds.Click);
        _roster.Values[rosterSlot] = InTheParty;
        _roster.WriteHeader();
        var member = _roster.Read(rosterSlot);
        member.Group = 0;
        member.Player = _player;
        Party.Add(member);
    }

    // the steered member leaves: written back to its slot as at the inn
    // orig: Deep6TownInn_ (pccreate.c); as the original behaves
    // the steered member's place in the order (0 when it has none), SavePC_ with 0
    private void TakeOut()
    {
        var place = Party.Order.ToList().IndexOf(Party.Steered);
        var slot = Party.Order[place < 0 ? 0 : place];
        var member = Party.Records[slot]!;
        _roster.Write(member.RosterSlot, member, AtTheInn);
        Party.Remove(slot);
    }

    // the game reverted: the archive restored, every roster member back at the inn, the party emptied
    // orig: Deep6TownInn_ (pccreate.c); as the original behaves
    private void RevertGame()
    {
        _seams.Revert();
        Array.Clear(_roster.Values);
        _roster.WriteHeader();
        Party.Clear();
    }

    /// <summary>The party taken back to the roster: every member written to its slot at the inn, the party emptied.</summary>
    // orig: PartyToInn_ (pccreate.c); as the original behaves
    public static void PartyToInn(IRoster roster, TownParty party)
    {
        foreach (var member in party.Members)
        {
            roster.Write(member.RosterSlot, member, AtTheInn);
        }
        party.Clear();
    }
}

/// <summary>What the roster's drawing finds of each slot: whether its member can join, its status, and whether a party is out on an adventure.</summary>
/// <param name="Selectable">By slot: at the inn and in this town (<c>pcSelect</c>).</param>
/// <param name="Statuses">By slot: 0 ready, 1 dead, 2 stone, 3 in another town, 4 at the temple's morgue, 5 out on an adventure (<c>pcStatus</c>).</param>
/// <param name="PartyOut">A member is out on an adventure (<c>gPartyOut</c>).</param>
// orig: D6Roster_ (pccreate.c); as the original behaves
public sealed record RosterStatus(bool[] Selectable, int[] Statuses, bool PartyOut)
{
    /// <summary>No roster.</summary>
    public static RosterStatus Empty { get; } = new(new bool[RosterRules.Slots], new int[RosterRules.Slots], false);

    /// <summary>The statuses of the roster's members, in town <paramref name="town"/>.</summary>
    // C: the order of overwrites: 0 alive, 2 stone (life word 1), 1 otherwise; 4 when not out and not alive; 3 in another town; 5 when not at the inn, but 4
    public static RosterStatus Of(IRoster roster, int town)
    {
        var selectable = new bool[RosterRules.Slots];
        var statuses = new int[RosterRules.Slots];
        var partyOut = false;
        foreach (var slot in RosterRules.Listed(roster))
        {
            var value = roster.Values[slot];
            partyOut |= value == Inn.OutOnAdventure;
            var member = roster.Read(slot);
            var life = member.Petrified;
            var status = life == 0 ? 0 : life == 1 ? 2 : 1;
            if (value != Inn.OutOnAdventure && life != 0)
            {
                status = 4;
            }
            if (member.HomeTown != town)
            {
                status = 3;
            }
            if (value != Inn.AtTheInn && status != 4)
            {
                status = 5;
            }
            statuses[slot] = status;
            selectable[slot] = value == Inn.AtTheInn && member.HomeTown == town;
        }
        return new RosterStatus(selectable, statuses, partyOut);
    }
}
