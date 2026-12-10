using WW.Content.ExeTables;
using WW.Content.Models;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Physics;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// The 3D pictures the town's screens show, as models a host's renderer draws offscreen into a box of the screen: the
/// building's keeper (<c>LoadAnim_</c>), the steered member's body in the left box (<c>PCBox_</c>'s snapshot) and the member being made on the creation screen
/// (<c>PCMShowModel_</c>). Presentation only: the animations are the original's choices, but their random draws come from a generator of their own, not the
/// game's (the original draws from the game's generator: the recorded seam), so nothing here changes the game, a replay or a frame's hash.
/// One per game shown; <see cref="Of"/> is called once a drawn frame with the time since the last.
/// </summary>
// new: what LoadAnim_, AnimCheck_, PCMSnapshot_ and PCMShowModel_ put on the screen, as data for our renderer
public sealed class ScreenModels(IGameFiles files)
{
    /// <summary>The values' names of the pictures: a skin places each in a box of its own.</summary>
    public const string Keeper = "keeper", Body = "body", Creation = "creation";

    /// <summary>The keepers' model files (inside <c>models/shopkeep/</c>), by keeper number.</summary>
    public static IReadOnlyList<string> KeeperModels => KeeperAnimation.Files;

    private const string ModelRoot = "models/", KeeperFolder = "shopkeep/";

    // DIVERGENCE: the animations' draws; the original's are the game's Random_ (a recorded seam), ours a generator of their own
    private readonly GameRandom _random = new(1);
    private readonly MemberDress _dress = new(files);
    private KeeperAnimation? _keeper;
    private object? _building;
    private MemberAnimation? _creation;
    private PartyMember? _made;

    /// <summary>
    /// The 3D pictures of the town's screen <paramref name="home"/> shows now, by name (<see cref="Keeper"/>, <see cref="Body"/>, <see cref="Creation"/>), their
    /// animations moved on by <paramref name="ms"/>; none for a screen without one.
    /// </summary>
    public IReadOnlyDictionary<string, ScreenModel> Of(TownGame home, uint ms)
    {
        var shown = new Dictionary<string, ScreenModel>();
        if (home.Creation is { } creation)
        {
            if (CreationModel(creation.Member, ms) is { } made)
            {
                shown[Creation] = made;
            }
            return shown;
        }
        (_creation, _made) = (null, null);
        // the talk a keeper stands for: a building's guildmaster, or the guide over the hub (InitGareth_'s LoadAnim_(24))
        var (owner, talk, keeper) = home.Building is { } building && KeeperOf(building, home.Town) is { } number ? (building, building.Talk, number)
            : home.Guide is { } guide ? ((object?)guide, guide.Talk, GuideScene.Keeper) : (null, null, 0);
        if (owner is not null && talk is not null)
        {
            if (!ReferenceEquals(_building, owner))
            {
                // orig: LoadAnim_ (anim.c), SetAnimSeq_ (anim.c)
                // each building's Init (and InitGareth_) loads its keeper (SKSetModel_'s idle set), then plays a talking set at random, 4 to 6
                _keeper = Model(KeeperFolder + KeeperAnimation.Files[keeper]) is { } model ? new KeeperAnimation(keeper, model, _random) : null;
                _keeper?.Set(_random.Next(3) + 4);
                _building = owner;
            }
            if (_keeper is { } animation)
            {
                animation.Talk(talk.Speaker >= TownParty.Size ? talk.Showing : null);
                animation.Advance(ms);
                shown[Keeper] = animation.Picture(ModelRoot + KeeperFolder + KeeperAnimation.Files[keeper]);
            }
        }
        else
        {
            (_keeper, _building) = (null, null);
        }
        if (home.Party.Count > 0 && home.Party.Records[home.Party.Steered] is { } steered && Snapshot(steered, home.ItemKinds, home.Rules()) is { } body)
        {
            shown[Body] = body;
        }
        return shown;
    }

