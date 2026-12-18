using System.Globalization;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WW.Host.Common.Ui;

/// <summary>
/// A skin: what the interface's elements look like, as data. Pictures and fonts are named by keys; a key names a part of a
/// game file (the classic skin: the original's own pictures, read from the player's game folder) or an image file beside the skin (a replacement skin). Each
/// screen lists the pictures laid under its elements (<see cref="ScreenSkin.Backdrop"/>), the regions that are anchored to the window's sides
/// (<see cref="ScreenSkin.Regions"/>), and rules that choose an element's picture by its command, argument and state (<see cref="ElementRule"/>). A rule may
/// instead give plain colours: our own menus are drawn so, the original having no pictures for them.
/// </summary>
/// <param name="Name">The skin's name, for the console.</param>
// new: no original counterpart; the original draws each part with its own code (TownBuild_, LPCStatusUpdate_, SetModeButtons_, PCStatusSwitchBox_ ...)
internal sealed record Skin(string Name)
{
    /// <summary>The pictures by key.</summary>
    public Dictionary<string, PictureSource> Pictures { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The fonts by key.</summary>
    public Dictionary<string, FontSource> Fonts { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The mouse pointer's picture key (a game pointer file, <see cref="PictureSource.Pointer"/>), or empty for the system's pointer.</summary>
    public string Pointer { get; init; } = "";

    /// <summary>The pointers by the game's pointer name (<c>GamePointer</c>: Point, Fight, Sorcery, Target ...) -> a picture key of a game pointer file; a name
    /// without one shows <see cref="Pointer"/>.</summary>
    public Dictionary<string, string> Pointers { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How a tooltip looks (the original's button tags, SB_DrawTag_), or null: no tooltips.</summary>
    public TooltipStyle? Tooltip { get; init; }

    /// <summary>The names file a tooltip's text comes from, beside the skin (the classic skin: its built-in <c>classic-names.json</c>).</summary>
    public string Names { get; init; } = "";

    /// <summary>The names read from <see cref="Names"/>: screen -> "Command" or "Command:argument" -> the text.</summary>
    [JsonIgnore]
    public Dictionary<string, Dictionary<string, string>> NameTable { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The screens by name: "World" (the world's interface over the 3D view) and the <c>ScreenKind</c> names (TownHub, MemberSheet, SaveLoad, Request, Menu).</summary>
    public Dictionary<string, ScreenSkin> Screens { get; init; } = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The folder a replacement skin's image files are found in (the skin file's folder); empty for the built-in skin.</summary>
    [JsonIgnore]
    public string Folder { get; init; } = "";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// The classic skin, built into the host: the original's pictures by their files and places, and our own menus' colours, extended by the parts of
    /// the pointers file (the pointers, the tooltips, the panels' values), <c>classic-skin-town.json</c> (the town screens' values,
    /// the shipyard's and the town hall's balls), <c>classic-skin-guilds.json</c> (the guilds' role and training screens, the magic shop, the
    /// temple, the armory), <c>classic-skin-screens.json</c> (creation's pictures and texts, every screen's remaining parts),
    /// <c>classic-skin-front.json</c> (the main menu, the credits, the options book), <c>classic-skin-trap.json</c> (the trap screen),
    /// <c>classic-skin-multiplayer.json</c> (the multiplayer's wizard, game room and notices: the shipped MPC.BMP, the town buttons), and its names
    /// (<c>classic-names.json</c>).
    /// </summary>
    public static Skin Classic { get; } = Parse(Embedded("classic-skin.json"), "").Extend(Parse(Embedded("classic-skin-ui2.json"), ""))
        .Extend(Parse(Embedded("classic-skin-town.json"), "")).Extend(Parse(Embedded("classic-skin-ui3.json"), "")).Extend(Parse(Embedded("classic-skin-guilds.json"), ""))
        .Extend(Parse(Embedded("classic-skin-screens.json"), "")).Extend(Parse(Embedded("classic-skin-front.json"), ""))
        .Extend(Parse(Embedded("classic-skin-trap.json"), "")).Extend(Parse(Embedded("classic-skin-multiplayer.json"), "")) with
    {
        NameTable = ParseNames(Embedded("classic-names.json")),
    };

    /// <summary>Reads a skin from JSON text; <paramref name="folder"/> is where its image files are.</summary>
    /// <exception cref="JsonException">The text is not a skin.</exception>
    public static Skin Parse(string json, string folder) =>
        (JsonSerializer.Deserialize<Skin>(json, Json) ?? throw new JsonException("empty skin")) with { Folder = folder };

    /// <summary>
    /// A replacement skin from a file laid over <paramref name="under"/>: its pictures, fonts and screens replace those of the same key or name, the rest stay
    /// (so a skin may change one button). A file that cannot be read leaves <paramref name="under"/>, and says why on the console.
    /// </summary>
    public static Skin Load(string path, Skin under)
    {
        Skin over;
        try
        {
            over = Parse(File.ReadAllText(path), Path.GetDirectoryName(Path.GetFullPath(path)) ?? "");
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.WriteLine($"skin: {path} is not readable ({e.Message}); the {under.Name} skin is used");
            return under;
        }
        var merged = under with
        {
            Name = over.Name,
            Folder = over.Folder,
            Pictures = new(under.Pictures, StringComparer.OrdinalIgnoreCase),
            Fonts = new(under.Fonts, StringComparer.OrdinalIgnoreCase),
            Screens = new(under.Screens, StringComparer.OrdinalIgnoreCase),
            Pointer = over.Pointer.Length > 0 ? over.Pointer : under.Pointer,
            Pointers = new(under.Pointers, StringComparer.OrdinalIgnoreCase),
            Tooltip = over.Tooltip ?? under.Tooltip,
            NameTable = MergedNames(under.NameTable, over),
        };
        foreach (var (name, key) in over.Pointers)
        {
            merged.Pointers[name] = key;
        }
        foreach (var (key, picture) in over.Pictures)
        {
            merged.Pictures[key] = picture with { Folder = over.Folder };
        }
        foreach (var (key, font) in over.Fonts)
        {
            merged.Fonts[key] = font;
        }
        foreach (var (name, screen) in over.Screens)
        {
            merged.Screens[name] = screen;
        }
        return merged;
    }

    /// <summary>
    /// This skin with <paramref name="more"/>'s parts added: its pictures, fonts and pointers (replacing the same keys), its tooltip, and per screen its
    /// rules (ahead of these, so they win), backdrop, sets, labels and icons (after these). The classic skin keeps those parts in files of their own.
    /// </summary>
    public Skin Extend(Skin more)
    {
        var merged = this with
        {
            Pictures = new(Pictures, StringComparer.OrdinalIgnoreCase),
            Fonts = new(Fonts, StringComparer.OrdinalIgnoreCase),
            Pointers = new(Pointers, StringComparer.OrdinalIgnoreCase),
            Screens = new(Screens, StringComparer.OrdinalIgnoreCase),
            Tooltip = more.Tooltip ?? Tooltip,
        };
        foreach (var (key, picture) in more.Pictures)
        {
            merged.Pictures[key] = picture;
        }
        foreach (var (key, font) in more.Fonts)
        {
            merged.Fonts[key] = font;
        }
        foreach (var (name, key) in more.Pointers)
        {
            merged.Pointers[name] = key;
        }
        foreach (var (name, screen) in more.Screens)
        {
            merged.Screens[name] = merged.Screens.TryGetValue(name, out var under) ? under.Extend(screen) : screen;
        }
        return merged;
    }

    /// <summary>A names file's text: screen -> key -> name (comments and trailing commas allowed).</summary>
    /// <exception cref="JsonException">The text is not a names file.</exception>
    public static Dictionary<string, Dictionary<string, string>> ParseNames(string json)
    {
        var read = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(json, Json) ?? [];
        var names = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (screen, keys) in read)
        {
            names[screen] = new Dictionary<string, string>(keys, StringComparer.OrdinalIgnoreCase);
        }
        return names;
    }

    /// <summary>
    /// The tooltip's text of an element on a screen: "Command#look" (an element shown in another of its looks: a warning's buttons both show OK), then
    /// "Command:argument", then "Command", on the screen's picture set ("Screen:set"), on the screen and then under "*"; null for none.
    /// </summary>
    public string? NameOf(string screen, string command, int argument, int set = -1, int variant = -1)
    {
        var exact = $"{command}:{argument.ToString(CultureInfo.InvariantCulture)}";
        var look = variant >= 0 ? $"{command}#{variant.ToString(CultureInfo.InvariantCulture)}" : null;
        foreach (var table in new[] { $"{screen}:{set.ToString(CultureInfo.InvariantCulture)}", screen, "*" })
        {
            if (NameTable.TryGetValue(table, out var keys)
                && ((look is not null && keys.TryGetValue(look, out var name)) || keys.TryGetValue(exact, out name) || keys.TryGetValue(command, out name)))
            {
                return name.Length > 0 ? name : null;
            }
        }
        return null;
    }

    // a replacement skin's names file laid over the names under it (a file that cannot be read keeps them, and says why)
    private static Dictionary<string, Dictionary<string, string>> MergedNames(Dictionary<string, Dictionary<string, string>> under, Skin over)
    {
        var names = Copy(under);
        if (over.Names.Length == 0)
        {
            return names;
        }
        var path = Path.Combine(over.Folder, over.Names);
        try
        {
            foreach (var (screen, keys) in ParseNames(File.ReadAllText(path)))
            {
                if (!names.TryGetValue(screen, out var into))
                {
                    into = names[screen] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                }
                foreach (var (key, name) in keys)
                {
                    into[key] = name;
                }
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Console.WriteLine($"skin: the names file {path} is not readable ({e.Message}); the names under it are kept");
        }
        return names;
    }

    // a names table's copy, to change without touching the one it came from
    private static Dictionary<string, Dictionary<string, string>> Copy(Dictionary<string, Dictionary<string, string>> table)
    {
        var names = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (screen, keys) in table)
        {
            names[screen] = new Dictionary<string, string>(keys, StringComparer.OrdinalIgnoreCase);
        }
        return names;
    }

    /// <summary>
    /// This skin with a translation's tooltip names (<paramref name="translated"/>: screen, then the keys of <see cref="NameTable"/>, as the shipped
    /// translation example lists them; <see cref="Translation"/>) in place of its own; a key it does not name keeps its text. A key this skin has no name for
    /// is reported and ignored; no names: this skin. The text is drawn as it is written, so with the game's own letters each character is the game font's
    /// glyph of that code (U+0000..U+00FF: the font's bytes).
    /// </summary>
    // new: a translation of our own tooltip names (they are not the game's text), laid over the English ones
    public Skin WithTranslatedNames(IReadOnlyDictionary<string, Dictionary<string, string>> translated, string source, Action<string> report)
    {
        if (translated.Count == 0)
        {
            return this;
        }
        var names = Copy(NameTable);
        foreach (var (screen, keys) in translated)
        {
            foreach (var (key, name) in keys)
            {
                if (names.TryGetValue(screen, out var into) && into.ContainsKey(key))
                {
                    into[key] = name;
                }
                else
                {
                    report($"names: {source}: no tooltip has the key \"{key}\" under \"{screen}\"; it is ignored");
                }
            }
        }
        return this with { NameTable = names };
    }

    /// <summary>A screen's skin, or an empty one (every element plain).</summary>
    public ScreenSkin Screen(string name) => Screens.TryGetValue(name, out var screen) ? screen : ScreenSkin.Plain;

    private static string Embedded(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"skins/{name}")
            ?? throw new InvalidOperationException($"the host has no built-in {name}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

/// <summary>Where a picture comes from: a game file (all of it, or a part) or a replacement skin's image file.</summary>
/// <param name="File">A file of the game folder (<c>ICSWORDU.BMP</c>, <c>portrait/PCHEAD00.BMP</c>); <c>{0}</c> in it is the element's picture number, so
/// one key names a numbered set (the portraits).</param>
/// <param name="Image">Instead of a game file: an image file beside the skin, a bitmap of 24 bits (with <paramref name="Mask"/>) or 32 bits with alpha.</param>
/// <param name="Mask">The colour (hex RRGGBB) that is see-through, as the original's masked loads have it (00FF00); empty for none.</param>
/// <param name="X">The part's first column (with <see cref="Width"/>).</param>
/// <param name="Y">The part's first row.</param>
/// <param name="Width">The part's width; 0 for the whole picture.</param>
/// <param name="Height">The part's height.</param>
/// <param name="Pointer">The file is a mouse pointer of the game (its own format and pointing pixel).</param>
/// <param name="Movie">The file is a town's panorama movie: <c>{0}</c> is the frame's picture set plus 1 (the town), the frame its picture (the view's turn).</param>
// new: no original counterpart; a skin's data
internal sealed record PictureSource(string File = "", string Image = "", string Mask = "", int X = 0, int Y = 0, int Width = 0, int Height = 0, bool Pointer = false,
    bool Movie = false)
{
    /// <summary>The replacement skin's folder its <see cref="Image"/> is in.</summary>
    [JsonIgnore]
    public string Folder { get; init; } = "";

    /// <summary>
    /// An 8-bit mask picture of the same size: the picture shows only where the mask's byte is one of <see cref="MaskValues"/> picked by the number's
    /// bits (bit n: the n-th value; the spell page's grey over the schools a member lacks).
    /// </summary>
    public string MaskFile { get; init; } = "";

    /// <summary>The mask's values the number's bits pick, in bit order.</summary>
    public List<int> MaskValues { get; init; } = [];

    /// <summary>
    /// The key drawn when this picture's file is not in the game folder, scaled to the item's cells (27 pixels a cell): the pack's picture of an icon
    /// the game has only the large picture of (ItemIcon_DrawInv99_ scales gItemIcon then).
    /// </summary>
    public string CellsFallback { get; init; } = "";

    /// <summary>The number is how many rows of the picture show, from its bottom up (a mana ball filled to its level).</summary>
    public bool Bottom { get; init; }

    /// <summary>The mask as a number, or null.</summary>
    public int? MaskColour => Mask.Length == 0 ? null : int.Parse(Mask, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
}

/// <summary>A game font and the shade table it is coloured by.</summary>
/// <param name="File">The font file (<c>D6FNT47.FNT</c>).</param>
/// <param name="Palette">Its shade table (<c>d6fnt47.p16</c>), or empty: a colour font's bytes are then grey levels to be tinted.</param>
// new: no original counterpart; a skin's data
internal sealed record FontSource(string File, string Palette = "");

/// <summary>Which side of the window a region of the 640 x 480 screen stays at when the window is wider or taller than 4:3.</summary>
// new: no original counterpart; a skin's data
internal enum Anchor
{
    /// <summary>The screen's centre: the whole 640 x 480 stays together.</summary>
    Centre,
    /// <summary>The left side, its rows centred.</summary>
    Left,
    /// <summary>The right side.</summary>
    Right,
    /// <summary>The bottom, its columns centred.</summary>
    Bottom,
}

/// <summary>A part of the 640 x 480 screen anchored to a side of the window (the world's left and right columns and the dialog window at the bottom).</summary>
/// <param name="X">Its first column on the 640 x 480 screen.</param>
/// <param name="Y">Its first row.</param>
/// <param name="Width">Its width.</param>
/// <param name="Height">Its height.</param>
/// <param name="Anchor">Where it stays.</param>
// new: no original counterpart; a skin's data
internal sealed record Region(int X, int Y, int Width, int Height, Anchor Anchor);

/// <summary>The name of what the pointer is on, written centred under the pointer, with a creature's health bar and state line under it.</summary>
/// <param name="Text">The name's font and colour (and the state line's font).</param>
/// <param name="Shadow">The name's shadow colour (hex).</param>
/// <param name="Edge">The bar's frame colour (hex).</param>
/// <param name="Low">The bar's fill (and the state line's colour) at a third of the hit points or less.</param>
/// <param name="Middle">Above a third.</param>
/// <param name="High">Above two thirds.</param>
// new: no original counterpart; a skin's data (DrawTargetName_'s look: font 4, colour 15 with shadow 0xBF, FillArea 0xBF, fills 0x25, 0x3A, 0x4C)
internal sealed record TargetSkin(TextStyle Text, string Shadow = "", string Edge = "000000", string Low = "C02020", string Middle = "C0B020", string High = "20B020");

/// <summary>A picture laid on a screen at a place of the 640 x 480 screen.</summary>
/// <param name="Picture">The picture's key.</param>
/// <param name="X">Its left on the 640 x 480 screen.</param>
/// <param name="Y">Its top.</param>
/// <param name="Frame">A part of a request's frame: not drawn over a screen under the request (the original's request restores only the area it covers).</param>
// new: no original counterpart; a skin's data
internal sealed record Placed(string Picture, int X, int Y, bool Frame = false);

/// <summary>How an element's text is written.</summary>
/// <param name="Font">The font's key; empty: the host's plain letters.</param>
/// <param name="Colour">Hex RRGGBB the letters are tinted by (FFFFFF: the font's own colours).</param>
/// <param name="Align">Left, Centre or Right in the element's place.</param>
/// <param name="X">Columns in from the element's left (or right).</param>
/// <param name="Y">Rows down from the element's top; -1 centres it.</param>
/// <param name="Step">Rows from one line to the next where '~' parts the text (a request's two lines, a save slot's description and date); 0: the font's height and 2.</param>
/// <param name="Small">The font used for a line that does not fit the element's width in <paramref name="Font"/>; still too wide, the line is cut.</param>
/// <param name="Cursor">Written right after the last line, which is placed without it (a text request's cursor); empty for none.</param>
/// <param name="HdSize">In HD text, a factor on the font role's size (0: 1); the original's lettering ignores it.</param>
/// <param name="Fit">In HD text, <c>box</c>: the line's capitals centred in the element's box and its size no larger than the box's height lets the descenders
/// stay in it (our own menus' rows); empty: placed as the original's line.</param>
/// <param name="Tight">In the original's lettering, a line too wide for its room is set with less room between its glyphs (down to none), then narrowed,
/// never cut (the main menu's MULTI-PLAYER CONNECT, v18h); false: cut as the original cuts.</param>
// new: no original counterpart; a skin's data
internal sealed record TextStyle(string Font = "", string Colour = "FFFFFF", string Align = "Left", int X = 1, int Y = -1, int Step = 0, string Small = "",
    string Cursor = "", float HdSize = 0, string Fit = "", bool Tight = false)
{
    /// <summary>The colour as bytes.</summary>
    public (byte R, byte G, byte B) Rgb => Colours.Of(Colour);
}

/// <summary>
/// What an element looks like: the rule matches its command (by name) and, if given, its argument and kind; the first rule that matches wins. A picture key
/// per state (up, over: the pointer is on it, down: pressed or selected); without pictures, plain colours. <c>{0}</c> in a picture key is the argument.
/// </summary>
/// <param name="Command">The command's name (<c>Mode</c>, <c>Option</c>, <c>Tab</c> ...), or <c>*</c> for any; <c>Text</c> for an element without a command.</param>
/// <param name="Argument">The argument it must have, or null for any.</param>
/// <param name="Kind">The element kind it must have (Button, View, Portrait, NameBar, Text), or empty for any.</param>
/// <param name="Up">The picture when neither pointed at nor pressed.</param>
/// <param name="Over">The picture when the pointer is on it (empty: <see cref="Up"/>).</param>
/// <param name="Down">The picture when pressed or selected (empty: <see cref="Up"/>).</param>
/// <param name="Fill">Plain: the fill (hex), and when pressed <see cref="DownFill"/>; empty for none.</param>
/// <param name="DownFill">Plain: the fill when pressed or selected.</param>
/// <param name="OverFill">Plain: the fill when pointed at.</param>
/// <param name="Edge">Plain: the outline (hex), empty for none.</param>
/// <param name="Text">How its text is written; null: not written.</param>
/// <param name="Hidden">Nothing is drawn (the element is only a place to click: the 3D view, a field over a picture of the backdrop).</param>
/// <param name="X">The picture's left, in from the element's left.</param>
/// <param name="Y">The picture's top, down from the element's top.</param>
/// <param name="DownEdge">Plain: the outline when pressed or selected (a save slot chosen).</param>
// new: no original counterpart; a skin's data
internal sealed record ElementRule(string Command = "*", int? Argument = null, string Kind = "", string Up = "", string Over = "", string Down = "", string Fill = "",
    string DownFill = "", string OverFill = "", string Edge = "", TextStyle? Text = null, bool Hidden = false, int X = 0, int Y = 0, string DownEdge = "")
{
    /// <summary>
    /// Pictures drawn on the element from the screen's values named "Command:argument" (an item's icon in a pack cell or a worn slot), placed from the
    /// element's top left; when one is drawn the element's text is not written.
    /// </summary>
    public IconPart? Icon { get; init; }

    /// <summary>
    /// The element's text is the screen's value named "Command@left,top" when there is one (a skill's name for the layout's "skill 5"); its parts below
    /// name their values with <c>{key}</c> for that same name (<c>{key}.level</c>).
    /// </summary>
    public bool TextValue { get; init; }

    /// <summary>Texts on the element from the screen's values, placed from its top left; <c>{key}</c> in a value's name is "Command@left,top".</summary>
    public List<LabelPart> Labels { get; init; } = [];

    /// <summary>Pictures on the element from the screen's images (a save slot's picture), placed from its top left; <c>{argument}</c> in a name is its argument.</summary>
    public List<ImagePart> Images { get; init; } = [];

    /// <summary>Bars on the element from the screen's values (a skill's meter), placed from its top left.</summary>
    public List<FillPart> Fills { get; init; } = [];

    /// <summary>The element's picture is ghosted (refused: one pixel in two in the ghost's grey), this many pixels in from its sides; -1 not.</summary>
    public int Ghost { get; init; } = -1;

    /// <summary>The frame's picture set it must have (a sheet's book: 4 the skills), or null for any.</summary>
    public int? Set { get; init; }

    /// <summary>
    /// Nothing need be drawn on it: the original leaves the place empty as well (an unused cell of a list, a field over the backdrop's own picture). Without
    /// it an element that gets no picture and no text is a gap for the screens' check (<see cref="DrawnAs.Blank"/>).
    /// </summary>
    public bool Empty { get; init; }

    /// <summary>
    /// The parts that must draw something for the screens' check: <c>icon</c> (its value's picture), <c>text</c>, <c>labels</c> (one of its labels at
    /// least): a creation picture's portrait and name, a list's entries. One that draws nothing is a gap (<see cref="DrawnAs.Blank"/>).
    /// </summary>
    public List<string> Needs { get; init; } = [];

    /// <summary>
    /// The width its text is broken at, 0 for none: the dialog window's lines, each too wide broken at its last space that fits and the rest given a line
    /// of its own, the newest lines kept (the elements of the rule in their order are the window's lines).
    /// </summary>
    public int Wrap { get; init; }

    /// <summary>The rows the wrapped lines may fill (the dialog window's four), upward from the last.</summary>
    public int WrapRows { get; init; }

    /// <summary>How its text is written while the pointer is on it (a spell's name in the red font on creation's page), null: as <see cref="ElementRule.Text"/>.</summary>
    public TextStyle? OverText { get; init; }

    /// <summary>How its text is written while it is pressed or chosen (the game room's chosen safeguard), null: as <see cref="ElementRule.Text"/>.</summary>
    public TextStyle? DownText { get; init; }

    /// <summary>Plain: the colour (hex) the element's box is darkened towards first (three parts of it to one of the picture under it), empty for none.</summary>
    public string Shade { get; init; } = "";

    /// <summary>The element's look it must have (a keyword not yet heard is 1), or null for any.</summary>
    public int? Variant { get; init; }

    /// <summary>Whether it applies to an element of this command name, argument, kind and look, on a frame of this picture set.</summary>
    public bool Matches(string command, int argument, string kind, int set = -1, int variant = -1) =>
        (Command == "*" || Command.Equals(command, StringComparison.OrdinalIgnoreCase)) && (Argument is null || Argument == argument)
        && (Kind.Length == 0 || Kind.Equals(kind, StringComparison.OrdinalIgnoreCase)) && (Set is null || Set == set) && (Variant is null || Variant == variant);
}

/// <summary>A screen's skin.</summary>
/// <param name="Background">The colour (hex) behind everything (the borders of a wider window).</param>
// new: no original counterpart; a skin's data
internal sealed partial record ScreenSkin(string Background = "000000")
{
    /// <summary>No pictures: every element plain.</summary>
    public static ScreenSkin Plain { get; } = new();

    /// <summary>The parts anchored to the window's sides; none: the whole screen centred.</summary>
    public List<Region> Regions { get; init; } = [];

    /// <summary>The pictures laid first, in order.</summary>
    public List<Placed> Backdrop { get; init; } = [];

    /// <summary>The element rules, the first that matches wins.</summary>
    public List<ElementRule> Elements { get; init; } = [];

    /// <summary>More pictures laid by the frame's picture set (a sheet's book: its page), after <see cref="Backdrop"/>; keyed by the set's number.</summary>
    public Dictionary<string, List<Placed>> Sets { get; init; } = [];

    /// <summary>The party's panels drawn on each member's portrait element (the world, the hub and the sheet show the party at the right), or null.</summary>
    public MemberPanelSkin? Members { get; init; }

    /// <summary>
    /// Where the party's panels go on a screen whose layout has no member elements (the save screen, a request: the original leaves its party column shown),
    /// or null: none drawn there.
    /// </summary>
    public PartyColumn? Party { get; init; }

    /// <summary>The dialog window's lines (the world), or null.</summary>
    public DialogSkin? Dialog { get; init; }

    /// <summary>Texts of the screen's values, at places of the 640 x 480 screen.</summary>
    public List<LabelPart> Labels { get; init; } = [];

    /// <summary>Pictures of the screen's values, at places of the 640 x 480 screen.</summary>
    public List<IconPart> Icons { get; init; } = [];

    /// <summary>Pictures of the screen's images (a save slot's picture of the view), at places of the 640 x 480 screen.</summary>
    public List<ImagePart> Images { get; init; } = [];

    /// <summary>Texts of each member's values, placed from its portrait element's top left (the party column's boxes).</summary>
    public List<LabelPart> MemberLabels { get; init; } = [];

    /// <summary>Pictures of each member's values, placed from its portrait element's top left.</summary>
    public List<IconPart> MemberIcons { get; init; } = [];

    /// <summary>Texts of the steered member's values, at places of the 640 x 480 screen (the left column's box).</summary>
    public List<LabelPart> SteeredLabels { get; init; } = [];

    /// <summary>Pictures of the steered member's values, at places of the 640 x 480 screen.</summary>
    public List<IconPart> SteeredIcons { get; init; } = [];

    /// <summary>The dead portrait's key, numbered by <c>MemberPanel.DeadPortrait</c>; empty: the living portrait stays.</summary>
    public string DeadPortrait { get; init; } = "";

    /// <summary>Where the world's small view is drawn on a screen (the sheet's: our renderer's view from the scene's camera), or null.</summary>
    public BodyBox? View { get; init; }

    /// <summary>Where the steered member's body is drawn (the left column's box: our renderer's small view of its model), or null.</summary>
    public BodyBox? Body { get; init; }

    /// <summary>
    /// Where a screen's 3D pictures are drawn, by their values' names (<c>keeper</c>: a building's keeper, <c>creation</c>: the member being made; the
    /// left box's <c>body</c> goes in <see cref="Body"/>): our renderer draws each model from its camera into its box.
    /// </summary>
    public Dictionary<string, BodyBox> Models { get; init; } = [];

    /// <summary>
    /// The info bar's line (the bottom bar's text, DisplayInfoBarLine_): the screen's value <c>{key}.hover</c> of the element under the pointer, written in
    /// this part's box and style (its <c>value</c> is not used), or null for none.
    /// </summary>
    public LabelPart? InfoBar { get; init; }

    /// <summary>How the name, health bar and state of what the pointer is on are drawn at the pointer (the world's <c>target.*</c> values), or null.</summary>
    public TargetSkin? Target { get; init; }

    /// <summary>The text window's help: the element's under the pointer (its value "Command@left,top.help"), else the screen's <c>help</c>.</summary>
    public TextWindowSkin? TextWindow { get; init; }

    /// <summary>The item box over the view of the list entry under the pointer (its values "Command@left,top.box.*").</summary>
    public ItemBoxSkin? ItemBox { get; init; }
}
