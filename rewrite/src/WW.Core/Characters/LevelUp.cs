using WW.Core.Items;
using WW.Core.Sound;

namespace WW.Core.Characters;

/// <summary>The level-up's screens and the player's choices: what the level-up sequence calls that is not a rule.</summary>
// new: the seams of LevelUp, by the original callees each stands for (the screens draw, the dialogs let the player spend points)
public interface ILevelUpSeams
{
    /// <summary>The member leaves its other shape for the level-up (its form: the word at pc +0x2762).</summary>
    // orig: ReversePolymorph_ (combat.c) seam: the shape
    void LeaveShape(PartyMember member, int form);

    /// <summary>The member takes its other shape again.</summary>
    // orig: ApplyPolymorph_ (combat.c) seam: the shape
    void TakeShape(PartyMember member, int form);

    /// <summary>The level-up begins: the plain pointer, the special-pointer mode, the shop's delete flag set aside.</summary>
    // orig: UseMousePointer_, _gSpecialPointer, _pcDeleteFlag seam: the screen
    void Begin();

    /// <summary>A new level is shown (its number).</summary>
    // orig: ClearInfoBarLine_, ClearTextWindow_, PCLevelUpDelay_, PCLevelUpBuild_, sprintf_, DisplayTextAlign3_ seam: the screen
    // its sound is Rise's
    void ShowLevel(PartyMember member, int level);

    /// <summary>The hit points' gain is shown.</summary>
    // orig: PCLevelUpBuild_, Audio__WavePlay_, PCLevelUpDelay_ seam: the screen
    void ShowHitPoints(PartyMember member);

    /// <summary>The player spends ability points (more than 0).</summary>
    // orig: PCLevelUpBuild_, sprintf_, DisplayTextAlign3_, Audio__WavePlay_, PCLevelUpDelay_, ButtABReq_ (pccreate.c) seam: the dialog
    // _gABPnts is its input
    void ChooseAbilities(PartyMember member, int points);

    /// <summary>The player picks skills, the given number of times.</summary>
    // orig: PCLevelUpBuild_, Audio__WavePlay_, sprintf_, ChooseSkill_ (pccreate.c), ClearTextWindow_ seam: the dialog
    void ChooseSkills(PartyMember member, int picks);

    /// <summary>The player picks spells, the level per school given (some school above 0).</summary>
    // orig: LoadSpellPage_, PCLevelUpBuild_, Audio__WavePlay_, ChooseSpell_ (pccreate.c), ClearTextWindow_ seam: the dialog
    void ChooseSpells(PartyMember member, int[] gains);

    /// <summary>The levels are done: the text window cleared, the spell page unloaded when the level-up loaded it.</summary>
    // orig: ClearTextWindow_, UnloadSpellPage_, _spellPageLoaded seam: the screen
    void Finish();

    /// <summary>The level-up ends: the shop's delete flag back, the shop refreshed.</summary>
    // orig: _pcDeleteFlag, InitShopOp_, RefreshShopBalls_ seam: the screen
    void End();

    /// <summary>On the network's status screen the member's creature takes the record again (its air too) and the network is told.</summary>
    // orig: LoadPCToMonster_ (monster.c), GetMaxAirSupply_, GetCurrAirSupply_ (pccreate.c)
    // orig: NetMsg_PCUPDATE_ seam: the creature's copy
    void CopyToCreature(int member);
}

/// <summary>Where a level-up waits for its screen: after the new level is shown, the hit points' gain, the ability points' offer, the skills' and the spells'.</summary>
// orig: PCLevelUp_ (pccreate.c); its PCLevelUpDelay_ calls and its dialogs (ButtABReq_, ChooseSkill_, ChooseSpell_)
public enum LevelUpPause
{
    /// <summary>The new level shown ("You Made 2nd Level!").</summary>
    Level,
    /// <summary>The hit points' gain shown.</summary>
    HitPoints,
    /// <summary>The ability points offered: their dialog.</summary>
    Abilities,
    /// <summary>The skills to pick: one dialog a pick.</summary>
    Skills,
    /// <summary>The spells to pick: their dialog.</summary>
    Spells,
}

