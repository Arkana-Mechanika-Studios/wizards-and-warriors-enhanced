using System.Globalization;
using WW.Core.Characters;
using WW.Core.Items;
using WW.Core.Scripts;
using WW.Core.Sound;

namespace WW.Core.Screens;

/// <summary>The texts party creation's requests show (the string table's <c>pccrstr</c>, ids 2700 and on).</summary>
/// <param name="NamePrompt">"Enter Character Name" (20).</param>
/// <param name="NameHint">"Leave Blank To Abort" (55).</param>
/// <param name="DeleteQuestion">"Delete This Character?" (56).</param>
/// <param name="OneSkill">"Choose %d Skill To Increase" (17).</param>
/// <param name="Skills">"Choose %d Skills To Increase" (18).</param>
// orig: _pccrstr (pccreate.c), LoadStrings_ (d6string.c): pccrstr[n] is string 2700 + n
public sealed record CreationTexts(string NamePrompt, string NameHint, string DeleteQuestion, string OneSkill, string Skills)
{
    /// <summary>The first string of pccrstr.</summary>
    public const int First = 2700;

    /// <summary>The texts from the string table, by id.</summary>
    public static CreationTexts From(Func<int, string> text) => new(text(First + 20), text(First + 55), text(First + 56), text(First + 17), text(First + 18));
}

/// <summary>How many pictures each fixed choice has.</summary>
// orig: ClanReq_, GenderReq_, RoleReq_ (pccreate.c): ButtPCReq_'s first argument
public static class Pictures
{
    /// <summary>The races.</summary>
    public const int Races = 10;
    /// <summary>The sexes.</summary>
    public const int Sexes = 2;
    /// <summary>The roles creation offers (RoleQualify_ is not asked: all four always).</summary>
    public const int Roles = 4;
}

/// <summary>
/// Party creation as the inn runs it: the race, the sex, the likeness, the role, the abilities' points, a spell-caster's two first spells, the
/// skills and the name, each section a request over the member being made; the back ball of each goes to the one before. The member is complete when it is
/// named (the caller writes it to the roster); a blank name confirmed, or the back ball of the first section, leaves creation without one.
/// </summary>
// orig: CreateChar_ (pccreate.c); as the original behaves; PressPCButt_, PressROLEButt_ and
// orig: PCCRWait_ (pccreate.c); the chosen picture shown pressed for 300 ms, no turn read; GetNewPCName_: the name;
// the drawing (PCCRDrawScreen_, the 3D model) is the host's
// tests: NewGameTests, CreationReplayTests (the replay: screen trace hooks 9, 12, 14 and 16 to 19)
public sealed class PartyCreation
{
    /// <summary>How long a chosen picture shows pressed (ms).</summary>
    public const int PressMs = 300;

    private const int NameLength = 14;
    private readonly NewMember _rules;
    private readonly ICreationLayout _layout;
    private readonly IRequestLayout _requests;
    private readonly CreationTexts _texts;
    private readonly SpellIndex _index;
    private readonly IReadOnlyList<SpellPlace> _spells;
    private readonly Func<int, string> _spellName;
    private readonly int _town;
    private readonly SoundCues? _sounds;
    private short[] _skillsBefore = [];
    private int _picks, _left;

    /// <summary>The rules of the game the member is made for (<see cref="RuleSets.GameRules.Classic"/> unless set): its skill picks play them (a mod's Quick Learner bonus).</summary>
    public RuleSets.GameRules GameRules { get; init; } = RuleSets.GameRules.Classic;

    /// <summary>Creation of the member for roster slot <paramref name="slot"/>, in town <paramref name="town"/>: the rolls are drawn, the race is asked.</summary>
    public PartyCreation(NewMember rules, ICreationLayout layout, IRequestLayout requests, CreationTexts texts, SpellIndex index, IReadOnlyList<SpellPlace> spells,
        Func<int, string> spellName, int slot, int town, SoundCues? sounds = null)
    {
        _sounds = sounds;
        _rules = rules;
        _layout = layout;
        _requests = requests;
        _texts = texts;
        _index = index;
        _spells = spells;
        _spellName = spellName;
        Slot = slot;
        _town = town;
        Member = NewMember.Blank();
        Rolls = rules.Roll();
        Enter(CreationStage.Race);
    }

    /// <summary>The member being made (<c>tempPC</c>).</summary>
    public PartyMember Member { get; }

    /// <summary>The rolls drawn at the start (<c>gCreateRoll</c>, <c>gCreateBonus</c>).</summary>
    public AbilityRolls Rolls { get; }

    /// <summary>The creation tables the member is made from (the likenesses each race and sex offers: the pictures the screens show).</summary>
    public CreationTables Tables => _rules.Tables;

    /// <summary>The roster slot the member is for.</summary>
    public int Slot { get; }

    /// <summary>The section asked now.</summary>
    public CreationStage Stage { get; private set; }