    /// <summary>
    /// The 3D pictures of the walk's left box (<see cref="Body"/>): the snapshot of the member the sheet shows while it is open, else the steered member's;
    /// none without one.
    /// </summary>
    // orig: PCInventory_ (pcinvent.c): the sheet's member's model in the box (PCMChangeModel_ and PCMSetCostume_)
    // orig: PCBox_ (d6pc.c): the steered member's
    public IReadOnlyDictionary<string, ScreenModel> Walk(WalkGame game)
    {
        var world = game.World;
        var member = game.Sheet is { Sheet: { Closed: false } sheet } ? sheet.Current.Member : world.Steered;
        var pc = member >= 0 && member < world.Inventory.Members.Count ? world.Inventory.Members[member] : null;
        return pc is not null && Snapshot(pc, world.Inventory.Kinds, game.Rules) is { } body ? new Dictionary<string, ScreenModel> { [Body] = body } : new Dictionary<string, ScreenModel>();
    }

    /// <summary>The world's overlay with its left box's member dressed (<see cref="Walk"/>); as it is in a town or without a member.</summary>
    public WalkOverlay WithBody(WalkOverlay overlay, WalkGame game) =>
        game.AtHome || Walk(game) is not { Count: > 0 } body ? overlay : overlay with { Values = overlay.Values with { Models = body } };

    // the keeper a building loads: its number in ShopKeepMDL, by the building (its first screen, the sub screens keep it) and the town
    // orig: InitTavern_ (+1), InitDojo_ (+3), InitMage_ (+9), InitTemple_ (+13), InitPawn_ (+15), InitHall_ (+18), InitSmit_ (+21) with gTownNumber; InitYard_ 12
    private static int? KeeperOf(TownBuilding building, int town)
    {
        var first = building.FirstScreen;
        int? offset = first switch
        {
            BuildingScreen.Tavern => 1,
            BuildingScreen.Dojo => 3,
            BuildingScreen.PawnShop => 15,
            BuildingScreen.TownHall => 18,
            BuildingScreen.Shipyard => null,
            // the buildings of the guilds and shops by their game state (the magic shop 10, the temple 8, the armory 7)
            (BuildingScreen)10 => 9,
            (BuildingScreen)8 => 13,
            (BuildingScreen)7 => 21,
            _ => -1,
        };
        return first == BuildingScreen.Shipyard ? KeeperAnimation.ShipyardKeeper : offset is >= 0 ? offset + town : null;
    }

    /// <summary>
    /// The member's snapshot in the left box (the walk's and the town's column, the sheet's box): its model dressed as it is dressed (<see cref="MemberDress"/>)
    /// at the idle set's first frame, from the snapshot's camera; null when the member has no model.
    /// </summary>
    // orig: PCMSnapshot_ (pcmodel.c): PCMInit_(rec, 0, 0, 18, 0, -28), PCMLoadModel_ (PCMSetModel_'s first frame of set 47), PCMMakeMaskSnap_
    // PCMLoadModel_ dresses the model (PCMSetCostume_)
    public ScreenModel? Snapshot(PartyMember member, IReadOnlyList<Core.Fight.ItemKind> kinds, Core.RuleSets.GameRules? rules = null)
    {
        if (_dress.Of(member, kinds, rules ?? Core.RuleSets.GameRules.Classic) is not { } look || _dress.Model(look.File) is not { } model)
        {
            return null;
        }
        var frame = MemberAnimation.FirstOf(model, MemberAnimation.IdleSet);
        return Dressed(MemberAnimation.Picture(look.Model, model, frame, MemberAnimation.SnapCamera(member), MemberAnimation.SnapLight), look);
    }

    // a member's picture with what its dressing hides and hangs on it
    private static ScreenModel Dressed(ScreenModel picture, MemberLook look) => picture with { HiddenGroups = look.HiddenGroups, Hung = look.Hung };

