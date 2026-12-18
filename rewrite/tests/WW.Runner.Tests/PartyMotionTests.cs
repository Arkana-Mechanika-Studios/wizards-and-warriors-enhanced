using WW.Content.Models;
using WW.Core.Creatures;
using WW.HostApi;
using WW.Runner.Assets;
using WW.TestSupport;

namespace WW.Runner.Tests;

// new: check the poses used to build both the software batches and GPU cache entries.
public sealed class PartyMotionTests
{
    private const string Human = "models/pc/HM.mdl";
    private const string Source = "models/monster/samurai.mdl";
    private static SceneObject Member(int frame) => new(new SceneObjectId(0), SceneObjectKind.Creature, 0,
        default, default, frame, 0, true, 31, 0, SceneObjectId.None, -1);

    public static IEnumerable<object[]> Bodies()
    {
        foreach (var body in "DF DM EF EM GF GM HF HM KF KM LM PF PM RM WF WM".Split(' '))
        {
            yield return [body];
            yield return [body + "robe"];
        }
        yield return ["OM"];
    }

    [Theory]
    [MemberData(nameof(Bodies))]
    public void EveryPartyBodyWalksAndRunsWithoutReplacingStoredFrames(string body)
    {
        var name = $"models/pc/{body}.mdl";
        const int expected = 386; // 36 movement frames and 350 action frames
        if (Files() is not { } files)
        {
            return;
        }
        var assets = SceneAssets.ForMultiplayer(files);
        var mesh = assets.Model(name)!;
        var model = mesh.Model;
        var names = new[] { name };
        var added = 0;
        for (var frame = 0; frame < model.FrameCount; frame++)
        {
            var motion = assets.MemberMotion(Member(frame), 1, names);
            var key = assets.GeometryFrame(name, frame, member: true);
            if (motion is null)
            {
                Assert.Equal(mesh.GeometryFrame(frame), key);
                continue;
            }
            added++;
            Assert.Equal(frame, key);
            Assert.False(model.StoredFrames![frame]);
            Assert.Null(model.Parts[0].Frames[frame].Vertices);
            Assert.NotEqual(frame, assets.GeometryFrame(name, frame));
        }
        Assert.Equal(expected, added);
        Assert.Equal(19, assets.GeometryFrame(name, 123, member: true)); // first gap after the walk
        CheckStride(assets, name, model, AnimationChoices.Walk);
        CheckStride(assets, name, model, AnimationChoices.Run);
    }

    private static void CheckStride(SceneAssets assets, string name, Model model, int clip)
    {
        // Track boot or hem corners in the idle mesh. The mesh batches stay in the same order.
        var idle = assets.PosedModel(name, 0).SelectMany(b => b.Vertices).ToArray();
        var soles = Enumerable.Range(0, idle.Length / MeshBatch.Stride).Select(i => i * MeshBatch.Stride)
            .Where(i => idle[i + 1] < 70).ToArray();
        var range = model.Animations[clip];
        var waist = model.Attachments[11].Frames[0].Translation.Y;
        // The original robed dwarf hem dips 4.62% below the floor at frame 109.
        var minimum = name == "models/pc/DMrobe.mdl" && clip == AnimationChoices.Walk ? -0.047f : -0.035f;
        var gaps = new List<double>();
        var poses = new List<float[]>();
        for (int f = range.First; f <= range.Last; f++)
        {
            var move = assets.MemberMotion(Member(f), 1, [name])!.Value;
            Assert.Equal(0f, move.Z);
            var batches = assets.PosedModel(name, f, 0, 0, keep: true, member: true);
            Assert.DoesNotContain(batches, b => b.Texture.Width <= 0 || b.Texture.Height <= 0);
            var xyz = batches.SelectMany(b => b.Vertices).ToArray();
            Assert.NotEmpty(xyz);
            var ground = soles.Min(i => xyz[i + 1]) + move.Y;
            Assert.InRange(ground / waist, minimum, clip == AnimationChoices.Walk ? 0.1f : 0.3f);
            Assert.DoesNotContain(poses, p => p.SequenceEqual(xyz));
            poses.Add(xyz);
            Assert.Same(batches, assets.PosedModel(name, f, 0, 0, keep: false, member: true));
            double Boot(bool right) => soles.Where(i => (idle[i] > 0) == right).Average(i => xyz[i + 2]);
            gaps.Add(Boot(true) - Boot(false));
        }
        Assert.True(gaps.Min() < -100 && gaps.Max() > 100, $"{name} feet did not pass each other.");
    }

