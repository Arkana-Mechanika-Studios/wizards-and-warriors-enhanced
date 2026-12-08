using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.PartyMovement;

/// <summary>What the party's placing at a level's entry calls and does not own: the ground, the interiors, the room test, the object grid and the body's base.</summary>
// new: the boundary of AssignPartyCamera_ (d6spoke.c)
public interface IPartyEntrySeams
{
    /// <summary>The level's ground (<c>D6_AdjustBase_</c>).</summary>
    // new: the one service in place of the per-caller D6_AdjustBase_ seam
    IGround Ground { get; }

    /// <summary>The interior a place lies in (<c>bspListBSP[InBSPArea_]</c>), 0 outdoors.</summary>
    // orig: InBSPArea_ (collisio.c) seam
    int InteriorAt(Vec3 at);

    /// <summary>A body of the margin has room at the place, in the interior.</summary>
    // orig: ObjectSpaceOK_ (genenc.c) seam; C#: ObjectSpace.IsFree
    bool SpaceFree(Vec3 at, float margin, int interior);

    /// <summary>The member's model's collision lift (model +0x6A0).</summary>
    float ModelLift(int member);

    /// <summary>The member's body is taken out of the object grid at its place now.</summary>
    // orig: RemOList_ (olist.c) seam
    void Unfile(int member);

    /// <summary>The member's body is filed in the object grid at its new place and its collision base set from it.</summary>
    // orig: AddOList_ (olist.c), GraphObj_CalcCollBase_ (graphobj.c) seam
    void Refile(int member);
}

/// <summary>
/// The party as it enters a level from the town: each member joins a marching row (<see cref="Group"/>), the members are set around the entry (<see cref="PlaceAroundEntry"/>),
/// and each row's first member leads it (<see cref="LeadRow"/>, <see cref="Lead"/>).
/// </summary>
// orig: PCPartyGroup_ (monster.c), AssignPartyCamera_, AssignPartyFollow_, AssignBannerFollowLeader_ (d6spoke.c)
// as the original behaves
// tests: fq_cs_specs_replay3 (PCPartyGroup_, AssignPartyCamera_), PartyEntryTests
public static class PartyEntry
{
    private const byte NoRow = 6;
    private const int Rows = 6;
    private const float FirstRadius = 1280f;            //: the ring's centre is this far behind the entry, the first ring this far around it
    private const int RadiusStep = 0x400, LastRadius = 0x2800;
    private const float Margin = 512f;
    private const int AngleMask = 0x3FF, HalfTurn = 0x200;
    // the six headings off the entry's that a member is tried at, in order
    // orig: _partyDir (d6spoke.c)
    private static ReadOnlySpan<int> Directions => [0, 170, -170, 340, -340, 512];

    /// <summary>
    /// A member joins a row: the row of the first member of the party in play with the same player, else the first row no member in play holds; it follows that
    /// row's member, or itself. With every row held it keeps its own slot's row (the original warns).
    /// </summary>
    // orig: PCPartyGroup_ (monster.c); as the original behaves: the member's row is 6 while the rows are searched, so it never finds itself
    public static void Group(int member, IReadOnlyList<int> party, CreatureTable creatures, int[] follow)
    {
        var c = creatures[member];
        c.Group = NoRow;
        foreach (var other in party)
        {
            if (other != member && creatures[other].Player == c.Player && creatures[other].InUse != 0)
            {
                follow[member] = other;
                c.Group = creatures[other].Group;
                return;
            }
        }
        for (byte row = 0; row < Rows; row++)
        {
            if (!party.Any(p => creatures[p].InUse != 0 && creatures[p].Group == row))
            {
                c.Group = row;
                follow[member] = member;
                return;
            }
        }
        // C: D6Debug_ "banners all full"; the row is the slot's number
        follow[member] = member;
        c.Group = (byte)member;
    }