    // the member being made, animated: idle, now and then a gesture
    // orig: PCMShowModel_ (pcmodel.c), PCMAnimCheck_ (pcmodel.c)
    // the creation's screens draw it in the left box (PCMInit_'s window 0)
    private ScreenModel? CreationModel(PartyMember member, uint ms)
    {
        if (_dress.Of(member, []) is not { } look || _dress.Model(look.File) is not { } model)
        {
            (_creation, _made) = (null, null);
            return null;
        }
        if (_creation is null || !ReferenceEquals(_made, member) || _creation.Name != look.Model)
        {
            _creation = new MemberAnimation(look.Model, model, _random);
            _made = member;
        }
        _creation.Advance(member, ms);
        return Dressed(_creation.Picture(MemberAnimation.CreationCamera(member.Race)), look);
    }

    // a model of the game folder, read once
    private Model? Model(string name) => _dress.Model(name.StartsWith(ModelRoot, StringComparison.OrdinalIgnoreCase) ? name : ModelRoot + name);

    /// <summary>A model's place and camera as the original sets them up: the model at (512, 256, 1792) turned by <paramref name="turn"/> (1,024 a turn).</summary>
    // orig: SKSetModel_ (anim.c), PCMLoadModel_ (pcmodel.c): the base (512, 256, 1792) and the rotation; GraphObj_UpdateMatrix_
    // orig: Camera_UpdateMatrix_ (camera.c), Camera_ChangeFOV_ (camera.c)
    // the object's matrix: the heading, the roll, then the pitch; the camera's the same, transposed
    // with InitFrustum_ (frustum.c): a field of view f sees half the box's larger side at tan = f / 2 (its scale is the larger of width / f and height / f)
    // orig: DrawSKAnim_ (anim.c), PCMMakeMaskSnap_, PCMShowModel_ (pcmodel.c): GraphObj_ApplyFrameTransforms_
    // (graphobj.c) after the matrix: the frame's move turned by it is added to the place, and the frame's turn turns it (Tools 2: was left out)
    internal static ScreenModel Place(string name, Model model, int frame, int turn, (float X, float Y, float Z) eye, int pitch, float fov, int light)
    {
        var trig = TrigTables.Game;
        var (move, body) = Motion(model) is { } motion ? motion.Applied(frame, trig.TurnY(Mat3.Identity, turn), 0, trig) : (default, trig.TurnY(Mat3.Identity, turn));
        var camera = trig.TurnX(trig.TurnZ(trig.TurnY(Mat3.Identity, 0), 0), pitch);
        // a negative GraphObj light is the object's own level (the keepers' -12 to -28, the snapshot's -28): our brightness of its level of 31
        var brightness = Math.Clamp(-light, 0, 31) / 31f;
        return new ScreenModel(name, frame, new SceneVec3(Base.X + move.X, Base.Y + move.Y, Base.Z + move.Z), Matrix(body), new SceneVec3(eye.X, eye.Y, eye.Z),
            Matrix(camera.Transposed()), fov / 2f, brightness);
    }

    // SKSetModel_'s and PCMLoadModel_'s place of the model (gSKbase, PCMbase)
    private static readonly Vec3 Base = new(512f, 256f, 1792f);

    // the frames' moves and turns of a model, made once (a screen's model asks each frame)
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Model, ModelFrameMotion?> Motions = new();

    // new: Tools 2: a model's frame records, kept per model
    private static ModelFrameMotion? Motion(Model model) => Motions.GetValue(model, m => BodyModel.Motion(m, withHeights: false));

    private static SceneMatrix Matrix(Mat3 m) => new(m.M00, m.M01, m.M02, m.M10, m.M11, m.M12, m.M20, m.M21, m.M22);
}

/// <summary>One 3D picture of a screen for a host's renderer: a model at a frame, placed and lit, and the camera that sees it.</summary>
/// <param name="Model">The model file (<c>models/shopkeep/townhall01.mdl</c>).</param>
/// <param name="Frame">The animation frame, absolute in the model's frames.</param>
/// <param name="Position">The model's origin in world units.</param>
/// <param name="Orientation">The model's rotation (row vectors, as a scene object's).</param>
/// <param name="Eye">The camera's place.</param>
/// <param name="View">The camera's axes (as a scene camera's view matrix).</param>
/// <param name="Spread">The tangent of half the view across the box's larger side (the original's field of view halved: 0.15 for its 0.3).</param>
/// <param name="Brightness">The model's light, 0 to 1.</param>
// new: no original counterpart; the GRAPHOBJ and CAMERA LoadAnim_ and PCMInit_ make, as data
public sealed record ScreenModel(string Model, int Frame, SceneVec3 Position, SceneMatrix Orientation, SceneVec3 Eye, SceneMatrix View, float Spread, float Brightness)
{
    /// <summary>The model's polygon groups not drawn, a bit each (a member's hair styles and eyes not shown).</summary>
    public uint HiddenGroups { get; init; }

