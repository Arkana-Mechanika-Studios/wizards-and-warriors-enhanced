using WW.Content;
using WW.Content.Models;
using WW.Core.Creatures;
using WW.HostApi;

namespace WW.Runner.Assets;

// new: the player's vertex order with the movement of the same frame.
internal sealed record MemberPose(IReadOnlyList<ModelVertex> Vertices, SceneVec3 Offset);

// new: shared by all outfits of each supported body for the lifetime of the scene assets.
internal sealed class PartyMotion(IGameFiles files)
{
    private readonly Dictionary<string, Body> _bodies = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, Body> _outfits = new(StringComparer.OrdinalIgnoreCase);

    internal MemberPose? Find(string name, Model player, int frame)
    {
        if (!_outfits.TryGetValue(name, out var body))
        {
            var (file, _) = ModelCostume.Split(name);
            if (!_bodies.TryGetValue(file, out body))
            {
                body = _bodies[file] = Load(file.ToLowerInvariant(), player);
            }
            _outfits.Add(name, body);
        }
        return body.Find(frame);
    }

    // new: keep exact and fitted frames in the same cache, independent of outfit.
    private sealed class Body(PartyRig? rig, MemberPose?[] poses)
    {
        internal MemberPose? Find(int frame)
        {
            if ((uint)frame >= (uint)poses.Length)
            {
                return null;
            }
            if (poses[frame] is null)
            {
                rig?.Fill(frame, poses);
            }
            return poses[frame];
        }
    }

    private Body Load(string file, Model player)
    {
        var source = file switch
        {
            "models/pc/hm.mdl" => "models/monster/samurai.mdl",
            "models/pc/hfrobe.mdl" => "models/monster/EvilQueen.mdl",
            "models/pc/dmrobe.mdl" => "models/monster/ardebrin.mdl",
            _ => null
        };
        var rig = PartyRig.Create(file, player);
        var poses = source is null || player.StoredFrames is null ? [] : LoadSource(source, player);
        if (poses.Length == 0 && rig is not null)
        {
            poses = new MemberPose?[player.FrameCount];
        }
        return new Body(rig, poses);
    }

    private MemberPose?[] LoadSource(string source, Model player)
    {
        try
        {
            return files.Exists(source) ? Recover(player, ModelReader.Parse(files.Read(source))) : [];
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or ContentFormatException)
        {
            // The source is optional. Its absence must not prevent a guest from drawing the player.
            return [];
        }
    }

    private const int Swing = 50, WeaponUse = 110;
    private static ReadOnlySpan<int> References => [AnimationSequences.Idle, AnimationSequences.Ready, Swing, WeaponUse];

    internal static MemberPose?[] Recover(Model player, Model source)
    {
        if (player.StoredFrames is null || Match(player, source) is not { } map)
        {
            return [];
        }
        var references = 0;
        foreach (var clip in References)
        {
            if (source.Animations[clip].Last == 0)
            {
                continue;
            }
            if (!Compatible(player, source, clip, map, reference: true))
            {
                return [];
            }
            references++;
        }
        // A second stance or action must confirm the mapping independently of the idle frame.
        if (references < 2)
        {
            return [];
        }
        var poses = new MemberPose?[player.FrameCount];
        foreach (var candidate in PartyClip.All)
        {
            var clip = candidate.Sequence;
            if (!Compatible(player, source, clip, map, reference: false))
            {
                continue;
            }
            var target = player.Animations[clip];
            var donor = source.Animations[clip];
            for (int f = target.First; f <= target.Last; f++)
            {
                var vertices = source.Parts[0].Frames[donor.First + (f - target.First)].Vertices!;
                var move = player.Parts[0].Frames[f].RootMotion;
                // Party movement already advances along the direction of travel.
                var z = candidate.Travel ? 0 : move.Z;
                poses[f] = new MemberPose(Array.ConvertAll(map, index => vertices[index]), new SceneVec3(move.X, move.Y, z));
            }
        }
        return poses;
    }

    // The encoders visited vertices in different orders. Reject ambiguous positions.
    internal static int[]? Match(Model player, Model source)
    {
        if (player.Parts.Count != 1 || source.Parts.Count != 1 ||
            player.Parts[0].Frames.Count == 0 || source.Parts[0].Frames.Count == 0 ||
            player.Parts[0].Frames[0].Vertices is not { } target ||
            source.Parts[0].Frames[0].Vertices is not { } reference || target.Count != reference.Count)
        {
            return null;
        }
        var indices = new Dictionary<ModelVertex, int>();
        for (var i = 0; i < reference.Count; i++)
        {
            if (!indices.TryAdd(reference[i], i))
            {
                return null;
            }
        }
        var map = new int[target.Count];
        for (var i = 0; i < target.Count; i++)
        {
            if (!indices.Remove(target[i], out map[i]))
            {
                return null;
            }
        }
        return map;
    }

    // Compare complete clips before exposing any frame. Absolute frame numbers differ between models.
    private static bool Compatible(Model player, Model source, int clip, int[] map, bool reference)
    {
        var target = player.Animations[clip];
        var donor = source.Animations[clip];
        var frames = player.Parts[0].Frames;
        var other = source.Parts[0].Frames;
        if (target.Last == 0 || donor.Last == 0 || target.First > target.Last ||
            target.Last >= frames.Count || target.Last >= player.FrameCount || donor.Last >= other.Count ||
            target.Last - target.First != donor.Last - donor.First ||
            target.ActionFrame - target.First != donor.ActionFrame - donor.First)
        {
            return false;
        }
        for (int f = target.First; f <= target.Last; f++)
        {
            var g = donor.First + (f - target.First);
            if (frames[f].RootMotion != other[g].RootMotion || frames[f].Rotation != default || other[g].Rotation != default ||
                !SameAttachments(player, f, source, g) || other[g].Vertices is not { } vertices || vertices.Count != map.Length ||
                player.StoredFrames![f] != reference || (frames[f].Vertices is not null) != reference)
            {
                return false;
            }
            if (reference && !frames[f].Vertices!.SequenceEqual(map.Select(i => vertices[i])))
            {
                return false;
            }
        }
        return true;
    }

    private static bool SameAttachments(Model player, int f, Model source, int g)
    {
        if (player.Attachments.Count != source.Attachments.Count)
        {
            return false;
        }
        for (var slot = 0; slot < player.Attachments.Count; slot++)
        {
            var a = player.Attachments[slot].Frames;
            var b = source.Attachments[slot].Frames;
            if (a.Count == 0 && b.Count == 0)
            {
                continue;
            }
            if (f >= a.Count || g >= b.Count || a[f] != b[g])
            {
                return false;
            }
        }
        return true;
    }
}
