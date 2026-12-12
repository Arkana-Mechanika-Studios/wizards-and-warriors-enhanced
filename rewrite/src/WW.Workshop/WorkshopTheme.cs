using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;

namespace WW.Workshop;

/// <summary>
/// The Workshop's look, after Darklands Restoration's: a neutral dark tool, near-black and greys, one muted gold accent for focus, selection and the
/// primary actions, green for a translated text, amber for a warning, red for a problem; Inter as the UI font on a 12 / 13 / 15 / 20 scale; the game's own
/// look only inside the preview; the launcher's painting and Cinzel title on the start page. The colour of each kind of chip in a text.
/// </summary>
// new: Darklands Restoration's Darklands.Workshop.WorkshopTheme (the same author's, GPL-3.0; rewrite/PROVENANCE.md): its palette, fonts and Fluent keys;
// the painting and the title face are this program's launcher's
internal static partial class WorkshopTheme
{
    /// <summary>The window's ground.</summary>
    public static readonly Color Bg = Color.Parse("#151618");

    /// <summary>The sidebar's, the top bar's and the status line's ground.</summary>
    public static readonly Color Side = Color.Parse("#1b1c1f");

    /// <summary>A text box's ground.</summary>
    public static readonly Color Surface = Color.Parse("#202125");

    /// <summary>A raised surface (a badge, a keycap's ground, a card).</summary>
    public static readonly Color Raised = Color.Parse("#26282c");

    /// <summary>A line under the pointer.</summary>
    public static readonly Color Hover = Color.Parse("#2c2e33");

    /// <summary>A line between parts.</summary>
    public static readonly Color Line = Color.Parse("#2f3136");

    /// <summary>A stronger line (a box's or a button's border).</summary>
    public static readonly Color Line2 = Color.Parse("#3a3c42");

    /// <summary>The text.</summary>
    public static readonly Color Text = Color.Parse("#e8e8ea");

    /// <summary>A quieter text.</summary>
    public static readonly Color Muted = Color.Parse("#a0a2a8");

    /// <summary>The quietest text (headings of columns, the status line).</summary>
    public static readonly Color Faint = Color.Parse("#6e7178");

    /// <summary>The accent.</summary>
    public static readonly Color Accent = Color.Parse("#c9a24a");

    /// <summary>The accent, darker (pressed).</summary>
    public static readonly Color AccentDark = Color.Parse("#8a6a2a");

    /// <summary>The accent as a soft fill (a chosen line, the badges).</summary>
    public static readonly Color AccentSoft = Color.FromArgb(0x24, 0xC9, 0xA2, 0x4A);

    /// <summary>A text translated.</summary>
    public static readonly Color Ok = Color.Parse("#4fa46a");

    /// <summary>A warning.</summary>
    public static readonly Color Warn = Color.Parse("#d9a03f");

    /// <summary>An error.</summary>
    public static readonly Color Bad = Color.Parse("#e0564e");

    /// <summary>An error's words on a tint of it (the Check button's count).</summary>
    public static readonly Color BadLight = Color.Parse("#ef8a83");

    /// <summary>The words on the accent (a primary button's).</summary>
    public static readonly Color OnAccent = Color.Parse("#17140c");

    /// <summary>A break chip (<c>&lt;br&gt;</c>, <c>&lt;page&gt;</c>).</summary>
    public static readonly Color ChipBreak = Color.Parse("#8a8d94");

    /// <summary>A pack variable or a choice (<c>{ -hero }</c>, <c>{ $n -&gt; … }</c>).</summary>
    public static readonly Color ChipOption = Color.Parse("#7aa7e0");

    /// <summary>An argument (<c>{ $arg0 }</c>).</summary>
    public static readonly Color ChipName = Color.Parse("#8fc79c");

    /// <summary>A literal (<c>{"{"}</c>).</summary>
    public static readonly Color ChipLiteral = Color.Parse("#c9a24a");

    /// <summary>The UI font: Inter (bundled), with the platform's usual faces after it.</summary>
    public static readonly FontFamily UiFont = new("avares://WW.Workshop/Assets/Fonts#Inter, Segoe UI Variable Text, Segoe UI, Cantarell, Noto Sans, sans-serif");

    /// <summary>The start page's title face: the launcher's Cinzel.</summary>
    public static readonly FontFamily TitleFont = new("avares://WW.Workshop/Assets/Fonts#Cinzel, Georgia, serif");

    /// <summary>A brush of a colour.</summary>
    public static IBrush Brush(Color c) => new SolidColorBrush(c);

