using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using WW.Workshop.Text;

namespace WW.Workshop;

// new: Darklands Restoration's WorkshopTheme builders (Ghost, Primary, Outline, IconText, Key, BetaBadge) and StartPage.Callout (the same author's,
// GPL-3.0; rewrite/PROVENANCE.md), with the small builders every page here uses: a heading, a muted line, a labelled field, a card, a badge
internal static partial class WorkshopTheme
{
    /// <summary>A heading.</summary>
    public static TextBlock Heading(string text, double size = 20) =>
        new() { Text = text, FontSize = size, FontWeight = FontWeight.SemiBold, Foreground = Brush(Text), TextWrapping = TextWrapping.Wrap };

    /// <summary>A quieter line that wraps.</summary>
    public static TextBlock Note(string text, double size = 12) =>
        new() { Text = text, FontSize = size, Foreground = Brush(Muted), TextWrapping = TextWrapping.Wrap };

    /// <summary>The primary action of a page: the accent filled (words only, or <paramref name="icon"/> before them); lighter under the pointer (Apply).</summary>
    public static Button Primary(string text, Action click, string? icon = null, string? tip = null)
    {
        var button = Plain(text, click, tip, icon);
        button.Classes.Add("primary");
        button.Background = Brush(Accent);
        button.Foreground = Brush(OnAccent);
        button.BorderThickness = new Thickness(0);
        button.FontWeight = FontWeight.SemiBold;
        return button;
    }

    /// <summary>A secondary action: outlined (words only, or <paramref name="icon"/> before them).</summary>
    public static Button Plain(string text, Action click, string? tip = null, string? icon = null)
    {
        var button = new Button
        {
            Content = icon is null ? text : IconText(icon, text, 14),
            Padding = new Thickness(12, 6),
            CornerRadius = new CornerRadius(6),
            Background = Brushes.Transparent,
            BorderBrush = Brush(Line2),
            BorderThickness = new Thickness(1),
            Foreground = Brush(Text),
            VerticalAlignment = VerticalAlignment.Center,
        };
        button.Click += (_, _) => click();
        if (tip is not null)
        {
            ToolTip.SetTip(button, tip);
        }
        return button;
    }

    /// <summary>A plain button: no fill until pointed at (the top bar's), an icon and words or an icon alone.</summary>
    public static Button Ghost(string? text, string icon, Action click, string? tip = null)
    {
        var button = Plain(text ?? "", click, tip);
        button.Content = text is null ? WorkshopIcons.Make(icon, 16) : IconText(icon, text, 15);
        button.BorderThickness = new Thickness(0);
        button.Padding = new Thickness(text is null ? 8 : 10, 6);
        return button;
    }

    /// <summary>An icon and words side by side (a button's content).</summary>
    public static Control IconText(string icon, string words, double size = 15) => new StackPanel
    {
        Orientation = Orientation.Horizontal,
        Spacing = 7,
        Children = { WorkshopIcons.Make(icon, size), new TextBlock { Text = words, VerticalAlignment = VerticalAlignment.Center } },
    };