    /// <summary>The member leads its row: every member of the row follows it, and it is the row's banner leader.</summary>
    // orig: AssignPartyFollow_ (d6spoke.c)
    public static void Lead(int leader, IReadOnlyList<int> party, CreatureTable creatures, int[] follow, int[] bannerLeader)
    {
        var row = creatures[leader].Group;
        foreach (var m in party)
        {
            if (creatures[m].Group == row)
            {
                follow[m] = leader;
            }
        }
        bannerLeader[row] = leader;
    }

    /// <summary>A row's first member in the party's order leads it; a row no member holds is left.</summary>
    // orig: AssignBannerFollowLeader_ (d6spoke.c)
    public static void LeadRow(int row, IReadOnlyList<int> party, CreatureTable creatures, int[] follow, int[] bannerLeader)
    {
        foreach (var m in party)
        {
            if (creatures[m].Group == row)
            {
                Lead(m, party, creatures, follow, bannerLeader);
                return;
            }
        }
    }

    /// <summary>
    /// The player's members are set around the entry, in the party's order: each at the first of six headings off the entry's, on a ring around a point 1,280 units
    /// behind it, where a body of 512 has room at the head's height; the ring widens by 1,024 when no heading has room (and stays wide for the next member). A member
    /// set down stands on the ground, faces the entry's way, and its view and walk goal follow. False when a member found no room within 10,240 (the original stops).
    /// </summary>
    // orig: AssignPartyCamera_ (d6spoke.c); as the original behaves. GetEntryPosition_ has given the entry (TownGates.Place)
    public static bool PlaceAroundEntry(int player, Screens.EntryPlace entry, IReadOnlyList<int> party, CreatureTable creatures, Vec3[] cameraRotation, TrigTables trig,
        IPartyEntrySeams seams)
    {
        var behind = (entry.Direction + HalfTurn) & AngleMask;
        // C: the centre is summed in the FPU from the entry's integers and rounded to floats once
        var centreX = (float)(entry.X + (double)FirstRadius * trig.Sine(behind));
        var centreZ = (float)(entry.Z + (double)FirstRadius * trig.Cosine(behind));
        var height = (float)entry.Y;
        var radius = (int)FirstRadius;
        foreach (var member in party)
        {
            if (creatures[member].Player != player)
            {
                continue;
            }
            var placed = false;
            do
            {
                for (var i = 0; i < Directions.Length && !placed; i++)
                {
                    var heading = (entry.Direction - Directions[i]) & AngleMask;
                    var at = new Vec3((float)(centreX + (double)radius * trig.Sine(heading)), height, (float)(centreZ + (double)radius * trig.Cosine(heading)));
                    at = seams.Ground.AdjustBase(at, 0f);
                    var interior = seams.InteriorAt(at);
                    var head = at with { Y = (float)((double)at.Y + seams.ModelLift(member)) };
                    if (seams.SpaceFree(head, Margin, interior))
                    {
                        SetDown(member, at, entry.Direction, creatures[member], cameraRotation, seams);
                        placed = true;
                    }
                }
                if (!placed)
                {
                    radius += RadiusStep;
                }
            }
            while (radius < LastRadius && !placed);
            if (!placed)
            {
                // C: D6Err_ "DEEP6: Unable to assign party camera": the original stops the game
                return false;
            }
        }
        return true;
    }

    // the member taken out of the grid, set at the place on the ground facing the entry's way, filed again; its view turned the same way; its walk goal at its head
    private static void SetDown(int member, Vec3 at, int direction, Creature c, Vec3[] cameraRotation, IPartyEntrySeams seams)
    {
        seams.Unfile(member);
        c.Position = seams.Ground.AdjustBase(at, 0f);
        c.Angles = new Vec3(0f, direction, 0f);
        CreatureMotion.UpdateMatrix(c);
        cameraRotation[member] = new Vec3(0f, direction, 0f);
        seams.Refile(member);
        c.WalkGoal = c.Position with { Y = (float)((double)seams.ModelLift(member) + c.Position.Y) };
    }
}