    /// <summary><paramref name="c"/> with the opacity <paramref name="alpha"/> (0 to 255).</summary>
    public static Color Alpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    /// <summary>The theme's resources and styles on the application: the Fluent theme's own keys, so every control takes the colours.</summary>
    public static void Apply(Application app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.RequestedThemeVariant = ThemeVariant.Dark;
        var r = app.Resources;
        r["SystemAccentColor"] = Accent;
        r["SystemAccentColorLight1"] = Accent;
        r["SystemAccentColorLight2"] = Accent;
        r["SystemAccentColorDark1"] = AccentDark;
        r["SolidBackgroundFillColorBase"] = Bg;
        r["ApplicationPageBackgroundThemeBrush"] = Brush(Bg);
        r["ContentControlThemeFontFamily"] = UiFont;
        r["ControlContentThemeFontSize"] = 13.0;
        foreach (var state in new[] { "", "PointerOver", "Focused" })
        {
            r["TextControlBackground" + state] = Brush(Surface);
            r["TextControlForeground" + state] = Brush(Text);
            r["TextControlPlaceholderForeground" + state] = Brush(Faint);
        }
        r["TextControlBorderBrush"] = Brush(Line2);
        r["TextControlBorderBrushPointerOver"] = Brush(Line2);
        r["TextControlBorderBrushFocused"] = Brush(Accent);
        r["TextControlSelectionHighlightColor"] = Brush(Alpha(Accent, 0x70));
        r["ButtonBackground"] = Brush(Raised);
        r["ButtonBackgroundPointerOver"] = Brush(Hover);
        r["ButtonBackgroundPressed"] = Brush(Line2);
        r["ButtonForeground"] = Brush(Text);
        r["ButtonForegroundPointerOver"] = Brush(Text);
        r["ButtonForegroundPressed"] = Brush(Text);
        r["ButtonBorderBrush"] = Brush(Line2);
        r["ButtonBorderBrushPointerOver"] = Brush(Line2);
        r["ListBoxItemBackgroundPointerOver"] = Brush(Hover);
        r["ListBoxItemBackgroundSelected"] = Brush(AccentSoft);
        r["ListBoxItemBackgroundSelectedPointerOver"] = Brush(Alpha(Accent, 0x38));
        r["ListBoxItemBackgroundSelectedPressed"] = Brush(Alpha(Accent, 0x38));
        r["ComboBoxBackground"] = Brush(Surface);
        r["ComboBoxBackgroundPointerOver"] = Brush(Hover);
        r["ComboBoxForeground"] = Brush(Text);
        r["ComboBoxBorderBrush"] = Brush(Line2);
        r["ComboBoxDropDownBackground"] = Brush(Raised);
        r["CheckBoxCheckBackgroundFillChecked"] = Brush(Accent);
        r["CheckBoxCheckBackgroundFillCheckedPointerOver"] = Brush(Accent);
        r["CheckBoxCheckBackgroundStrokeChecked"] = Brush(Accent);
        r["CheckBoxCheckGlyphForegroundChecked"] = Brush(Bg);
        r["CheckBoxCheckGlyphForegroundCheckedPointerOver"] = Brush(Bg);
        r["MenuFlyoutPresenterBackground"] = Brush(Raised);
        r["MenuFlyoutPresenterBorderBrush"] = Brush(Line2);
        r["ToolTipBackground"] = Brush(Raised);
        r["ToolTipForeground"] = Brush(Text);
        r["ToolTipBorderBrush"] = Brush(Line2);
        ChosenLines(app);
        // a primary button under the pointer or pressed: the accent lighter or darker, its words dark (the theme would turn it grey)
        foreach (var (state, ground) in new[] { (":pointerover", Color.Parse("#d8b35c")), (":pressed", AccentDark) })
        {
            app.Styles.Add(new Style(x => x.OfType<Button>().Class("primary").Class(state).Template().Name("PART_ContentPresenter"))
            {
                Setters = { new Setter(ContentPresenter.BackgroundProperty, Brush(ground)), new Setter(ContentPresenter.ForegroundProperty, Brush(OnAccent)) },
            });
        }
    }

    // a chosen line of a list: a soft accent, its words as they are (the Fluent theme fills it with the accent and turns the words dark)
    private static void ChosenLines(Application app)
    {
        foreach (var (also, brush) in new[] { ((string?)null, Brush(AccentSoft)), (":pointerover", Brush(Alpha(Accent, 0x38))), (":pressed", Brush(Alpha(Accent, 0x38))) })
        {
            app.Styles.Add(new Style(x =>
            {
                var item = x.OfType<ListBoxItem>().Class(":selected");
                return (also is null ? item : item.Class(also)).Template().Name("PART_ContentPresenter");
            })
            {
                Setters = { new Setter(ContentPresenter.BackgroundProperty, brush) },
            });
        }
        app.Styles.Add(new Style(x => x.OfType<ListBoxItem>().Class(":selected")) { Setters = { new Setter(ListBoxItem.ForegroundProperty, Brush(Text)) } });
    }

    /// <summary>The program's icon (the game's own, embedded), or null.</summary>
    public static WindowIcon? Icon()
    {
        using var stream = typeof(WorkshopTheme).Assembly.GetManifestResourceStream("icon.ico");
        return stream is null ? null : new WindowIcon(stream);
    }

    /// <summary>The program's icon as a picture (the top bar's and the banner's emblem), or null.</summary>
    public static Bitmap? Emblem => LazyEmblem.Value;

    private static readonly Lazy<Bitmap?> LazyEmblem = new(LoadEmblem);

    // the largest picture of the icon file
    private static Bitmap? LoadEmblem()
    {
        using var stream = typeof(WorkshopTheme).Assembly.GetManifestResourceStream("icon.ico");
        return stream is null ? null : new Bitmap(stream);
    }

    /// <summary>
    /// The start page's banner: a strip of the launcher's painting (its middle band, where the party fights; the painted title above it left out), shared
    /// with the launcher's resources, never a copy.
    /// </summary>
    public static IImage Banner => LazyBanner.Value;

    private static readonly Lazy<IImage> LazyBanner = new(LoadBanner);

    // the painting's band from a quarter of its height to two thirds
    private static CroppedBitmap LoadBanner()
    {
        using var stream = AssetLoader.Open(new Uri("avares://WW.Workshop/Assets/banner.png"));
        var painting = new Bitmap(stream);
        var size = painting.PixelSize;
        return new CroppedBitmap(painting, new PixelRect(0, size.Height / 4, size.Width, (size.Height * 2 / 3) - (size.Height / 4)));
    }
}