    [Fact]
    public void ANewRigOrAnIncompleteTrackCannotProduceAPartialStep()
    {
        if (Files() is not { } files)
        {
            return;
        }
        const string file = "models/pc/hf.mdl";
        var model = ModelReader.Parse(files.Read(file));
        Assert.Null(PartyRig.Create("models/pc/custom.mdl", model));
        Assert.Null(PartyRig.Create("models/pc/ef.mdl", model));
        Assert.Null(PartyRig.Create(file, model with { Attachments = [] }));
        var attachments = model.Attachments.ToArray();
        var frames = attachments[14].Frames.ToArray();
        frames[122] = default;
        attachments[14] = new Attachment(frames);
        var poses = new MemberPose?[model.FrameCount];
        var rig = PartyRig.Create(file, model with { Attachments = attachments })!;
        rig.Fill(103, poses);
        rig.Fill(139, poses);
        Assert.All(poses.Skip(103).Take(20), Assert.Null);
        Assert.NotNull(poses[139]);

        var part = model.Parts[0];
        var changed = part.Frames.ToArray();
        changed[154] = part.Frames[0];
        poses = new MemberPose?[model.FrameCount];
        rig = PartyRig.Create(file, model with { Parts = [part with { Frames = changed }] })!;
        rig.Fill(139, poses);
        rig.Fill(103, poses);
        Assert.All(poses.Skip(139).Take(16), Assert.Null);
        Assert.NotNull(poses[103]);
    }

    [Fact]
    public void TheSameBodyInDifferentCostumesSharesTheRigAndKeepsItsOwnHands()
    {
        if (Files() is not { } files)
        {
            return;
        }
        const string file = "models/pc/hf.mdl";
        var model = ModelReader.Parse(files.Read(file));
        var motion = new PartyMotion(files);
        var idle = model.Parts[0].Frames[0].Vertices!;
        var waist = model.Attachments[11].Frames[0].Translation.Y;
        var hand = model.Attachments[14].Frames;
        double Distance(ModelVertex v, int f)
        {
            var at = hand[f].Translation;
            return Math.Sqrt(Math.Pow(v.X - at.X, 2) + Math.Pow(v.Y - at.Y, 2) + Math.Pow(v.Z - at.Z, 2));
        }
        var corner = Enumerable.Range(0, idle.Count).MinBy(i => Distance(idle[i], 0));
        foreach (var f in new[] { 103, 108, 118, 139, 143, 151, 178, 205, 216, 334, 519, 572, 585, 609 })
        {
            var pose = motion.Find(file, model, f)!;
            Assert.Same(pose, motion.Find(file + "#34.21", model, f));
            Assert.InRange(Math.Abs(Distance(pose.Vertices[corner], f) - Distance(idle[corner], 0)), 0, waist * 0.02);
        }
    }

    [Fact]
    public void SwitchingBetweenArmourAndRobesKeepsTheTwoWalksSeparate()
    {
        if (Files() is not { } files)
        {
            return;
        }
        var assets = SceneAssets.ForMultiplayer(files);
        const string armour = "models/pc/WM.mdl#34.21.22.4.24.25";
        const string robe = "models/pc/WMrobe.mdl#34.40";
        string[] names = [armour, robe];
        var member = Member(108);
        var boot = assets.PosedModel(armour, 108, 0, 476, keep: true, member: true);
        var hem = assets.PosedModel(robe, 108, 0, 476, keep: true, member: true);
        Assert.NotEmpty(boot);
        Assert.NotEmpty(hem);
        Assert.NotEqual(boot.Sum(b => b.Vertices.Length), hem.Sum(b => b.Vertices.Length));
        Assert.NotNull(assets.MemberMotion(member with { ModelId = 1 }, 1, names));
        Assert.NotNull(assets.MemberMotion(member, 1, names));
        Assert.Same(boot, assets.PosedModel(armour, 108, 0, 476, keep: true, member: true));
        Assert.NotSame(hem, assets.PosedModel(robe, 108, 0, 476, keep: true));
    }

    [Fact]
    public void TheDwarfsRunIsIndependentOfTheVerifiedWalk()
    {
        if (Files() is not { } files)
        {
            return;
        }
        const string file = "models/pc/DMrobe.mdl";
        var model = ModelReader.Parse(files.Read(file));
        var source = ModelReader.Parse(files.Read("models/monster/ardebrin.mdl"));
        var exact = PartyMotion.Recover(model, source);
        var first = exact[103];
        Assert.NotNull(first);
        Assert.Null(exact[139]);
        var rig = PartyRig.Create(file.ToLowerInvariant(), model)!;
        rig.Fill(103, exact);
        rig.Fill(139, exact);
        Assert.Same(first, exact[103]);
        Assert.NotNull(exact[139]);
        var alone = new MemberPose?[model.FrameCount];
        rig = PartyRig.Create(file.ToLowerInvariant(), model)!;
        rig.Fill(103, alone);
        rig.Fill(139, alone);
        Assert.Null(alone[103]);
        Assert.Equal(exact[139]!.Vertices, alone[139]!.Vertices);
    }

