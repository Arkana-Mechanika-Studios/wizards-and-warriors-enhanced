using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Screens;

namespace WW.Runner.Playthrough;

// The playthrough's steps before the world: the main menu, the party made at the inn, the guide's scene, a shop and its guild, the gate.
// new: no original counterpart; the playthrough's player
public sealed partial class PlaythroughScript
{
    private const int Valeia = 0, InnSpot = 7, PawnShopSpot = 14, ArmorySpot = 3;
    private const int CreateTurns = 400, GuideTurns = 8000, TalkTurns = 2000;

    private readonly int _members;

    // the members made: race picture, sex picture, role picture, name (the creation tour's spread over the races and roles)
    private readonly (int Race, int Sex, int Role, string Name)[] _made =
    [
        (0, 0, 0, "aldo"), (1, 1, 1, "bria"), (2, 0, 2, "cord"), (3, 1, 3, "dana"), (4, 0, 1, "egil"), (5, 1, 2, "fern"),
    ];

    private TownGame Town => _view.Town ?? throw Break("no town in front");

    private NewGame NewGame => _view.NewGame ?? throw Break("no new game");

    // the main menu: START THE GAME (the original's button at 318,302) opens the village's hub
    private IEnumerable<FrameInput> MainMenu()
    {
        Begin("main menu");
        foreach (var t in Until(() => _view.Front is not null || _view.NewGame is not null, 400, "the main menu"))
        {
            yield return t;
        }
        foreach (var t in Until(() => _view.Screen.Kind == ScreenKind.Front && _view.Screen.PictureSet == (int)FrontPicture.Menu, 400, "the main menu's picture"))
        {
            yield return t;
        }
        foreach (var t in Press("Start", quiet: 0))
        {
            yield return t;
        }
        foreach (var t in Until(() => _view.NewGame?.Hub is not null, 400, "the village's hub"))
        {
            yield return t;
        }
        Note(Step, $"START THE GAME: the hub of town {Town.Town}");
    }

    // the inn (its door in the hub's view), each member made by the create ball, all taken into the party, the inn left
    private IEnumerable<FrameInput> MakeTheParty()
    {
        Begin("the inn");
        foreach (var t in Enter(TownSpotKind.Shop, InnSpot, () => Town.Inn is not null && Town.Hub is null))
        {
            yield return t;
        }
        for (var m = 0; m < _members; m++)
        {
            Begin($"creation {m + 1}");
            if (Town.Creation is null)
            {
                foreach (var t in Press("Ball", (int)InnBall.Create))
                {
                    yield return t;
                }
            }
            foreach (var t in Create(_made[m]))
            {
                yield return t;
            }
        }
        Begin(PartyStep);
        foreach (var slot in RosterRules.Listed(Town.Roster).Take(_members).ToList())
        {
            foreach (var t in Press("Roster", slot))
            {
                yield return t;
            }
        }
        if (Town.Party.Count != _members)
        {
            throw Break($"{Town.Party.Count} members in the party, {_members} made");
        }
        Note(Step, $"{Town.Party.Count} members: {string.Join(", ", Town.Party.Members.Select(p => p.NameText))}");
        foreach (var t in Press("Ball", (int)InnBall.Exit))
        {
            yield return t;
        }
        foreach (var t in Until(() => Town.Hub is not null, 200, "the hub after the inn"))
        {
            yield return t;
        }
    }

    // one member: each section answered as a player would; a picture refused (the race's roles) gives way to the next one
    private IEnumerable<FrameInput> Create((int Race, int Sex, int Role, string Name) member)
    {
        foreach (var t in Until(() => Town.Creation is { Waiting: false }, CreateTurns, "party creation"))
        {
            yield return t;
        }
        while (Town.Creation is { } creation && creation.Stage != CreationStage.Over)
        {
            var stage = creation.Stage;
            IEnumerable<FrameInput> answer = stage switch
            {
                CreationStage.Race => Picture(member.Race),
                CreationStage.Sex => Picture(member.Sex),
                CreationStage.Likeness => Picture(0),
                CreationStage.Role => Picture(member.Role),
                CreationStage.Abilities => Abilities(creation),
                CreationStage.FirstSpell or CreationStage.SecondSpell => Spell(creation),
                CreationStage.Skills => Choose("Skill"),
                _ => Type(member.Name + "\r"),
            };
            foreach (var t in answer)
            {
                yield return t;
            }
            foreach (var t in Until(() => Town.Creation is null || Town.Creation.Stage != stage || Town.Creation.Request is null, CreateTurns, $"the end of {stage}"))
            {
                yield return t;
            }
            foreach (var t in Until(() => Town.Creation is null or { Waiting: false }, CreateTurns, $"the section after {stage}"))
            {
                yield return t;
            }
        }
        foreach (var t in Until(() => Town.Creation is null && _view.Screen.Kind == ScreenKind.Inn, CreateTurns, "the inn after creation"))
        {
            yield return t;
        }
        var made = Town.Roster.Read(RosterRules.Listed(Town.Roster)[^1]);
        Note(Step, $"{made.NameText} made (race {made.Race}, class {made.ClassCode}, {made.HitPoints} hit points, {made.Gold} gold)");
    }