    /// <summary>The items hung on the model (a member's helmet, weapon, shield), each drawn at its place of the model's frame.</summary>
    public IReadOnlyList<HungItem> Hung { get; init; } = [];

    /// <summary>The part of the box the model shows in, from the top, as a fraction of its height (the tavern's bar hides the keeper's legs).</summary>
    public float ClipBottom { get; init; } = 1f;
}

/// <summary>The keeper's animation: its idle set, a gesture now and then, its talking sets while a message shows; 18 frames a second.</summary>
// orig: SetAnimSeq_ (anim.c), SetNextSeq_ (anim.c), AnimCheck_ (anim.c), AnimRandSeq_ (anim.c)
// orig: ShopMsgStartDialog_ (guild.c)
internal sealed class KeeperAnimation(int keeper, Model model, GameRandom random)
{
    /// <summary>The keeper models (ShopKeepMDL, anim.c), by keeper number.</summary>
    public static IReadOnlyList<string> Files { get; } =
    [
        "arena02.mdl", "bar01.mdl", "bar02.mdl", "bar03.mdl", "dojo02.mdl", "dojo03.mdl", "inn01.mdl", "inn02.mdl", "inn03.mdl", "mage01.mdl", "mage02.mdl",
        "mage03.mdl", "ship03.mdl", "temple01.mdl", "temple02.mdl", "temple03.mdl", "thief02.mdl", "thief03.mdl", "townhall01.mdl", "townhall02.mdl",
        "townhall03.mdl", "weapon01.mdl", "weapon02.mdl", "weapon03.mdl", "gareth.mdl",
    ];

    /// <summary>The shipyard's keeper, whatever the town (InitYard_).</summary>
    public const int ShipyardKeeper = 12;

    private const int Gareth = 24, FirstTalk = 4, Talks = 3, MsPerLetter = 25, MsBase = 500, SecondTalkMs = 2500, ThirdTalkMs = 5000;
    private const double FramesPerMs = 0.018, MsPerFrame = 1000.0 / 18;

    // SKAnimSeq: set 0 idle, 1 to 3 gestures, 4 to 6 talking
    private static ReadOnlySpan<int> Sets => [0, 3, 210, 211, 230, 231, 232];

    // SKrotY, SKCamInitData (anim.c): the keeper's turn, the camera's place, pitch and light; every field of view is 0.3
    private static ReadOnlySpan<int> Turns => [512, 512, 512, 512, 484, 484, 512, 512, 512, 512, 512, 512, 512, 524, 524, 524, 524, 584, 484, 484, 484, 500, 500, 500, 512];
    private static IReadOnlyList<(float X, float Y, float Z, int Pitch, int Light)> Cameras { get; } =
    [
        (462, 1303, -4088, -8, -22), (334, 867, -6688, -8, -20), (334, 867, -6688, -8, -20), (334, 867, -6688, -8, -20), (1055, 1670, -5800, -2, -19),
        (1055, 1670, -5800, -2, -19), (395, 1330, -4568, -8, -20), (395, 1330, -4568, -8, -20), (395, 1330, -4568, -8, -20), (395, 1330, -4568, -8, -16),
        (395, 1330, -4568, -8, -16), (395, 1330, -4568, -8, -16), (430, 1090, -4988, -10, -16), (85, 1422, -5544, -8, -14), (85, 1422, -5544, -8, -14),
        (85, 1422, -5544, -8, -14), (-218, 1230, -7647, -8, -12), (-218, 1230, -7647, -8, -13), (810, 1499, -3922, -8, -14), (810, 1499, -3922, -8, -14),
        (810, 1499, -3922, -8, -14), (402, 1178, -4768, -10, -12), (402, 1178, -4768, -10, -12), (402, 1178, -4768, -10, -12), (395, 1330, -4568, -8, -28),
    ];

