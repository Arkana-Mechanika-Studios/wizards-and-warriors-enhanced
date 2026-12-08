using WW.Core.Items;

namespace WW.Core.Text;

/// <summary>The words of the item box's message after an invoked item taught something.</summary>
/// <param name="strings">The game's strings.</param>
/// <param name="spellName">A spell's name by its row in the spell table.</param>
// orig: InvokeTheItem_ (pcinvent.c); UpperLowerCaseName_ (pcinvent.c); abilstr 1100, skillstr 1800, epowerstr 2400, pccrstr 2700 + n
public sealed class TaughtLines(StringTable strings, Func<int, string> spellName)
{
    // pccrstr 2700 + n (the box's taught lines: 91 and 92, the spell line 19), sptypestr 2000 + n, skillstr 1800 + n; the invoke kinds of an item
    private const int AbilityNames = 1100, SkillNames = 1800, TraitNames = 2400, TaughtAgain = 2791, TaughtNew = 2792, TaughtSpell = 2719, SpellTypes = 2000, TeachesAbility = 1, TeachesSkill = 2, GivesTrait = 3;

    /// <summary>The item box's two lines after an item taught something: the name between stars, then what came of it.</summary>
    /// <param name="how">What was taught.</param>
    // orig: InvokeTheItem_ (pcinvent.c); UpperLowerCaseName_ (pcinvent.c)
    // "*%s*" of the ability's name, the skill's or trait's in capitals, or the spell's; then pccrstr 91 (an ability, a skill already practised) or 92,
    // a spell's "%s %s" of its school line (pccrstr 19 with sptypestr) and 92
    public (string First, string Second) Of(Teaching how)
    {
        var again = strings.Text(TaughtAgain);
        var learned = strings.Text(TaughtNew);
        return how.What switch
        {
            TeachesAbility => (Starred(strings.Text(AbilityNames + how.Number)), again),
            TeachesSkill => (Starred(TitleCase(strings.Text(SkillNames + how.Number))), how.Practised ? again : learned),
            GivesTrait => (Starred(TitleCase(strings.Text(TraitNames + how.Number))), learned),
            _ => (Starred(spellName(how.Row)), CFormat.Sprintf("%s %s", CFormat.Sprintf(strings.Text(TaughtSpell), strings.Text(SpellTypes + how.School)), learned)),
        };
    }

    private static string Starred(string name) => CFormat.Sprintf("*%s*", name);

    /// <summary>A name with the first letter of each word capital and the rest small (an apostrophe stays inside a word).</summary>
    // orig: UpperLowerCaseName_ (pcinvent.c)
    public static string TitleCase(string name)
    {
        var letters = name.ToCharArray();
        var start = true;
        for (var i = 0; i < letters.Length; i++)
        {
            var c = letters[i];
            var letter = c is >= 'A' and <= 'Z' or >= 'a' and <= 'z';
            if (start)
            {
                start = false;
                if (c is >= 'a' and <= 'z')
                {
                    letters[i] = (char)(c - 32);
                }
            }
            else if (letter)
            {
                letters[i] = char.ToLowerInvariant(c);
            }
            else if (c != '\'')
            {
                start = true;
            }
        }
        return new string(letters);
    }
}
