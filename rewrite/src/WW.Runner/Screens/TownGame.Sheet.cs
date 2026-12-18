using WW.Core.Screens;

namespace WW.Runner.Screens;

// new: TownGame's hub sheet: its journal's set-up and Call of Home's return trip (Fixed, 76), apart from TownGame.cs
public sealed partial class TownGame
{
    // new: a player can leave before the sheet or shop closes. Checkpoint completed transactions
    // without advancing the screen or confirming the next purchase on the player's behalf.
    internal void CheckpointInventory()
    {
        if (LegacySessionRules)
        {
            return;
        }
        var inventory = Sheet?.Sheet.Current as InventoryBook;
        if (inventory is not null || Building is not null)
        {
            inventory?.ReturnHeldItem();
            TownReturn.SaveLocalParty(Roster, Party);
        }
    }

    // the journal's set-up over the working files; Fixed (8.9): the experience page's pages by the member's classes
    private JournalSetup JournalSetupOf() => JournalSource.Setup(Files, () => Folder, Strings, slot => Party.Records[slot]?.RosterSlot ?? -1) with
    {
        ExperiencePages = slot => Party.Records[slot] is { } record ? JournalClasses.Pages(record, Rules()) : 1,
        Words = JournalWords,
    };

    /// <summary>A language pack's words the journal's entries are laid out in (the host's, with a pack); null: the English, as the original.</summary>
    public Func<string, bool, int, IReadOnlyList<string>>? JournalWords { get; set; }

    /// <summary>Call of Home cast in the town (Fixed, 76): the level and place the party goes back to; null while it is in the town.</summary>
    public Core.RuleSets.HomeReturn? ReturnTrip { get; private set; }

    /// <inheritdoc/>
    // orig: Deep6Town_ (townhub.c); its portrait's right click and its sheet ball: PCStatusSwitchBox_ over the town's party
    // Fixed (76): a member that readied Call of Home in its spell book takes the party back to where the last Call of Home called it from (TakeReturnTrip)
    public void MemberSheet(int member)
    {
        TownSheet? opened = null;
        OpenSheet(member, fromInn: false, () =>
        {
            if (opened is null || !TakeReturnTrip(opened))
            {
                OpenHub(Town);
            }
        });
        opened = _sheet;
    }

    /// <summary>
    /// Call of Home's return trip (Fixed, 76; our addition): a member of the town's party readied Call of Home (the spell row of id 49) in the hub's sheet, a
    /// Call of Home took the party from a level whose files are here, and the member has the spell's mana: the mana is spent, the place is used up and the party
    /// leaves for it (<see cref="ReturnTrip"/>). Otherwise the spell stays readied, as the original's town leaves it.
    /// </summary>
    // new: not in the original, whose Call of Home keeps the place (gPortalHome, gPortalHRet) and never reads it (planned.md, "Call of Home remembers where you were")
    private bool TakeReturnTrip(TownSheet sheet)
    {
        const int CallOfHome = 49;
        if (!Rules().IsOn(Core.RuleSets.RuleSwitches.CallOfHomeReturns) || Folder.Extras.HomeReturn is not { } trip || !CanEnter(trip.Spoke))
        {
            return false;
        }
        var rows = _content.SpellRows;
        for (var m = 0; m < TownParty.Size; m++)
        {
            var spell = sheet.Creature(m).CurrentSpell;
            if (spell < 0 || spell >= rows.Count || rows[spell].Id != CallOfHome || Party.Records[m] is not { } caster)
            {
                continue;
            }
            var row = rows[spell];
            if (caster.Mana[row.School] < row.ManaCost)
            {
                return false;
            }
            caster.Mana[row.School] -= row.ManaCost;
            Folder.Extras.HomeReturn = null;
            _hub = null;
            ReturnTrip = trip;
            return true;
        }
        return false;
    }
}
