using System.Numerics;

namespace WW.Content.ExeTables;

/// <summary>
/// One glow a model carries (a prop's sconce flame, a monster's eyes): a glow picture of <c>g_particleAlpha</c> drawn at a point of the model, the same size on the
/// screen at any distance. A model's extension of kind <see cref="ModelExtensionKind.AlphaEffect"/> names its first entry;
/// <see cref="Next"/> chains the rest.
/// </summary>
/// <param name="Picture">The entry of <c>g_particleAlpha</c> (0 to 15) whose picture is drawn.</param>
/// <param name="Size">Its size: the picture is as wide and high on the screen as this many world units would be at a depth of 1,600.</param>
/// <param name="Position">Where on the model, in model space (turned and moved with the object).</param>
/// <param name="Next">The model's next glow, 0: the last.</param>
// orig: _MDLExAlpha (mdldata.c); MDLEXALPHA (20 bytes, packed: short, int, three floats, short)
public readonly record struct ModelGlowEntry(short Picture, int Size, Vector3 Position, short Next);

/// <summary>Reader of the models' glow table.</summary>
// orig: LoadPropObject_ (scenload.c), LoadMonMDLExtend_ (monant.c); they walk it from an extension's value
public static class ModelGlowTableReader
{
    private const uint Address = 0x5E8BF0;
    private const int EntrySize = 20;

    /// <summary>The table's entries: 33 fit before the next variable (<c>_cliphull_size</c> of entity.c, 668 bytes on); 30 are filled in the shipped game.</summary>
    public const int Count = 33;

    /// <summary>Reads the table.</summary>
    public static IReadOnlyList<ModelGlowEntry> Read(ExeImage exe)
    {
        var r = exe.ReaderAt(Address, Count * EntrySize);
        var entries = new ModelGlowEntry[Count];
        for (var i = 0; i < Count; i++)
        {
            var picture = r.ReadInt16();
            var size = r.ReadInt32();
            var position = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            entries[i] = new ModelGlowEntry(picture, size, position, r.ReadInt16());
        }
        return entries;
    }

    /// <summary>The glows of a model whose extensions' chain starts at <paramref name="firstExtension"/>: every glow chain its alpha-effect extensions name, in order.</summary>
    // orig: LoadPropObject_ (scenload.c); for each extension of kind 2, Model_AlphaAttach_ for its first entry and each next one
    // (a do-while: the first is always taken); Model_AlphaAttach_ pushes each on the model's list, so Model_Draw_ meets them last first (not kept here)
    public static IReadOnlyList<ModelGlowEntry> Chain(IReadOnlyList<ModelExtension> extensions, IReadOnlyList<ModelGlowEntry> glows, int firstExtension)
    {
        var chain = new List<ModelGlowEntry>();
        for (var e = firstExtension; e != 0 && e < extensions.Count; e = extensions[e].Next)
        {
            if (extensions[e].Kind != ModelExtensionKind.AlphaEffect)
            {
                continue;
            }
            var a = (int)extensions[e].Value;
            // new: a chain is cut at the table's length, so a broken table cannot loop
            for (var taken = 0; taken < glows.Count && a >= 0 && a < glows.Count; taken++)
            {
                chain.Add(glows[a]);
                a = glows[a].Next;
                if (a == 0)
                {
                    break;
                }
            }
        }
        return chain;
    }
}
