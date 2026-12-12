using WW.Host.Common.Languages.PixelFonts;
using WW.Localization;
using WW.Runner.Assets;

namespace WW.Host.Common.Languages;

/// <summary>
/// A keyboard-coded translation's letter table guessed from its own modded fonts (rewrite/packaging/the project's design notes, "Converting an old keyboard-coded
/// translation"). In each face the game draws text in, every code's glyph of the translation's font is compared with the Russian letters our font builder draws
/// in that face from the player's own font (<see cref="PixelFontBuilder.Russian"/>: for this comparison only), and with the player's own glyph of that code; the likenesses are summed over the
/// faces. A code is a letter's when a letter is more alike than its own glyph and alike enough (a letter A to Z always: such a translation redraws them
/// all, some as a letter of the same look, С for C). The codes and letters are then paired all at once, for the most likeness in all (<see cref="Paired"/>),
/// so a letter goes to the code it fits best when two codes look alike (о and е); a letter far rarer in Russian than the code is in the translation's own texts
/// (<see cref="Uses"/>: its share among all the letter codes, the table's too) costs likeness (Ё for a common code). The translation's fonts are drawn anew (other heights, other shapes), so this stays a guess
/// to check: on the Russian translation of issue #1 it agrees with the translator's table on all 63 letters. It fills in what a translator's table leaves
/// out (the known letters of <see cref="Read"/>), and alone serves as a first table.
/// </summary>
// new: not in the original; the converter of keyboard-coded translations
public static class KeyboardFontLetters
{
    /// <summary>The Russian alphabet, the letters the comparison chooses from.</summary>
    public const string Russian = "АБВГДЕЁЖЗИЙКЛМНОПРСТУФХЦЧШЩЪЫЬЭЮЯабвгдеёжзийклмнопрстуфхцчшщъыьэюя";

    // the small letters' shares of Russian running text, in hundredths of a percent, in the order of the alphabet above (the commonly cited table of the
    // Russian National Corpus; UNCERTAIN to the last digit, which the comparison does not need: it looks only at shares several times apart)
    private static ReadOnlySpan<int> RussianShares =>
        [801, 159, 454, 170, 298, 845, 4, 94, 165, 735, 121, 349, 440, 321, 670, 1097, 281, 473, 547, 626, 262, 26, 97, 48, 144, 73, 36, 4, 190, 174, 32, 64, 201];

    // a letter used in the translation's texts more than this many times as often as Russian uses it is costed for it, and how much per face (a factor e
    // further costs FrequencyWeight): on issue #1's translation the guess agrees with the translator's table at any of 5 to 10 times and 0.05 to 1 per face
    private const double FrequencyTolerance = 5, FrequencyWeight = 0.1;

    // the cells a glyph's inked box is laid on before two are compared; how much a difference of place in the font's rows and of shape (width to height) costs
    private const int Cells = 10;
    private const double PlaceWeight = 0.5, ShapeWeight = 0.3;

    // how alike, a face on average, a letter must be to a sign's glyph (not A to Z) for the sign to be taken for it: on issue #1's translation its signs
    // drawn as letters score 0.42 to 0.62, its slashes and its '`' (no letter of ours alike) 0.32 to 0.35
    private const double SignLikeness = 0.4;

    // the likeness, a face, of a code to no letter: below any inked glyph's to a letter
    private const double NoLetter = -3;

    // the codes the comparison looks at: the game's 128 but the space
    private const int Codes = 128;

