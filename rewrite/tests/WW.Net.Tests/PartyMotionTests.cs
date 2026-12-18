using WW.Content.Saves;
using WW.Core.Characters;
using WW.HostApi;
using WW.Runner;
using WW.Runner.Assets;

namespace WW.Net.Tests;

// new: resolve each player's walk on the other side of a session without changing the frame.
public sealed class PartyMotionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(true, WalkCommands.StrategicStep)]
    [InlineData(false, WalkCommands.StrategicStep)]
    public void TheOtherPlayerSeesTheWalkAndTheReceivedFrameStaysIntact(bool hostWalks, WalkCommands command = WalkCommands.None)
    {
        var network = new MemoryNetwork();
        using var session = new JoinedSession();
        if (session.Join(Rig.Make(network.Listen), network.Connect, hostWalks ? null : HumanFemale) is not (var rig, var guest, var seat))
        {
            return;
        }
        var host = rig.Game.Seats[0];
        var walker = (hostWalks ? host : seat).Front!.Steered;
        var assets = SceneAssets.ForMultiplayer(rig.Files);
        var bootPositions = new HashSet<float>();
        var frames = new HashSet<int>();
        var names = new HashSet<string>();
        var forward = Rig.Idle() with { PressedButtons = (ushort)WalkButtons.Forward, Commands = command };
        rig.HostInput = hostWalks ? forward : Rig.Idle();
        for (var i = 0; i < 50; i++)
        {
            var output = rig.Turn(guest, hostWalks ? Rig.Idle() : forward);
            var modelNames = hostWalks ? guest.Latest!.ModelNames : rig.Game.ModelNames;
            var scene = hostWalks ? output.Scene : host.LastFrame.Scene;
            var member = scene.ObjectSpan.ToArray().Single(o => o.Kind == SceneObjectKind.Creature && o.Id.Value == walker);
            var name = modelNames[member.ModelId];
            names.Add(name);
            frames.Add(member.Frame);
            if (assets.MemberMotion(member, scene.PartyCount, modelNames) is not null)
            {
                var batches = assets.PosedModel(name, member.Frame, member.TexturePhases, member.HiddenGroups, keep: true, member: true);
                bootPositions.Add(LeadingToe(batches));
            }
            Assert.Equal(FrameHasher.Hash(seat.LastFrame), FrameHasher.Hash(output));
            Assert.True(rig.Host.SentTo(seat)!.SameAs(guest.Latest!));
            guest.TakeArrived();
        }
        if (!hostWalks)
        {
            Assert.Contains(names, name => name.StartsWith("models/pc/hf.mdl", StringComparison.OrdinalIgnoreCase));
        }
        Assert.True(bootPositions.Count > 1, $"{string.Join(", ", names)} at frames {string.Join(", ", frames)} yielded {bootPositions.Count} boot positions.");
    }

    // Give the guest a body with generated steps. Only change the in-memory greeting.
    internal static byte[] HumanFemale(Rig rig, Hello hello)
    {
        var roster = new RosterFile(hello.Roster);
        var slot = Array.FindIndex(roster.Places, p => p > 0);
        var member = roster.Read(slot);
        member.Race = 0;
        member.Sex = 1;
        NewMember.SetPicture(member);
        roster.WriteRecord(slot, member);
        return roster.Bytes();
    }

    private static float LeadingToe(IReadOnlyList<MeshBatch> batches)
    {
        var forward = float.NegativeInfinity;
        foreach (var batch in batches)
        {
            var vertices = batch.Vertices;
            for (var i = 0; i < vertices.Length; i += MeshBatch.Stride)
            {
                if (vertices[i + 1] < 180)
                {
                    forward = Math.Max(forward, vertices[i + 2]);
                }
            }
        }
        Assert.True(float.IsFinite(forward), "No boot vertices were drawn.");
        return forward;
    }
}