    /// <summary>
    /// The section's request: a <see cref="PictureChoice"/>, <see cref="AbilityPoints"/>, <see cref="SkillChoice"/>, <see cref="SpellChoice"/>,
    /// <see cref="TextRequest"/> or the blank name's <see cref="ButtonRequest"/>; null during a picture's press and once over.
    /// </summary>
    public object? Request { get; private set; }

    /// <summary>The chosen picture's press: time left (ms); no turn reads the pointer meanwhile.</summary>
    public int PressLeft { get; private set; }

    /// <summary>The picture shown pressed, -1 none.</summary>
    public int PressedPicture { get; private set; } = -1;

    /// <summary>The member was named: it is to be written to the roster's slot.</summary>
    public bool Created { get; private set; }

    /// <summary>Called when a request is made, so that an observer (the replay) hooks it; null in a game.</summary>
    // new: an observer, no work of the original's
    public Action<object>? RequestMade { get; set; }

    /// <summary>The next turn waits on a picture's press and reads no pointer.</summary>
    public bool Waiting => PressLeft > 0;

    /// <summary>The prompt of the skill section: how many skills are left to pick.</summary>
    // orig: CreateChar_ (pccreate.c); sprintf of pccrstr[17] or [18] with the picks left
    public string SkillPrompt => (_left > 1 ? _texts.Skills : _texts.OneSkill).Replace("%d", _left.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);

    private bool HasSpells => NewMember.SpellSchools(Member.ClassCode) is not null;

    /// <summary>One turn of the section's request, or of a picture's press; the section's end moves to the next.</summary>
    public void Turn(ScreenPointer pointer, int elapsedMs, IReadOnlyList<byte> keys)
    {
        if (Stage == CreationStage.Over)
        {
            return;
        }
        if (PressLeft > 0)
        {
            PressLeft -= elapsedMs;
            if (PressLeft <= 0)
            {
                PressLeft = 0;
                PressedPicture = -1;
                AfterPress();
            }
            return;
        }
        switch (Request)
        {
            case PictureChoice choice:
                choice.Turn(pointer, elapsedMs);
                if (choice.Closed)
                {
                    Chosen(choice.Result);
                }
                break;
            case AbilityPoints abilities:
                abilities.Turn(pointer, elapsedMs);
                if (abilities.Closed)
                {
                    AbilitiesDone(abilities.Result);
                }
                break;
            case SpellChoice spell:
                spell.Turn(pointer, elapsedMs);
                if (spell.Closed)
                {
                    SpellDone(spell.Result);
                }
                break;
            case SkillChoice skill:
                skill.Turn(pointer, elapsedMs);
                if (skill.Closed)
                {
                    SkillDone(skill.Result);
                }
                break;
            case TextRequest name:
                name.Turn(pointer, elapsedMs, keys);
                if (name.Closed)
                {
                    Named(name.Answer);
                }
                break;
            case ButtonRequest question:
                question.Turn(pointer, elapsedMs);
                if (question.Closed)
                {
                    BlankName(question.Answer);
                }
                break;
        }
    }

    // a section begins: what CreateChar_ sets before each request
    private void Enter(CreationStage stage)
    {
        Stage = stage;
        var m = Member;
        switch (stage)
        {
            case CreationStage.Race:
                m.ClassCode = m.Sex = m.Race = -1;
                Make(new PictureChoice(stage, Pictures.Races, _layout, _sounds));
                break;
            case CreationStage.Sex:
                m.ClassCode = m.Sex = -1;
                Make(new PictureChoice(stage, Pictures.Sexes, _layout, _sounds));
                break;
            case CreationStage.Likeness:
                // orig: FaceReq_ (pccreate.c): the likeness 0 and the portrait the first; a single likeness asks nothing
                m.ClassCode = -1;
                m.Likeness = 0;
                m.PortraitChoice = _rules.Tables.LikenessFirst[m.Race * 2 + m.Sex];
                if (_rules.Tables.Likenesses(m.Race, m.Sex) == 1)
                {
                    m.LikenessMark = 0;
                    Enter(CreationStage.Role);
                    return;
                }
                Make(new PictureChoice(stage, _rules.Tables.Likenesses(m.Race, m.Sex), _layout, _sounds));
                break;
            case CreationStage.Role:
                m.ClassCode = -1;
                Make(new PictureChoice(stage, Pictures.Roles, _layout, _sounds));
                break;
            case CreationStage.Abilities:
                Make(new AbilityPoints(m, _rules.Assign(m, Rolls), _layout, _sounds));
                break;
            case CreationStage.FirstSpell:
                NewMember.ClearSpellsAndSkills(m);
                if (NewMember.SpellSchools(m.ClassCode) is { } schools)
                {
                    Make(new SpellChoice(m, schools, _index, _spells, _spellName, _layout, _sounds));
                    return;
                }
                StartSkills();
                break;
            case CreationStage.SecondSpell:
                Make(new SpellChoice(m, NewMember.SpellSchools(m.ClassCode)!, _index, _spells, _spellName, _layout, _sounds));
                break;
            case CreationStage.Skills:
                // L_00441817: the skill points as they were before the first pick
                _skillsBefore.CopyTo(m.SkillPoints, 0);
                _left = _picks;
                NextSkill();
                break;
            case CreationStage.Name:
                m.Name[0] = 0;
                AskName();
                break;
        }
    }

