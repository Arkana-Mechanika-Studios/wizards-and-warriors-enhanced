using WW.Core.Characters;
using WW.Core.Composition;
using WW.Core.Creatures;
using WW.Core.PartyMovement;
using WW.Core.Physics;
using Xunit;

namespace WW.Core.Tests;

public sealed class ChestAndLandingTests
{
    [Fact]
    public void AnInactiveTrapLeavesTheClickForOrdinaryInspection()
    {
        var handled = ChestActions.Process(false, WalkClicks.SpellReadyMode, 1, new PartyMember(), [], [],
            _ => throw new InvalidOperationException(), _ => throw new InvalidOperationException(), () => throw new InvalidOperationException());
        Assert.False(handled);
    }

    [Fact]
    public void LandingSkipsBlockedAndOccupiedCandidatesBeforeRefiling()
    {
        var table = new CreatureTable();
        table[9].Position = new(0, 50, 0);
        var places = new Places();
        var candidates = new List<Vec3>();
        ClipResult Clip(Vec3 from, Vec3 to)
        {
            candidates.Add(to);
            return new ClipResult(candidates.Count == 1 ? 8 : 0, to with { X = to.X + 12 }, 0, 0, 0, 0, default, default);
        }
        var landing = new RiderLanding(table, places, Clip, TrigTables.Game);
        Assert.False(landing.Blocked(9, 1, 255, 256, 96));
        Assert.Equal(3, candidates.Count);
        Assert.All(candidates, p => Assert.Equal(57f, p.Y));
        Assert.Equal(2, places.Checked.Count);
        Assert.Equal(candidates[2].X + 12, places.Checked[1].X);
        Assert.Equal(candidates[2] with { Y = 50f }, table[1].Position);
        Assert.Equal(new[] { -1, 1 }, places.Filed);
        Assert.Equal(4, places.Grounded);
    }

    private sealed class Places : IPartyEntrySeams, IGround
    {
        public IGround Ground => this;
        public List<Vec3> Checked { get; } = [];
        public List<int> Filed { get; } = [];
        public int Grounded { get; private set; }

        public Vec3 AdjustBase(Vec3 at, float lift)
        {
            Grounded++;
            Assert.Equal(96f, lift);
            return at with { Y = 2 };
        }

        public int InteriorAt(Vec3 at) => 4;
        public float ModelLift(int member) => 7;
        public void Unfile(int member) => Filed.Add(-member);
        public void Refile(int member) => Filed.Add(member);

        public bool SpaceFree(Vec3 at, float margin, int interior)
        {
            Assert.Equal((512f, 4), (margin, interior));
            Checked.Add(at);
            return Checked.Count == 2;
        }
    }
}