/// <summary>
/// A member's level-up, once its experience reaches a higher level (not while petrified): level by level the member gains a level, hit points, ability
/// points (by trait and two draws on its +0xF0 word), skills and spells to pick, its ratings, ramp time and resistances again, and its fatigue limit,
/// stamina and capacity; then it is dressed again.
/// </summary>
// orig: PCLevelUp_ (pccreate.c); as the original behaves; tests: WW.FunctionTests CharacterAdapters
public sealed class LevelUp(Levels levels, Equipment equipment, GameRandom random, ILevelSeams levelSeams, ILevelUpSeams seams,
    SoundCues? sounds = null)
{
    private const int MostPractisedSkills = 20, MostAbility = 18;
    private const int StatusNetwork = 1;

    /// <summary>The ability points the last level offered (<c>gABPnts</c>), the dialog's input.</summary>
    public int AbilityPoints;

    /// <summary>The member rises to the level its experience reaches, each screen's call answered at once by the seams.</summary>
    // orig: PCLevelUp_ (pccreate.c)
    public void Rise(PartyMember member, int memberNumber)
    {
        foreach (var _ in Steps(member, memberNumber))
        {
        }
    }

    /// <summary>
    /// The level-up as steps: each pause follows a screen's call (the new level shown, the hit points, the ability points' dialog, the skills', the
    /// spells'), where a screen waits or its dialog runs before the next step; the rules between are <see cref="Rise"/>'s.
    /// </summary>
    // orig: PCLevelUp_ (pccreate.c)
    // as the original behaves; C: gStatusPCIdx is the member's number; the word at +0xF0 is drawn against and spent (meaning UNCERTAIN)
    public IEnumerable<LevelUpPause> Steps(PartyMember member, int memberNumber)
    {
        if (member.Petrified != 0)
        {
            yield break;
        }
        var reached = levels.ReachedLevel(member, false);
        if (member.Level >= reached)
        {
            yield break;
        }
        var shaped = false;
        if (member.WisdomTest != 0)
        {
            seams.LeaveShape(member, member.WisdomTest);
            shaped = true;
        }
        seams.Begin();
        var classLevel = CharacterSheet.ClassLevel(member, 0);
        while (member.Level < reached)
        {
            member.Level++;
            // orig: PCLevelUp_ (pccreate.c); sfxHandle[25] when a new level is shown
            sounds?.Play(InterfaceSounds.Ready);
            seams.ShowLevel(member, member.Level);
            yield return LevelUpPause.Level;
            member.TrainingsTaken = 0;
            levels.GainHitPoints(member, memberNumber);
            // orig: PCLevelUp_ (pccreate.c); sfxHandle[25] when the hit points' gain is shown
            sounds?.Play(InterfaceSounds.Ready);
            seams.ShowHitPoints(member);
            yield return LevelUpPause.HitPoints;
            AbilityPoints = AbilityPointsOf(member, classLevel);
            if (AbilityPoints > 0)
            {
                // orig: PCLevelUp_ (pccreate.c); sfxHandle[25] when the ability points are offered
                sounds?.Play(InterfaceSounds.Ready);
                seams.ChooseAbilities(member, AbilityPoints);
                yield return LevelUpPause.Abilities;
            }
            var picks = member.Level - 1 < member.Abilities[1] / 4 ? member.Level - 1 : member.Abilities[1] / 4;
            if (picks < 1 || member.Level < classLevel)
            {
                picks = 1;
            }
            // orig: PCLevelUp_ (pccreate.c); sfxHandle[25] before each skill pick
            for (var pick = 0; pick < picks; pick++)
            {
                sounds?.Play(InterfaceSounds.Ready);
            }
            seams.ChooseSkills(member, picks);
            yield return LevelUpPause.Skills;
            var gains = new int[6];
            var schools = levels.SpellGains(member, gains);
            Focus(member, schools);
            if (schools != 0)
            {
                // orig: PCLevelUp_ (pccreate.c); sfxHandle[25] when the spells are offered
                sounds?.Play(InterfaceSounds.Ready);
                seams.ChooseSpells(member, gains);
                yield return LevelUpPause.Spells;
            }
            Equipment.SetRatings(member);
            Levels.SetRampTime(member);
            levels.SetClanResistances(member);
            Derive(member, classLevel);
        }
        if (shaped && member.WisdomTest != 0)
        {
            seams.TakeShape(member, member.WisdomTest);
        }
        seams.Finish();
        equipment.Wear(member);
        if (levelSeams.StatusFlag == StatusNetwork)
        {
            seams.CopyToCreature(memberNumber);
        }
        seams.End();
    }

    // one point; one more for the gifted, a draw of 0 or 1 more for the lucky; a draw below the +0xF0 word plus 25 spends 10 to 19 of it for one more, and a
    // draw below 200 against it 5 to 9 for another; below the class level only the first of these draws counts (from 0) with a gifted quarter chance;
    // at most what the abilities lack of 18
    private int AbilityPointsOf(PartyMember member, int classLevel)
    {
        var points = 1;
        if (member.HasTrait(Trait.HeroicLegacy))
        {
            points++;
        }
        else if (member.HasTrait(Trait.LuckyCharm))
        {
            points += random.Next(2);
        }
        if (random.Next(100) < member.Willpower + 25)
        {
            Spend(member, random.Next(10) + 10);
            points++;
        }
        if (random.Next(200) < member.Willpower)
        {
            Spend(member, random.Next(5) + 5);
            points++;
        }
        if (member.Level < classLevel)
        {
            points = 0;
            if (random.Next(100) < member.Willpower)
            {
                Spend(member, random.Next(10) + 10);
                points++;
            }
            if (member.HasTrait(Trait.HeroicLegacy) && random.Next(100) < 25)
            {
                points++;
            }
        }
        var lack = member.Abilities.Where(a => a < MostAbility).Sum(a => MostAbility - a);
        return points < lack ? points : lack;
    }

    private static void Spend(PartyMember member, int amount)
    {
        member.Willpower -= (short)amount;
        if (member.Willpower < 0)
        {
            member.Willpower = 0;
        }
    }

    // the focus skill (11) gains four times ability 6 while below the schools gained, unless 20 skills are practised and it has none; a quarter more ... with spell study, ability 6 once more
    private static void Focus(PartyMember member, int schools)
    {
        var practised = Enumerable.Range(1, PartyMember.SkillCount - 1).Count(s => member.SkillPoints[s] > 0);
        if (member.SkillLevel(Skill.Sorcery) >= schools || (practised >= MostPractisedSkills && member.SkillPoints[(int)Skill.Sorcery] <= 0))
        {
            return;
        }
        member.SkillPoints[(int)Skill.Sorcery] += (short)(4 * member.Abilities[6]);
        if (member.HasTrait(Trait.QuickLearner))
        {
            member.SkillPoints[(int)Skill.Sorcery] += member.Abilities[6];
        }
    }

    // the fatigue limit, the stamina (with the climbing practice, at most 3000, by hundreds) and the capacity from the abilities, the size and the class level
    // C: every division is signed toward 0; the capacity is twice (10 * strength * size) / 32
    private static void Derive(PartyMember member, int classLevel)
    {
        var a = member.Abilities;
        member.FatigueLimit = (short)(2 * a[5] + 100 + 2 * a[6] + a[4] + a[0] - member.BodySize / 10 + 10 * classLevel);
        member.Stamina = (5 * a[4] + 2 * a[0] + 500 + a[5] + a[6] + member.FatigueLimit - member.BodySize) / 10;
        var climbing = member.SkillPoints[(int)Skill.Athletics];
        member.Stamina += (climbing > 3000 ? 3000 : climbing) / 100;
        member.Capacity = (short)(2 * (10 * a[0] * member.BodySize / 32));
    }
}
