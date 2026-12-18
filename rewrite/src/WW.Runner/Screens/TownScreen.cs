using WW.Content.ExeTables;
using WW.Content.Screens;
using WW.Core.Screens;
using WW.Core.Sound;
using WW.Core.Text;
using WW.HostApi;
using WW.Runner.Assets;
using HostElement = WW.HostApi.ScreenElement;

namespace WW.Runner.Screens;

/// <summary>What the town's hub needs of the player's files, read once: the towns' maps, the EXE's tables, the texts and the buttons' picture sizes.</summary>
/// <param name="Map">The towns' mask movies.</param>
/// <param name="Tables">The mask values of the buildings and gates, and the view's first frame.</param>
/// <param name="Texts">The hub's texts.</param>
/// <param name="Pictures">The buttons' picture sizes.</param>
// orig: InitTown_, LoadTOWNButtons_ (townhub.c); LoadStrings_ (d6string.c): the files they open
public sealed record TownContent(ITownMap Map, TownMapTables Tables, TownHubTexts Texts, TownHubPictures Pictures)
{
    /// <summary>The first of the hub's files: a game folder without it has no town.</summary>
    public const string FirstFile = LeftArrow;

    private const string LeftArrow = "LEFTUP.BMP", RightArrow = "RIGHTUP.BMP", TownBall = "ICTOWN0U.BMP", SheetBall = "ICPCINVU.BMP", PoolBall = "ICPOOLU.BMP";

    /// <summary>Reads the hub's content; the mask movies (33 MB each) are read when a town is first shown.</summary>
    public static TownContent Load(IGameFiles files, ExeImage exe, StringTable strings) => new(
        new TownMap(town => files.Read(TownMap.Files[town])), TownTablesReader.Read(exe), TownHubTexts.From(strings),
        new TownHubPictures(Size(files, LeftArrow), Size(files, RightArrow), Size(files, TownBall), Size(files, SheetBall), Size(files, PoolBall),
            TownHubPictures.SharedOption, TownHubPictures.SharedStep, TownHubPictures.SharedSkull));

    private static ScreenSize Size(IGameFiles files, string name) => PictureSizeReader.Read(files.Read(name), name);
}

/// <summary>
/// The town's hub as the product runs it: the hub's rules over the original's layout, one turn a frame, and the frame's screen for a host to draw. The screens
/// and rules outside the hub are labelled stand-ins: the hub alone is ported.
/// </summary>
// orig: Deep6Town_ (townhub.c); new: its loop turned into one turn per frame exchange, the drawing left to the host
public sealed unsafe class TownScreen : ITownHubSeams
{
    private readonly WideTownHubLayout _layout;
    private readonly Func<string, bool>? _answer;
    private readonly ScreenFrameBuffer _frame = new(40, 1024);

    /// <summary>The hub of a town for a party.</summary>
    /// <param name="content">The hub's content.</param>
    /// <param name="town">The town.</param>
    /// <param name="view">The town's view, which keeps its frame between visits.</param>
    /// <param name="party">The party in town.</param>
    /// <param name="answer">The player's answer to a yes/no request, for a replay that has it recorded; null in a game (the request's screen is a stand-in: no).</param>
    /// <param name="sounds">Where the hub's interface sounds go; none for a replay.</param>
    /// <param name="multiPlayer">A network game's hub (<see cref="TownHub.MultiPlayer"/>).</param>
    public TownScreen(TownContent content, int town, TownView view, ITownParty party, Func<string, bool>? answer = null, SoundCues? sounds = null, bool multiPlayer = false)
    {
        _answer = answer;
        _layout = new WideTownHubLayout(new ClassicTownHubLayout(content.Pictures, content.Map, content.Tables), content.Tables);
        Hub = new TownHub(town, view, party, this, _layout, content.Texts, sounds) { MultiPlayer = multiPlayer };
    }

    /// <summary>The hub's rules and state.</summary>
    public TownHub Hub { get; }

    /// <summary>The stand-ins the visit reached, by name: what a click asked for that it does not have.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>One turn of the hub for a frame's input; the layout widens or narrows first when the host's window asks for other columns.</summary>
    public void Turn(in FrameInput input)
    {
        Widen(input.WideColumns);
        Hub.Turn(new ScreenPointer(input.MouseX, input.MouseY, (ScreenButtons)(byte)input.Pointer), (int)input.ElapsedMilliseconds);
    }

    /// <summary>
    /// The hub laid out on a screen <paramref name="columns"/> wider than 640 (the wide view, <see cref="WideTownHub"/>), 0 for the original's; the rules'
    /// state does not change.
    /// </summary>
    // new: no original counterpart; the original's screen has one size
    public void Widen(int columns)
    {
        columns = Math.Max(0, columns) & ~1;
        if (columns != _layout.Extra)
        {
            _layout.Extra = columns;
            _guideLayout = null;
            Hub.Relayout();
        }
    }

    /// <summary>The hub as a screen for the host: the layout's elements, then the texts (valid until the next call).</summary>
    public ScreenFrame Frame() => _frame.Frame(ScreenKind.TownHub, Hub.Town, Hub.View.Frame, Hub.Layout.Elements.Concat(_layout.Texts(Hub))) with { WideColumns = _layout.Extra };

