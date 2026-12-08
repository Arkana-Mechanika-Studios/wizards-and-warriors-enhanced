using System.Globalization;
using WW.Content.Saves;
using WW.Core.Characters;
using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Assets;
using WW.Runner.Walk;

namespace WW.Runner.Screens;

/// <summary>
/// The values of the inn's roster pictures, named by each roster element's key (<c>Roster@left,top</c>): its portrait
/// (or dead portrait), its name and two lines (the race and role, or where it is), the ghost over a member who is not at the inn, and the info bar's line
/// when the pointer is on it. Read only, after the frame.
/// </summary>
// orig: D6Roster_ (pccreate.c), RosterPCText_ (pccreate.c), D6_GhostDraw_ (menu.c)
public static class InnValues
{
    // pccrstr 2700 + n: the hover lines (23 dead, 24 stone, 25 in a town, 26 the morgue, 27 out, 59 add, 80 the party is out), the status lines (81, 82 out
    // on adventure; 83, 84 the temple morgue); clanstr 1300 + race, rolestr 1400 + role; townCall 8750 + town
    private const int Texts = 2700, Races = 1300, Roles = 1400, TownCalls = 8750;
    private const int DeadLine = 23, StoneLine = 24, InTownLine = 25, MorgueLine = 26, OutLine = 27, AddLine = 59, PartyOutLine = 80, OutOn = 81, Adventure = 82,
        Temple = 83, Morgue = 84;
    private const int Dead = 3;

    // the statuses D6Roster_ sets (RosterStatus): 0 alive, 1 dead, 2 stone, 3 in another town, 4 at the morgue, 5 out on an adventure
    private const int Alive = 0, Gone = 1, Stone = 2, ElsewhereStatus = 3, AtTheMorgue = 4, Out = 5;

    // orig: Deep6TownInn_ (pccreate.c)
    // the inn's text window (its name, shopstr[7]) and info bar lines: each ball's by its operation (exit, review, create, revert, pool, remove: pccrstr
    // 58, 57, 28, 29, 61, 60), the party's portraits' (88); none on nothing
    private static void Lines(Inn inn, StringTable s, Dictionary<string, string> texts)
    {
        const int InnName = 8857, Portraits = 88;
        var steered = inn.Party.Count > 0 ? inn.Party.Records[inn.Party.Steered]?.NameText ?? "" : "";
        texts["help"] = s.Text(InnName);
        foreach (var e in inn.Layout.Elements)
        {
            var key = $"{(InnCommand)e.Command}@{N(e.Area.Left)},{N(e.Area.Top)}.hover";
            var line = (InnCommand)e.Command switch
            {
                InnCommand.Member => s.Text(Texts + Portraits),
                InnCommand.Ball => (InnBall)e.Argument switch
                {
                    InnBall.Exit => s.Text(Texts + 58),
                    InnBall.Review => s.Text(Texts + 57),
                    InnBall.Create => s.Text(Texts + 28),
                    InnBall.Revert => s.Text(Texts + 29),
                    InnBall.Pool => CFormat.Sprintf(s.Text(Texts + 61), steered),
                    InnBall.Remove => CFormat.Sprintf(s.Text(Texts + 60), steered),
                    _ => "",
                },
                _ => "",
            };
            if (line.Length > 0)
            {
                texts[key] = line;
            }
        }
    }

    // D6_GhostDraw_'s colour as the captures show it (the palette word at gDefaultPal16 + 0x3E2E): one pixel in two of the frame's rectangle
    private static readonly (byte R, byte G, byte B) GhostColour = (139, 141, 139);

    /// <summary>The roster's values of the inn <paramref name="inn"/> over <paramref name="roster"/>.</summary>
    public static PanelValues Of(Inn inn, RosterFile roster, StringTable strings)
    {
        var texts = new Dictionary<string, string>();
        var pictures = new Dictionary<string, IReadOnlyList<PanelPicture>>();
        var images = new Dictionary<string, TextureImage>();
        foreach (var e in inn.Layout.Elements.Where(e => e.Command == (int)InnCommand.Roster))
        {
            var slot = e.Argument;
            var member = roster.Read(slot);
            var key = $"{nameof(InnCommand.Roster)}@{N(e.Area.Left)},{N(e.Area.Top)}";
            var status = inn.Status.Statuses[slot];
            var name = member.NameText;
            pictures[key + ".portrait"] = [member.Petrified >= Dead ? new PanelPicture("dead", WorldValues.DeadPortrait(member))
                : new PanelPicture("portrait", LevelLoader.PortraitOf(roster.RecordOf(member)))];
            texts[key + ".name"] = name.ToUpperInvariant();
            var (line1, line2) = status switch
            {
                Out => (strings.Text(Texts + OutOn), strings.Text(Texts + Adventure)),
                AtTheMorgue => (strings.Text(Texts + Temple), strings.Text(Texts + Morgue)),
                _ => (strings.Text(Races + member.Race), strings.Text(Roles + member.ClassCode)),
            };
            texts[key + ".line1"] = line1.ToUpperInvariant();
            texts[key + ".line2"] = line2.ToUpperInvariant();
            texts[key + ".hover"] = inn.Status.PartyOut ? strings.Text(Texts + PartyOutLine) : Hover(status, name, member, strings);
            if (roster.Values[slot] != Inn.AtTheInn || status == ElsewhereStatus)
            {
                images[$"{nameof(InnCommand.Roster)}:{N(slot)}.ghost"] = Ghost(e.Area.Right - e.Area.Left, e.Area.Bottom - e.Area.Top);
            }
        }
        Lines(inn, strings, texts);
        return new PanelValues { Texts = texts, Pictures = pictures, Images = images };
    }

    // the info bar's line for a roster member under the pointer
    // orig: RosterPCText_ (pccreate.c)
    // pcSelect below 0 (a party out: no member can be taken) gives line 80, else the status's line
    private static string Hover(int status, string name, PartyMember member, StringTable strings)
    {
        string Line(int n) => strings.Text(Texts + n);
        return status switch
        {
            Gone => Format(Line(DeadLine), name),
            Stone => Format(Line(StoneLine), name),
            ElsewhereStatus => Format(Line(InTownLine), name, strings.Text(TownCalls + member.HomeTown)),
            AtTheMorgue => Format(Line(MorgueLine), name),
            Out => Format(Line(OutLine), name),
            Alive => Format(Line(AddLine), name),
            _ => "",
        };
    }

    // the original's sprintf of "%s" in order
    private static string Format(string format, params string[] values)
    {
        var text = format;
        foreach (var value in values)
        {
            var at = text.IndexOf("%s", StringComparison.Ordinal);
            if (at < 0)
            {
                break;
            }
            text = text[..at] + value + text[(at + 2)..];
        }
        return text;
    }

    // the ghost: one pixel in two of the rectangle, in rows offset by one (a checkerboard), the rest see-through
    // orig: D6_GhostDraw_ (menu.c)
    private static TextureImage Ghost(int width, int height)
    {
        var rgba = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            for (var x = (y & 1); x < width; x += 2)
            {
                var at = ((y * width) + x) * 4;
                (rgba[at], rgba[at + 1], rgba[at + 2], rgba[at + 3]) = (GhostColour.R, GhostColour.G, GhostColour.B, 255);
            }
        }
        return new TextureImage(width, height, rgba);
    }

    private static string N(int value) => value.ToString(CultureInfo.InvariantCulture);
}
