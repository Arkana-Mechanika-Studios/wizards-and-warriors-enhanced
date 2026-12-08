namespace WW.Recording.Marks;

/// <summary>
/// The glitch marks of a run, kept in memory with their pictures until a problem report packs them (<c>marks.json</c> and the pictures under <c>marks/</c>). A report
/// holds at most <see cref="Limit"/> marks: the newest.
/// </summary>
// new: not in the original; the marks a report carries
public sealed class MarkBook
{
    /// <summary>How many marks a report holds (the newest).</summary>
    public const int Limit = 20;

    private readonly List<GlitchMark> _marks = [];
    private readonly Dictionary<string, byte[]> _files = new(StringComparer.Ordinal);
    private int _made;

    /// <summary>The marks kept, oldest first.</summary>
    public IReadOnlyList<GlitchMark> Marks => _marks;

    /// <summary>The pictures of the marks by their file name under <c>marks/</c>.</summary>
    public IReadOnlyDictionary<string, byte[]> Files => _files;

    /// <summary>How many marks a report would hold now.</summary>
    public int Count => _marks.Count;

    /// <summary>The number the next mark gets (numbers are not reused when the oldest is dropped).</summary>
    public int NextNumber => _made + 1;

    /// <summary>Adds a mark and the pictures it names; the oldest mark and its pictures go when there are more than <see cref="Limit"/>.</summary>
    public void Add(GlitchMark mark, IReadOnlyDictionary<string, byte[]> pictures)
    {
        _made = Math.Max(_made, mark.Number);
        _marks.Add(mark);
        foreach (var (name, bytes) in pictures)
        {
            _files[name] = bytes;
        }
        while (_marks.Count > Limit)
        {
            var old = _marks[0];
            _marks.RemoveAt(0);
            foreach (var name in old.Spots.Select(s => s.Crop).Append(old.Picture).Where(n => n.Length > 0))
            {
                _files.Remove(name);
            }
        }
    }

    /// <summary>The file names a mark's pictures have: <c>mark-NN-picture.png</c> and <c>mark-NN-spotK-crop.png</c>.</summary>
    public static string PictureName(int number) => $"mark-{number:D2}-picture.png";

    /// <summary>The name of a spot's crop (spots count from 1).</summary>
    public static string CropName(int number, int spot) => $"mark-{number:D2}-spot{spot}-crop.png";
}