    /// <summary>
    /// The letters read from the fonts of <paramref name="translation"/> against the player's own in <paramref name="game"/>, each code and letter not already in
    /// <paramref name="known"/> (the codes and letters a translator's table names), by code; <paramref name="uses"/>: how often the translation's texts draw
    /// each code (<see cref="Uses"/>; null: frequency not weighed); null when the translation has none of the game's text faces.
    /// </summary>
    public static IReadOnlyDictionary<char, char>? Read(IGameFiles translation, IGameFiles game, IReadOnlyDictionary<char, char>? known = null,
        IReadOnlyDictionary<char, int>? uses = null)
    {
        ArgumentNullException.ThrowIfNull(translation);
        ArgumentNullException.ThrowIfNull(game);
        known ??= new Dictionary<char, char>();
        var toLetter = new Dictionary<(char Code, char Letter), double>();
        var toOwn = new Dictionary<char, double>();
        var faces = 0;
        foreach (var face in PixelFontPack.Faces().Where(translation.Exists))
        {
            if (GameFontFace.Read(game, face, out _) is not { } own || GameFontFace.Read(translation, face, out _) is not { } modded)
            {
                continue;
            }
            faces++;
            var letters = PixelFontBuilder.Russian(own).ToList();
            var (ownRows, moddedRows) = (Rows(own), Rows(modded));
            for (var code = 0; code < Math.Min(Codes, modded.Glyphs.Count); code++)
            {
                var glyph = modded.Glyphs[code];
                if (code == ' ' || !glyph.Pixels.Any(b => b != 0))
                {
                    continue;
                }
                toOwn[(char)code] = toOwn.GetValueOrDefault((char)code) + (code < own.Glyphs.Count ? Likeness(glyph, moddedRows, own.Glyphs[code], ownRows) : 0);
                foreach (var (letter, built) in letters)
                {
                    toLetter[((char)code, letter)] = toLetter.GetValueOrDefault(((char)code, letter)) + Likeness(glyph, moddedRows, built, ownRows);
                }
            }
        }
        if (faces == 0)
        {
            return null;
        }
        // a code is a letter's when A to Z, or when some letter is more alike than its own glyph and alike enough
        var codes = toLetter.GroupBy(p => p.Key.Code)
            .Where(g => !known.ContainsKey(g.Key))
            .Where(g => char.IsAsciiLetter(g.Key) || g.Max(p => p.Value) is var best && best > toOwn.GetValueOrDefault(g.Key) && best >= SignLikeness * faces)
            .Select(g => g.Key).Order().ToList();
        var free = toLetter.Keys.Select(p => p.Letter).Distinct().Where(l => !known.Values.Contains(l)).Order().ToList();
        // a code's share among all the letter codes, the table's too: among the few codes it leaves out, any code is "common" and every letter too rare
        var rarity = Rarity([.. known.Keys.Concat(codes).Distinct()], uses ?? new Dictionary<char, int>());
        // the pairs of most likeness in all; past the free letters, columns of no letter (less alike than any inked glyph) for codes left without one
        var likeness = new double[codes.Count, Math.Max(codes.Count, free.Count)];
        for (var i = 0; i < codes.Count; i++)
        {
            for (var j = 0; j < likeness.GetLength(1); j++)
            {
                likeness[i, j] = j < free.Count ? toLetter.GetValueOrDefault((codes[i], free[j]), -faces) - (FrequencyWeight * faces * rarity(codes[i], free[j]))
                    : NoLetter * faces;
            }
        }
        return Paired(likeness).Where(p => p.Column < free.Count).ToDictionary(p => codes[p.Row], p => free[p.Column]);
    }

    /// <summary>
    /// How often the texts (key, text as the translation writes it) draw each code (<see cref="GameTextFormat.MapDrawn(string, string, Func{char, char})"/>: not their arguments or the game's
    /// codes that are not drawn).
    /// </summary>
    public static IReadOnlyDictionary<char, int> Uses(IEnumerable<(string Key, string Text)> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var uses = new Dictionary<char, int>();
        foreach (var (key, text) in texts)
        {
            GameTextFormat.MapDrawn(key, text, c =>
            {
                uses[c] = uses.GetValueOrDefault(c) + 1;
                return c;
            });
        }
        return uses;
    }

    /// <summary>
    /// How much too rare a letter is for a code (0: not too rare), among <paramref name="codes"/> (the letter codes) drawn <paramref name="uses"/> times: the log
    /// of how many times more often the translation draws the code, among the letter codes, than Russian text uses the letter, beyond FrequencyTolerance. A
    /// capital's share is its small letter's times the share of capitals among the codes A to Z (the translation's own). Without uses, nothing is too rare.
    /// </summary>
    public static Func<char, char, double> Rarity(IReadOnlyList<char> codes, IReadOnlyDictionary<char, int> uses)
    {
        ArgumentNullException.ThrowIfNull(codes);
        ArgumentNullException.ThrowIfNull(uses);
        var all = codes.Sum(c => uses.GetValueOrDefault(c));
        var (capitals, small) = (uses.Where(u => char.IsAsciiLetterUpper(u.Key)).Sum(u => u.Value), uses.Where(u => char.IsAsciiLetterLower(u.Key)).Sum(u => u.Value));
        if (all == 0 || capitals + small == 0)
        {
            return (_, _) => 0;
        }
        var capitalShare = (double)capitals / (capitals + small);
        return (code, letter) =>
        {
            var share = (double)uses.GetValueOrDefault(code) / all;
            var lower = char.ToLowerInvariant(letter);
            var russian = RussianShares[Russian.IndexOf(lower, StringComparison.Ordinal) - (Russian.Length / 2)] / 10000.0
                * (letter == lower ? 1 - capitalShare : capitalShare);
            return share == 0 ? 0 : Math.Max(0, Math.Log(share / Math.Max(russian, 1e-9)) - Math.Log(FrequencyTolerance));
        };
    }

