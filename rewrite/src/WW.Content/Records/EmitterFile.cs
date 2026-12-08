using System.Buffers.Binary;
using WW.Core;
using WW.Core.Particles;

namespace WW.Content.Records;

/// <summary>The bursts' types in <c>emitters.dat</c>: a count, then 128 bytes a type; each picture's number resolved to the effect cache's set as the game does.</summary>
// orig: LoadEmitterDesc_, InitEmitters_ (particle.c); as the original behaves
public static class EmitterFile
{
    /// <summary>The file's name in the game's folder.</summary>
    // orig: InitEmitters_ (particle.c); the name
    public const string Name = "emitters.dat";

    private const int TypeSize = 128;

    // orig: EmitterDraw_ (particle.c); a particle's glow is 8 times the type's +0x44 wide and high
    private const int GlowSizeStep = 8;

    // orig: InitEmitters_ (particle.c); g_particleAnim: the sets its first nine entries name (the rest -1)
    private static ReadOnlySpan<int> Animations => [0x2A, 0x2B, 0x2C, 0x2E, 0x2D, 0x2F, 0x30, 0x31, 0x32];

    /// <summary>The types the file holds.</summary>
    // orig: LoadEmitterDesc_ (particle.c); as the original behaves: a picture number n (the word at +0x74) is g_particleAnim[n - 1], 0 is none (-1)
    // C: the glow's number (+0x7C) names g_particleAlpha[n - 1] the same way
    public static IReadOnlyList<BurstType> Read(ReadOnlySpan<byte> file)
    {
        var count = BinaryPrimitives.ReadInt32LittleEndian(file);
        var types = new List<BurstType>(count);
        for (var t = 0; t < count; t++)
        {
            var r = file.Slice(4 + TypeSize * t, TypeSize).ToArray();
            float F(int at) => BinaryPrimitives.ReadSingleLittleEndian(r.AsSpan(at));
            int I(int at) => BinaryPrimitives.ReadInt32LittleEndian(r.AsSpan(at));
            var picture = I(0x74) == 0 ? -1 : Animation(BinaryPrimitives.ReadInt16LittleEndian(r.AsSpan(0x74)));
            types.Add(new BurstType((BurstTypeFlags)r[0x18], (F(0x1C), F(0x20)), (F(0x24), F(0x28)), (F(0x2C), F(0x30)), (I(0x34), I(0x38)), (I(0x3C), I(0x40)),
                (F(0x48), F(0x4C)), new Vec3(F(0x50), F(0x54), F(0x58)), I(0x64), I(0x68), I(0x6C), I(0x70), picture,
                I(0x7C) == 0 ? -1 : BinaryPrimitives.ReadInt16LittleEndian(r.AsSpan(0x7C)) - 1, I(0x44) * GlowSizeStep));
        }
        return types;
    }

    // C: an entry past the nine the game sets is -1; one outside the table is not in the file
    private static int Animation(int n) => n >= 1 && n <= Animations.Length ? Animations[n - 1] : -1;
}