    private const float Fov = 0.3f;
    // gSKBarClip: the taverns' keepers (1 to 3) are cut at row 213 of the 374 rows the view shows
    private const float BarClip = 213f / 374f;

    private readonly int[] _next = new int[4];
    private int _seq = Sets[0], _last, _time, _frame = model.Animations[Sets[0]].First;

    /// <summary>Plays an animation set (0 to 6).</summary>
    // orig: SetAnimSeq_ (anim.c)
    public void Set(int set)
    {
        if (set is < 0 or > 6)
        {
            set = 0;
        }
        if (keeper == Gareth && set == 3)
        {
            set = 1;
        }
        _seq = Loaded(Sets[set]) ? Sets[set] : Sets[0];
        _last = set;
        _frame = model.Animations[_seq].First;
    }

    // ASetLoaded_ (asets.c) for a keeper's model: its slot has frames
    private bool Loaded(int seq) => seq < model.Animations.Count && (model.Animations[seq].Last > 0 || model.Animations[seq].First > 0);

    /// <summary>Plays a, then b, c, d (at once when idle).</summary>
    // orig: SetNextSeq_ (anim.c)
    private void Next(int a, int b, int c, int d)
    {
        if (_seq == Sets[0])
        {
            Set(a);
            (_next[0], _next[1], _next[2], _next[3]) = (b, c, d, 0);
            return;
        }
        (_next[0], _next[1], _next[2], _next[3]) = (Clamp(a), Clamp(b), Clamp(c), Clamp(d));
    }

    private static int Clamp(int set) => set is < 0 or > 6 ? 0 : set;

    private string? _talking;

    /// <summary>The message the keeper's dialog shows now: a new one starts its talking sets, more of them for a longer text.</summary>
    // orig: ShopMsgStartDialog_ (guild.c)
    // the three talking sets in a random order; the second plays for a text of more than 2.5 s, the third more than 5 s (25 ms a letter and 500)
    public void Talk(string? showing)
    {
        if (showing is null || ReferenceEquals(showing, _talking))
        {
            _talking = showing;
            return;
        }
        _talking = showing;
        var order = RandomOrder(FirstTalk, Talks);
        var time = (MsPerLetter * showing.Length) + MsBase;
        Next(order[0], time > SecondTalkMs ? order[1] : 0, time > ThirdTalkMs ? order[2] : 0, 0);
    }

    /// <summary>The n sets from <paramref name="first"/> in a random order, not starting with the last played.</summary>
    // orig: AnimRandSeq_ (anim.c)
    private int[] RandomOrder(int first, int n)
    {
        var sets = Enumerable.Range(first, n).ToArray();
        var order = new int[n];
        var done = 0;
        while (done < n)
        {
            int r;
            do
            {
                r = random.Next(n);
            }
            while (done == 0 && _last == sets[r]);
            if (sets[r] != -1)
            {
                order[done++] = sets[r];
                sets[r] = -1;
            }
        }
        return order;
    }

    /// <summary>Moves the frames on at 18 a second; at a set's end the next queued set, or after the idle set now and then a gesture.</summary>
    // orig: AnimCheck_ (anim.c); gAnimFastFlag (never set by a shop) not kept
    public void Advance(uint ms)
    {
        _time += (int)ms;
        var t = (double)_time;
        var n = (int)(t * FramesPerMs);
        if (n < 1)
        {
            return;
        }
        _time = (int)(t - (n * MsPerFrame));
        for (; n > 0; n--)
        {
            var seq = _seq;
            _frame++;
            if (_frame > model.Animations[seq].Last)
            {
                if (_next[0] == 0 && seq == Sets[0] && random.Next(2) != 0)
                {
                    _next[0] = random.Next(3) + 1;
                }
                if (keeper == Gareth && _next[0] == 3)
                {
                    _next[0] = 1;
                }
                Set(_next[0]);
                (_next[0], _next[1], _next[2], _next[3]) = (_next[1], _next[2], _next[3], 0);
            }
        }
    }