    // a picture of the section: the wanted one, else the next one shown
    private IEnumerable<FrameInput> Picture(int wanted)
    {
        foreach (var t in Until(() => Arguments("Picture").Count > 0, CreateTurns, "the section's pictures"))
        {
            yield return t;
        }
        var shown = Arguments("Picture");
        var pick = shown.Contains(wanted) ? wanted : shown[wanted % shown.Count];
        foreach (var t in Press("Picture", pick))
        {
            yield return t;
        }
    }

    // every point spent: each ability clicked the same four times whatever the rolls gave (a click without points, or on an ability at its most, does
    // nothing), so that the original's run, whose rolls the product cannot know (its creation's model draws from the generator as it is drawn), spends them
    // all the same way; then the section's continue
    private IEnumerable<FrameInput> Abilities(PartyCreation creation)
    {
        var points = (AbilityPoints)creation.Request!;
        for (var ability = 0; ability < AbilityCount; ability++)
        {
            for (var n = 0; n < ClicksPerAbility; n++)
            {
                foreach (var t in Press("Ability", ability))
                {
                    yield return t;
                }
            }
        }
        if (points.Points > 0)
        {
            throw Break($"{points.Points} ability points left after {ClicksPerAbility} clicks on each ability");
        }
        foreach (var t in Press("Continue"))
        {
            yield return t;
        }
    }

    private const int AbilityCount = 8, ClicksPerAbility = 4;

    // a spell: the cover's circle searched with the pointer for a school the role offers, its book opened, its first spell taken
    private IEnumerable<FrameInput> Spell(PartyCreation creation)
    {
        foreach (var t in Until(() => creation.Request is SpellChoice, CreateTurns, "the spell section"))
        {
            yield return t;
        }
        var spells = (SpellChoice)creation.Request!;
        for (short y = SchoolTop; spells.Open < 0 && y < SchoolBottom; y += SchoolStep)
        {
            for (short x = SchoolLeft; spells.Open < 0 && x < SchoolRight; x += SchoolStep)
            {
                yield return At(x, y, PointerButtons.None);
                if (spells.PointedSchool >= 0 && spells.Schools[spells.PointedSchool] > 0)
                {
                    foreach (var t in ClickAt(x, y))
                    {
                        yield return t;
                    }
                }
            }
        }
        if (spells.Open < 0)
        {
            throw Break("no school of the role's opens on the spell section's cover");
        }
        foreach (var t in Choose("Spell"))
        {
            yield return t;
        }
    }

    // the spell section's cover: where its circle of schools lies (the spell mask's place, SpellMaskField_)
    private const short SchoolLeft = 104, SchoolTop = 140, SchoolRight = 540, SchoolBottom = 374, SchoolStep = 8;

    // the first choices offered (skills, spells) until the section's continue shows, then that
    private IEnumerable<FrameInput> Choose(string command)
    {
        foreach (var t in Until(() => Element("Continue") is not null || Arguments(command).Count > 0, CreateTurns, $"the {command} choices"))
        {
            yield return t;
        }
        for (var pick = 0; Element("Continue") is null; pick++)
        {
            var offered = Arguments(command);
            if (pick >= 40 || offered.Count == 0)
            {
                throw Break($"no {command} left to choose and no continue");
            }
            foreach (var t in Press(command, offered[pick % offered.Count]))
            {
                yield return t;
            }
        }
        foreach (var t in Press("Continue"))
        {
            yield return t;
        }
    }
}