    [Fact]
    public void OnlyVisibleWorldMembersGetMotionAndEquipmentKeepsThePlayersFrame()
    {
        if (Files() is not { } files)
        {
            return;
        }
        var assets = SceneAssets.ForMultiplayer(files);
        var member = Member(216);
        string[] names = [Human];
        var original = new SceneAssets(files);
        Assert.Null(original.MemberMotion(member, 1, names));
        Assert.Null(assets.MemberMotion(member, 0, names));
        Assert.Null(assets.MemberMotion(member with { Visible = false }, 1, names));
        Assert.Null(assets.MemberMotion(member with { Kind = SceneObjectKind.Item }, 1, names));
        Assert.Null(assets.MemberMotion(member with { Frame = 0 }, 1, names));
        Assert.Null(assets.MemberMotion(member with { Frame = int.MaxValue }, 1, names));
        var down = assets.MemberMotion(member, 1, names)!.Value;
        Assert.True(down.Y < -900);
        Assert.Equal(original.AttachPoint(Human, 14, 216), assets.AttachPoint(Human, 14, 216));
        Assert.NotEqual(assets.AttachPoint(Human, 14, 19), assets.AttachPoint(Human, 14, 216));
        var body = assets.PosedModel(Human, 216, 0, 0, keep: true, member: true);
        Assert.NotSame(body, assets.PosedModel(Human, 216));
        Assert.Same(assets.PosedModel(Human, 216), assets.PosedModel(Human, 19));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MissingOrUnreadableSourceKeepsTheFallbackForEveryCostume(bool corrupt)
    {
        if (Files() is not { } files)
        {
            return;
        }
        var copy = new MissingSource(files, corrupt);
        var assets = SceneAssets.ForMultiplayer(copy);
        foreach (var name in new[] { Human, Human + "#34.21", Human + "#32.4" })
        {
            Assert.Null(assets.MemberMotion(Member(103), 1, [name]));
            Assert.Equal(19, assets.GeometryFrame(name, 103, member: true));
            Assert.Same(assets.PosedModel(name, 19), assets.PosedModel(name, 103, 0, 0, keep: true, member: true));
        }
        Assert.Equal(1, copy.Attempts);
    }

    [Fact]
    public void AChangedReferenceRejectsTheSourceAndChangedMotionRejectsTheWholeClip()
    {
        if (Files() is not { } files)
        {
            return;
        }
        var player = ModelReader.Parse(files.Read(Human));
        var source = ModelReader.Parse(files.Read(Source));
        var part = source.Parts[0];
        var frames = part.Frames.ToArray();
        var changed = source with { Parts = [part with { Frames = frames }] };
        var swing = source.Animations[50].Last;
        var vertices = frames[swing].Vertices!.ToArray();
        vertices[0] = vertices[0] with { X = vertices[0].X + 1 };
        frames[swing] = frames[swing] with { Vertices = vertices };
        Assert.Empty(PartyMotion.Recover(player, changed));
        frames[swing] = part.Frames[swing];
        var walk = source.Animations[AnimationChoices.Walk].Last;
        frames[walk] = frames[walk] with { RootMotion = default };
        var poses = PartyMotion.Recover(player, changed);
        Assert.All(poses.Skip(103).Take(20), Assert.Null);
        Assert.NotNull(poses[139]);
    }

    private sealed class MissingSource(IGameFiles files, bool corrupt) : IGameFiles
    {
        public int Attempts { get; private set; }

        public bool Exists(string path)
        {
            if (!path.Equals(Source, StringComparison.OrdinalIgnoreCase))
            {
                return files.Exists(path);
            }
            Attempts++;
            return corrupt;
        }

        public byte[] Read(string path) => path.Equals(Source, StringComparison.OrdinalIgnoreCase) ? [0] : files.Read(path);
    }

    private static FolderGameFiles? Files()
    {
        if (TestSettings.GameFolder() is { } folder)
        {
            return new FolderGameFiles(folder);
        }
        TestSettings.NotRun("NOT RUN: party motion checks need the game copy");
        return null;
    }
}
