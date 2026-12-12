using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace WW.Workshop;

/// <summary>The Workshop's application: the Fluent theme, dark, in the Workshop's colours and font (WorkshopTheme), and its one window.</summary>
// new: Darklands Restoration's Darklands.Workshop.WorkshopApp (the same author's, GPL-3.0; rewrite/PROVENANCE.md), its folders in WorkshopPlaces
internal sealed class WorkshopApp : Application
{
    /// <inheritdoc />
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        // the translation box's editor (AvaloniaEdit) draws its parts with its own styles
        Styles.Add(new Avalonia.Markup.Xaml.Styling.StyleInclude(new Uri("avares://WW.Workshop/")) { Source = new Uri("avares://AvaloniaEdit/Themes/Fluent/AvaloniaEdit.xaml") });
        WorkshopTheme.Apply(this);
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var (file, notice) = WorkshopSettings.Here();
            var settings = WorkshopSettings.Load(file, notice);
            desktop.MainWindow = new WorkshopWindow(WorkshopPlaces.Here(settings), settings, desktop.Args ?? []);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