    /// <summary>
    /// The hub under the guide's scene (the hub's rules do not turn): its fields without the view's arrows, the skull <paramref name="skullScroll"/> pixels up
    /// its track, and <paramref name="dialog"/> in place of the hub's texts (valid until the next call).
    /// </summary>
    // orig: Deep6GarethTown_ (townhub.c): LoadTOWNButtons_, DrawMain_, TownBuild_; the arrows are not shown (the original's capture, from the
    // scene's first frame to its end)
    public ScreenFrame GuideFrame(int skullScroll, IEnumerable<WW.Core.Screens.ScreenElement> dialog) => _frame.Frame(ScreenKind.TownHub, Hub.Town, Hub.View.Frame,
        GuideLayout().Elements.Where(e => e.Command != (int)TownCommand.Scroll)
            .Select(e => e.Command == (int)TownCommand.DialogSkull && skullScroll > 0 ? WideTownHub.Widen(e with { Area = ClassicInterface.Skull(0, skullScroll) }, _layout.Extra) : e)
            .Concat(dialog.Select(d => WideTownHub.Widen(d, _layout.Extra)))) with { WideColumns = _layout.Extra };

    /// <summary>The pointer is on the hub's skull (the guide's scene reads no other field).</summary>
    // orig: Deep6GarethTown_ (townhub.c);: a field in gSkullButtI's range gives ShopScrollDialog_
    public bool OnSkull(ScreenPointer pointer) => GuideLayout() is var layout && layout.Field(layout.FieldAt(pointer.X, pointer.Y)) is { Command: (int)TownCommand.DialogSkull };

    // the hub's fields as TownBuild_ registers them, made once for the scene
    private ScreenLayout GuideLayout() => _guideLayout ??= _layout.Build(Hub);

    private ScreenLayout? _guideLayout;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(-): without the town's records (the walk's party from a save): nothing opens.</remarks>
    public void MemberSheet(int member)
    {
        if (Records is null)
        {
            Asked.Add("member sheet");
            return;
        }
        Records.MemberSheet(member);
    }

    /// <summary>The town's records under the hub (<see cref="TownGame"/>), null for the walk's stand-in party.</summary>
    public ITownRecords? Records { get; init; }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(PoolPCGold_): without the town's records (the walk's party from a save): the gold stays where it is.</remarks>
    public void PoolGold(int member)
    {
        if (Records is null)
        {
            Asked.Add("pool gold");
            return;
        }
        Records.PoolGold(member);
    }

    /// <inheritdoc/>
    /// <remarks>The neighbour in the party's order, around the ends (<c>LPCSTATUSPrevButton_</c>, <c>LPCSTATUSNextButton_</c>).</remarks>
    public int StepMember(int member, bool next)
    {
        var party = Hub.Party;
        for (var place = 0; place < party.Count; place++)
        {
            if (party.Member(place) == member)
            {
                return party.Member((place + (next ? 1 : party.Count - 1)) % party.Count);
            }
        }
        return member;
    }

    /// <summary>Shows a yes/no request over the hub and gives its answer when it closes (a game's); null: the answer is <see cref="Confirm"/>'s.</summary>
    public Action<string, Action<bool>>? Requests { get; init; }

    /// <inheritdoc/>
    /// <remarks>Without <see cref="Requests"/>, the replay's recorded answer, else no.</remarks>
    public bool Confirm(string question)
    {
        Asked.Add("confirm: " + question);
        return _answer?.Invoke(question) ?? false;
    }

    /// <inheritdoc/>
    public void Ask(string question, Action<bool> answered)
    {
        if (Requests is { } requests && _answer is null)
        {
            Asked.Add("ask: " + question);
            requests(question, answered);
            return;
        }
        answered(Confirm(question));
    }

    /// <inheritdoc/>
    /// <remarks>The owner opens the options book (<see cref="OptionsAsked"/>) and clears the flag when it closes; a replay notes it only.</remarks>
    public void GameOptions(int member)
    {
        Asked.Add("game options");
        OptionsAsked = true;
    }

    /// <summary>The options ball asked for the options book; its owner opens it and clears this when the book closes.</summary>
    public bool OptionsAsked { get; set; }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(PartyToInn_): without the town's records (the walk's party from a save): nothing is written.</remarks>
    public void PartyToInn()
    {
        if (Records is null)
        {
            Asked.Add("party to inn");
            return;
        }
        Records.PartyToInn();
    }
}

/// <summary>What the hub does to the town's records: the gold pooled, the party sent to the inn.</summary>
// orig: PoolPCGold_ (townsmit.c), PartyToInn_ (pccreate.c); C#: Inventory.PoolGold, Inn.PartyToInn
public interface ITownRecords
{
    /// <summary>All the party's gold to a member (its slot).</summary>
    void PoolGold(int member);

    /// <summary>The party written back to the roster at the inn, the party emptied.</summary>
    void PartyToInn();

    /// <summary>A member's sheet over the town's party (the hub's portrait or sheet ball).</summary>
    void MemberSheet(int member);
}
