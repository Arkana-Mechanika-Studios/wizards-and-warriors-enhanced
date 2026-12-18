using WW.Content.Models;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

// new: measure model-space poses before either renderer converts them to triangles.
public sealed class PartyActionTests
{
    [Theory]
    [MemberData(nameof(PartyMotionTests.Bodies), MemberType = typeof(PartyMotionTests))]
    public void TheFullActionSetMovesAndSettlesOnTheGround(string body)
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: action checks need the game copy");
            return;
        }
        var files = new FolderGameFiles(folder);
        var name = $"models/pc/{body}.mdl";
        var model = ModelReader.Parse(files.Read(name));
        var motion = new PartyMotion(files);
        var height = model.Height(0);
        MemberPose Pose(int f) => Assert.IsType<MemberPose>(motion.Find(name, model, f));

        // A late join can see the down frame before seeing the fall.
        var down = Pose(216);
        foreach (var clip in PartyClip.All.Where(c => !c.Travel))
        {
            var range = model.Animations[clip.Sequence];
            var previous = Pose(range.First);
            for (int f = range.First; f <= range.Last; f++)
            {
                var current = Pose(f);
                var move = model.Parts[0].Frames[f].RootMotion;
                Assert.Equal(move.X, current.Offset.X);
                Assert.Equal(move.Z, current.Offset.Z);
                Assert.Equal(model.Parts[0].VertexCount, current.Vertices.Count);
                if (f != range.First)
                {
                    Assert.False(previous.Vertices.SequenceEqual(current.Vertices), $"{body} repeated frame {f}.");
                }
                if (!clip.HasSource(body.ToLowerInvariant()))
                {
                    var floor = current.Vertices.Min(p => p.Y) + current.Offset.Y;
                    Assert.InRange(floor / height, -0.001f, 0.06f);
                }
                previous = current;
            }
        }

        Assert.Same(down, Pose(216));
        var last = Pose(215);
        Assert.InRange(Top(down) / height, 0.08f, 0.52f);
        Assert.InRange(Math.Abs(Top(down) - Top(last)) / height, 0, 0.12f);
        Assert.True(Top(Pose(187)) > height * 0.75f);
        Assert.True(Top(Pose(172)) > height * 0.65f);
        Assert.True(Top(Pose(572)) > height * 0.80f);
        Assert.Null(motion.Find(name, model, 217));
        Assert.Null(motion.Find(name, model, 0));
        Assert.Null(motion.Find(name, model, 319));
        CheckKick(model, Pose(519));
        CheckKick(model, Pose(542));
    }

    private static float Top(MemberPose pose) => pose.Vertices.Max(v => v.Y) + pose.Offset.Y;

    private static void CheckKick(Model model, MemberPose pose)
    {
        var idle = model.Parts[0].Frames[0].Vertices!;
        var height = model.Height(0);
        var floor = Enumerable.Range(0, idle.Count).Where(i => idle[i].Y < 0.065f * height)
            .Select(i => pose.Vertices[i].Y + pose.Offset.Y).ToArray();
        Assert.True(floor.Max() - floor.Min() > 0.18f * height, "The kick did not lift the boot or hem.");
    }

    [Fact]
    public void FittedClipsNeverReplaceAMissingVerifiedSource()
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: action checks need the game copy");
            return;
        }
        var files = new FolderGameFiles(folder);
        foreach (var (body, source) in new[] { ("hm", "samurai"), ("hfrobe", "EvilQueen"), ("dmrobe", "ardebrin") })
        {
            var file = $"models/pc/{body}.mdl";
            var model = ModelReader.Parse(files.Read(file));
            var match = ModelReader.Parse(files.Read($"models/monster/{source}.mdl"));
            var exact = PartyMotion.Recover(model, match);
            var fitted = new MemberPose?[model.FrameCount];
            var rig = PartyRig.Create(file, model)!;
            foreach (var clip in PartyClip.All)
            {
                rig.Fill(clip.First, fitted);
                for (var f = clip.First; f <= clip.Last; f++)
                {
                    Assert.Equal(clip.HasSource(body), exact[f] is not null);
                    Assert.NotEqual(exact[f] is null, fitted[f] is null);
                }
            }
        }
    }

    [Fact]
    public void AFailedLastFrameRejectsTheCastButLeavesTheOtherClipsAvailableOnDemand()
    {
        if (TestSettings.GameFolder() is not { } folder)
        {
            TestSettings.NotRun("NOT RUN: action checks need the game copy");
            return;
        }
        const string file = "models/pc/hf.mdl";
        var files = new FolderGameFiles(folder);
        var model = ModelReader.Parse(files.Read(file));
        var tracks = model.Attachments.ToArray();
        var frames = tracks[14].Frames.ToArray();
        frames[581] = default;
        tracks[14] = new Attachment(frames);
        var rig = PartyRig.Create(file, model with { Attachments = tracks })!;
        var poses = new MemberPose?[model.FrameCount];
        rig.Fill(572, poses);
        Assert.All(poses, Assert.Null);
        rig.Fill(585, poses);
        Assert.Equal(18, poses.Count(p => p is not null));
        Assert.NotNull(poses[582]);
        Assert.NotNull(poses[599]);
        Assert.Null(poses[600]);
    }
}