    /// <summary>The keeper at its frame, from its camera.</summary>
    // orig: DrawSKAnim_ (anim.c), SKInitCamera_, LoadAnim_ (the light, the turn, gSKBarClip)
    public ScreenModel Picture(string name)
    {
        var c = Cameras[keeper];
        return ScreenModels.Place(name, model, _frame, Turns[keeper], (c.X, c.Y, c.Z), c.Pitch, Fov, c.Light) with { ClipBottom = keeper is > 0 and < 4 ? BarClip : 1f };
    }
}

/// <summary>A party member's model as the creation screen and the snapshots show it: its idle set, a gesture now and then; 16 frames a second.</summary>
// orig: PCMAnimate_ (pcmodel.c), PCMAnimCheck_ (pcmodel.c), PCMInitCamera_ (pcmodel.c); C# (MemberModelAnimation)
// PCMSetModel_ starts the idle set 47; CamInitData holds the cameras
internal sealed class MemberAnimation(string name, Model model, GameRandom random)
{
    /// <summary>The idle set.</summary>
    public const int IdleSet = MemberModelAnimation.IdleSet;

    /// <summary>The snapshot's light (PCMSnapshot_'s PCMInit_ argument).</summary>
    public const int SnapLight = -28;

    private const int CreationLight = -31;
    private const float Fov = 0.3f;

    private readonly MemberModelAnimation _motion = new(Sets(model), random);

    /// <summary>The model file.</summary>
    public string Name => name;

    /// <summary>A model's animation sets as the party model loader keeps them (the sequence table's first and last frames).</summary>
    public static IReadOnlyList<(int First, int Last)> Sets(Model model) => [.. model.Animations.Select(a => ((int)a.First, (int)a.Last))];

    /// <summary>A set's first frame.</summary>
    public static int FirstOf(Model model, int set) => set < model.Animations.Count ? model.Animations[set].First : 0;

    /// <summary>Moves the idle animation on by <paramref name="ms"/>; while idle, one draw in 50 starts a gesture by the member's role and hand.</summary>
    public void Advance(PartyMember member, uint ms) => _motion.Advance(member, (int)ms);

    /// <summary>The model at its frame from the creation screen's camera.</summary>
    public ScreenModel Picture((float X, float Y, float Z, int Pitch) camera) => Picture(name, model, _motion.Frame, camera, CreationLight);

    /// <summary>A member's model (file <paramref name="name"/>, read as <paramref name="model"/>) at a frame from a camera.</summary>
    public static ScreenModel Picture(string name, Model model, int frame, (float X, float Y, float Z, int Pitch) camera, int light) =>
        ScreenModels.Place(name, model, frame, 512, (camera.X, camera.Y, camera.Z), camera.Pitch, Fov, light);

    /// <summary>The snapshot's camera (CamInitData[0] as PCMInitSnapCamera_ sets it: nearer a polymorph by its sex).</summary>
    // orig: PCMInitSnapCamera_ (pcmodel.c)
    public static (float X, float Y, float Z, int Pitch) SnapCamera(PartyMember member) =>
        member.WisdomTest == 1 ? (member.Sex == 0 ? (430f, 1024f, -6800f, -10) : (430f, 938f, -6120f, -10)) : (430f, 798f, -4392f, -10);

    /// <summary>The creation screen's camera by the member's race (CamInitData[1] as PCMInitCamera_ sets it).</summary>
    // orig: PCMInitCamera_ (pcmodel.c)
    // its type 1: the switch on gPCMClan
    public static (float X, float Y, float Z, int Pitch) CreationCamera(int race) => race switch
    {
        2 or 7 => (478f, 320f, -3536f, -18),
        3 => (478f, 320f, -3104f, -18),
        4 => (478f, 308f, -2112f, -18),
        8 => (478f, 320f, -3024f, -18),
        _ => (478f, 356f, -4520f, -18),
    };
}