    /// <summary>
    /// Each row paired with its own column (rows no more than columns) for the greatest sum of <paramref name="score"/> over the pairs: the Hungarian method
    /// (Kuhn, Munkres) on the costs less the score, with potentials, O(rows² × columns). The pairs as (row, column).
    /// </summary>
    public static IEnumerable<(int Row, int Column)> Paired(double[,] score)
    {
        ArgumentNullException.ThrowIfNull(score);
        var (rows, columns) = (score.GetLength(0), score.GetLength(1));
        if (rows > columns)
        {
            throw new ArgumentException($"{rows} rows for {columns} columns", nameof(score));
        }
        // 1-based: column 0 and row 0 stand for "none"; rowOf[j] is the row column j is paired with
        var (rowPotential, columnPotential) = (new double[rows + 1], new double[columns + 1]);
        var (rowOf, cameFrom) = (new int[columns + 1], new int[columns + 1]);
        for (var row = 1; row <= rows; row++)
        {
            rowOf[0] = row;
            var column = 0;
            var least = Enumerable.Repeat(double.PositiveInfinity, columns + 1).ToArray();
            var used = new bool[columns + 1];
            do
            {
                used[column] = true;
                var (from, step, next) = (rowOf[column], double.PositiveInfinity, 0);
                for (var j = 1; j <= columns; j++)
                {
                    if (used[j])
                    {
                        continue;
                    }
                    var reduced = -score[from - 1, j - 1] - rowPotential[from] - columnPotential[j];
                    if (reduced < least[j])
                    {
                        (least[j], cameFrom[j]) = (reduced, column);
                    }
                    if (least[j] < step)
                    {
                        (step, next) = (least[j], j);
                    }
                }
                for (var j = 0; j <= columns; j++)
                {
                    if (used[j])
                    {
                        rowPotential[rowOf[j]] += step;
                        columnPotential[j] -= step;
                    }
                    else
                    {
                        least[j] -= step;
                    }
                }
                column = next;
            }
            while (rowOf[column] != 0);
            // the augmenting path back to the start
            do
            {
                var previous = cameFrom[column];
                rowOf[column] = rowOf[previous];
                column = previous;
            }
            while (column != 0);
        }
        return Enumerable.Range(1, columns).Where(j => rowOf[j] != 0).Select(j => (rowOf[j] - 1, j - 1)).OrderBy(p => p.Item1).ToList();
    }

    // a font's rows of reference: the top and the bottom most of its glyphs' ink has (the capitals' top, the baseline)
    private static (int Top, int Bottom) Rows(GameFontFace font)
    {
        var inked = font.Glyphs.Skip('!').Select(g => g.InkRows()).Where(r => r.Top >= 0).ToList();
        if (inked.Count == 0)
        {
            return (0, Math.Max(1, font.Height - 1));
        }
        static int Most(IEnumerable<int> rows) => rows.GroupBy(r => r).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key;
        var top = Most(inked.Select(r => r.Top));
        return (top, Math.Max(top + 1, Most(inked.Select(r => r.Bottom))));
    }

    /// <summary>
    /// How alike two glyphs are, each in its font (<paramref name="rowsA"/>, <paramref name="rowsB"/>: the font's capitals' top and baseline): their inked boxes
    /// laid on the same cells and compared (the share of cells inked in both among those inked in either), less the difference of where the ink starts and ends
    /// between the font's rows and of its width to its height. Below 0 for a glyph without ink.
    /// </summary>
    public static double Likeness(PixelGlyph a, (int Top, int Bottom) rowsA, PixelGlyph b, (int Top, int Bottom) rowsB)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        var (topA, bottomA) = a.InkRows();
        var (topB, bottomB) = b.InkRows();
        if (topA < 0 || topB < 0)
        {
            return -1;
        }
        var (cellsA, cellsB) = (Laid(a, topA, bottomA), Laid(b, topB, bottomB));
        var (both, either) = (0, 0);
        for (var i = 0; i < cellsA.Length; i++)
        {
            both += cellsA[i] && cellsB[i] ? 1 : 0;
            either += cellsA[i] || cellsB[i] ? 1 : 0;
        }
        double Place(int row, (int Top, int Bottom) rows) => (double)(row - rows.Top) / (rows.Bottom - rows.Top + 1);
        var place = Math.Abs(Place(topA, rowsA) - Place(topB, rowsB)) + Math.Abs(Place(bottomA, rowsA) - Place(bottomB, rowsB));
        var shape = Math.Abs(Aspect(a, topA, bottomA) - Aspect(b, topB, bottomB));
        return ((double)both / either) - (PlaceWeight * place) - (ShapeWeight * shape);
    }

    // a glyph's inked box (its inked columns, the rows top to bottom) laid on Cells x Cells cells, each the pixel its corner falls on
    private static bool[] Laid(PixelGlyph glyph, int top, int bottom)
    {
        var (left, right) = glyph.InkColumns();
        var cells = new bool[Cells * Cells];
        for (var y = 0; y < Cells; y++)
        {
            for (var x = 0; x < Cells; x++)
            {
                cells[(y * Cells) + x] = glyph[left + (x * (right - left + 1) / Cells), top + (y * (bottom - top + 1) / Cells)] != 0;
            }
        }
        return cells;
    }

    // the inked box's width to its height
    private static double Aspect(PixelGlyph glyph, int top, int bottom)
    {
        var (left, right) = glyph.InkColumns();
        return (right - left + 1.0) / (bottom - top + 1);
    }
}