    /// <summary>A keycap (a shortcut's key, quiet).</summary>
    public static Control Key(string key) => new Border
    {
        BorderBrush = Brush(Line2),
        BorderThickness = new Thickness(1, 1, 1, 2),
        CornerRadius = new CornerRadius(4),
        Background = Brush(Surface),
        Padding = new Thickness(5, 0),
        Margin = new Thickness(2, 0),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = key, FontSize = 11, Foreground = Brush(Muted) },
    };

    /// <summary>A shortcut's hint: its words, then its keys as keycaps ("Accept and next" Ctrl Enter).</summary>
    public static StackPanel Shortcut(string words, params string[] keys)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new TextBlock { Text = words, FontSize = 12, Foreground = Brush(Faint), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0) });
        foreach (var key in keys)
        {
            row.Children.Add(Key(key));
        }
        return row;
    }

    /// <summary>The Beta badge with the Workshop's version in its tip; hidden in a release.</summary>
    public static Control BetaBadge()
    {
        var badge = Pill("Beta", Accent, AccentSoft);
        badge.BorderBrush = Brush(Alpha(Accent, 0x80));
        badge.BorderThickness = new Thickness(1);
        badge.CornerRadius = new CornerRadius(4);
        badge.IsVisible = WorkshopVersion.IsBeta;
        ToolTip.SetTip(badge, $"Workshop {WorkshopVersion.Current}: a beta. Packs you save record this version; please report what goes wrong.");
        return badge;
    }

    /// <summary>A small rounded label: <paramref name="words"/> in <paramref name="colour"/> on <paramref name="ground"/>.</summary>
    public static Border Pill(string words, Color colour, Color ground) => new()
    {
        CornerRadius = new CornerRadius(9),
        Padding = new Thickness(7, 0),
        Height = 18,
        VerticalAlignment = VerticalAlignment.Center,
        Background = Brush(ground),
        Child = new TextBlock { Text = words, FontSize = 11.5, FontWeight = FontWeight.Medium, Foreground = Brush(colour), VerticalAlignment = VerticalAlignment.Center },
    };

    /// <summary>A language's badge: its tag's first part in capitals ("FR") on a rounded tile, in the accent when <paramref name="lit"/>.</summary>
    public static Border LanguageBadge(string tag, double size = 32, bool lit = false) => new()
    {
        Width = size,
        Height = size,
        CornerRadius = new CornerRadius(size / 4),
        Background = Brush(Raised),
        Child = new TextBlock
        {
            Text = tag.Split('-')[0].ToUpperInvariant(),
            FontSize = size > 30 ? 12 : 11,
            FontWeight = FontWeight.SemiBold,
            Foreground = Brush(lit ? Accent : Muted),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    /// <summary>A thin progress bar <paramref name="width"/> wide, <paramref name="share"/> of it (0 to 1) filled.</summary>
    public static Border Bar(double share, double width, Color? colour = null) => new()
    {
        Width = width,
        Height = 4,
        CornerRadius = new CornerRadius(2),
        Background = Brush(Line),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new Border
        {
            Height = 4,
            CornerRadius = new CornerRadius(2),
            Background = Brush(colour ?? Accent),
            HorizontalAlignment = HorizontalAlignment.Left,
            Width = width * Math.Clamp(share, 0, 1),
        },
    };

    /// <summary>A label over a control.</summary>
    public static StackPanel Field(string label, Control control) =>
        new() { Spacing = 6, Children = { new TextBlock { Text = label, FontSize = 12, Foreground = Brush(Muted) }, control } };

    /// <summary>A box round <paramref name="child"/> on a raised surface.</summary>
    public static Border Card(Control child) =>
        new() { Background = Brush(Surface), CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 9), Child = child };

    /// <summary>A rounded table: its rows one under the other, a line between them, on the sidebar's ground.</summary>
    public static Border Table(IReadOnlyList<Control> rows)
    {
        var list = new StackPanel();
        for (var k = 0; k < rows.Count; k++)
        {
            list.Children.Add(k < rows.Count - 1 ? Lined(rows[k]) : rows[k]);
        }
        return new Border
        {
            BorderBrush = Brush(Line), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10), Background = Brush(Side), ClipToBounds = true, Child = list,
        };
    }

    /// <summary><paramref name="c"/> with a line under it.</summary>
    public static Border Lined(Control c) => new() { Child = c, BorderBrush = Brush(Line), BorderThickness = new Thickness(0, 0, 0, 1) };

    /// <summary>
    /// A notice, plain to see: an amber alert, a heading, its words and its buttons, on an amber-tinted card (Darklands Restoration's start page callout).
    /// </summary>
    public static Border Notice(string heading, string words, params Button[] buttons)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(0, 10, 0, 0) };
        foreach (var button in buttons)
        {
            row.Children.Add(button);
        }
        var icon = WorkshopIcons.Make("alert", 18, Brush(Warn));
        icon.VerticalAlignment = VerticalAlignment.Top;
        DockPanel.SetDock(icon, Dock.Left);
        return new Border
        {
            Padding = new Thickness(16, 14),
            CornerRadius = new CornerRadius(8),
            Background = Brush(Alpha(Warn, 0x1A)),
            BorderBrush = Brush(Alpha(Warn, 0x55)),
            BorderThickness = new Thickness(1),
            Child = new DockPanel
            {
                Children =
                {
                    icon,
                    new StackPanel
                    {
                        Margin = new Thickness(12, 0, 0, 0),
                        Children =
                        {
                            new TextBlock { Text = heading, FontSize = 14, FontWeight = FontWeight.SemiBold, Foreground = Brush(Text), TextWrapping = TextWrapping.Wrap },
                            new TextBlock { Text = words, FontSize = 12.5, Foreground = Brush(Muted), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0), LineHeight = 18 },
                            row,
                        },
                    },
                },
            },
        };
    }

    /// <summary>A text that opens something when clicked: the accent, underlined, the hand pointer.</summary>
    public static TextBlock Link(string words, Action click, string? tip = null)
    {
        var link = new TextBlock
        {
            Text = words,
            FontSize = 12,
            Foreground = Brush(Accent),
            TextDecorations = TextDecorations.Underline,
            Cursor = new Cursor(StandardCursorType.Hand),
            HorizontalAlignment = HorizontalAlignment.Left,
        };
        if (tip is not null)
        {
            ToolTip.SetTip(link, tip);
        }
        link.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(link).Properties.IsLeftButtonPressed)
            {
                click();
            }
        };
        return link;
    }
}