    private void Make(object request)
    {
        Request = request;
        RequestMade?.Invoke(request);
    }

    // ClanReq_, GenderReq_, FaceReq_, RoleReq_: the choice is written (-1 too, but the likeness's), then pressed for 300 ms
    private void Chosen(int result)
    {
        var m = Member;
        switch (Stage)
        {
            case CreationStage.Race:
                m.Race = (short)result;
                break;
            case CreationStage.Sex:
                m.Sex = (short)result;
                break;
            case CreationStage.Likeness when result != -1:
                m.Likeness = (byte)result;
                m.PortraitChoice = (short)(_rules.Tables.LikenessFirst[m.Race * 2 + m.Sex] + result);
                break;
            case CreationStage.Role:
                m.ClassCode = (short)result;
                break;
        }
        if (result == -1)
        {
            Back();
            return;
        }
        Request = null;
        PressedPicture = result;
        PressLeft = PressMs;
    }

    // the back ball of a choice
    private void Back()
    {
        switch (Stage)
        {
            case CreationStage.Race:
                Over(created: false);
                break;
            case CreationStage.Sex:
                Enter(CreationStage.Race);
                break;
            case CreationStage.Likeness:
                Enter(CreationStage.Sex);
                break;
            case CreationStage.Role:
                Enter(_rules.Tables.Likenesses(Member.Race, Member.Sex) > 1 ? CreationStage.Likeness : CreationStage.Sex);
                break;
        }
    }

    // after the press: the next section
    private void AfterPress()
    {
        switch (Stage)
        {
            case CreationStage.Race:
                Enter(CreationStage.Sex);
                break;
            case CreationStage.Sex:
                Enter(CreationStage.Likeness);
                break;
            case CreationStage.Likeness:
                Member.LikenessMark = 0;
                Enter(CreationStage.Role);
                break;
            case CreationStage.Role:
                Member.ModelPicture = 0;
                NewMember.SetPicture(Member);
                Enter(CreationStage.Abilities);
                break;
        }
    }

    private void AbilitiesDone(int result)
    {
        if (result == -1)
        {
            Enter(CreationStage.Role);
            return;
        }
        _rules.Grow(Member);
        Enter(CreationStage.FirstSpell);
    }

    // ChooseSpell_ twice: the first's back goes to the abilities, a back after a pick (0) starts the spells again
    private void SpellDone(int result)
    {
        if (Stage == CreationStage.FirstSpell)
        {
            Enter(result switch { -1 => CreationStage.Abilities, 0 => CreationStage.FirstSpell, _ => CreationStage.SecondSpell });
            return;
        }
        if (result != 1)
        {
            Enter(CreationStage.FirstSpell);
            return;
        }
        StartSkills();
    }

    private void StartSkills()
    {
        _picks = _rules.StartSkills(Member);
        _skillsBefore = [.. Member.SkillPoints];
        Enter(CreationStage.Skills);
    }

    // ChooseSkill_ once per pick, the last confirmed
    private void NextSkill()
    {
        Stage = CreationStage.Skills;
        if (_left <= 0)
        {
            Finish();
            return;
        }
        Make(new SkillChoice(Member, _left <= 1, _rules.Tables, _layout, _sounds, GameRules));
    }

    private void SkillDone(int result)
    {
        switch (result)
        {
            case -1 when _left == _picks:
                Enter(HasSpells ? CreationStage.FirstSpell : CreationStage.Abilities);
                break;
            case -1 or 0:
                Enter(CreationStage.Skills);
                break;
            default:
                _left--;
                NextSkill();
                break;
        }
    }

    private void Finish()
    {
        _rules.Finish(Member, _town);
        Enter(CreationStage.Name);
    }

    // orig: GetNewPCName_ (pccreate.c); sfxHandle[25] each time the name window opens
    private void AskName()
    {
        _sounds?.Play(InterfaceSounds.Ready);
        Make(new TextRequest($"{_texts.NamePrompt}~{_texts.NameHint}", "", NameLength, _requests, Member.Name, form: TextRequestForm.NewName));
    }

    // GetNewPCName_: the right button goes back; a name is raised and the member made; a blank name asks whether to delete the character
    private void Named(int answer)
    {
        if (answer == 0)
        {
            Enter(_picks > 0 ? CreationStage.Skills : HasSpells ? CreationStage.FirstSpell : CreationStage.Abilities);
            return;
        }
        if (Member.Name[0] == 0)
        {
            Make(new ButtonRequest(_texts.DeleteQuestion, _requests));
            return;
        }
        NpcReplyText.UpperCaseName(Member.Name);
        _rules.Complete(Member, Slot);
        Over(created: true);
    }

    // the blank name's question: yes leaves creation, no asks the name again
    private void BlankName(int answer)
    {
        if (answer == 1)
        {
            Over(created: false);
            return;
        }
        AskName();
    }

    private void Over(bool created)
    {
        Created = created;
        Request = null;
        Stage = CreationStage.Over;
    }
}
