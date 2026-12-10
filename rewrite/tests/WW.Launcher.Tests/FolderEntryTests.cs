using WW.Runner.Menus;
using WW.Launcher;
using static WW.Launcher.LauncherScreen;

namespace WW.Launcher.Tests;

// new: the ways a game folder gets into the launcher (the Browse dialog's answer, typing, pasting, dropping), driven through the screen with paths a
// player really has: spaces and an ampersand (D:\GOG Games\W&W); and the texts the page shows about it, which must read whole
public sealed class FolderEntryTests
{
    private const string Ampersand = @"D:\GOG Games\W&W";

    private static (LauncherScreen Screen, LauncherModel Model, ScriptedSurface Surface, Canvas Canvas) Open(ScriptedSurface surface, GameSettings? settings = null)
    {
        var context = Machines.Context(settings ?? new GameSettings(), found: [Ampersand]);
        var model = new LauncherModel(context);
        var screen = new LauncherScreen(model, context, surface);
        var canvas = new Canvas(surface.Size.Width, surface.Size.Height);
        screen.Render(canvas);
        return (screen, model, surface, canvas);
    }

    private static void Send(LauncherScreen screen, Canvas canvas, params LauncherInput[] inputs)
    {
        foreach (var input in inputs)
        {
            screen.Handle(input);
            screen.Render(canvas);
        }
    }

    private static Rect Browse(LauncherScreen screen) => screen.Area(Kind.Row, 0, Part.Browse);

    private static LauncherInput[] Click(Rect area) =>
        [new PointerPressed(area.X + (area.Width / 2), area.Y + (area.Height / 2)), new PointerReleased(area.X + (area.Width / 2), area.Y + (area.Height / 2))];

    [Theory]
    [InlineData(@"D:\GOG Games\W&W")]
    [InlineData(@"D:\GOG Games\W&W\")]
    public void TheDialogsAnswerIsTheGameFolderWhateverItsShape(string answer)
    {
        var (screen, model, surface, canvas) = Open(new ScriptedSurface { Picked = answer });
        Send(screen, canvas, Click(Browse(screen)));
        Assert.True(model.CanPlay);
        Assert.Equal(Ampersand, model.GameFolder);
        Assert.Equal(Ampersand, model.GameFolderChecked);
        Assert.NotNull(surface.Asked);
    }

    [Fact]
    public void ATypedPathWithSpacesAndAnAmpersandIsKeptWhole()
    {
        var (screen, model, _, canvas) = Open(new ScriptedSurface { HasDialog = false });
        Send(screen, canvas, Click(Browse(screen)));
        // the text arrives in pieces, as SDL delivers it (a space and an ampersand each come as text input)
        Send(screen, canvas, new TextTyped(@"D:\GOG"), new TextTyped(" "), new TextTyped("Games"), new TextTyped(@"\W"), new TextTyped("&"), new TextTyped("W"), new KeyPressed(LauncherKey.Enter));
        Assert.Equal(Ampersand, model.GameFolder);
        Assert.True(model.CanPlay);
    }

    [Theory]
    [InlineData("\"D:\\GOG Games\\W&W\"\r\n")]
    [InlineData("D:\\GOG Games\\W&W\r\nsecond line the clipboard also held")]
    [InlineData("  D:\\GOG Games\\W&W  ")]
    public void APastedPathIsCleanedAndAnyLineAfterTheFirstIsIgnored(string clipboard)
    {
        var (screen, model, _, canvas) = Open(new ScriptedSurface { HasDialog = false, ClipboardText = clipboard });
        Send(screen, canvas, Click(Browse(screen)));
        Send(screen, canvas, new KeyPressed(LauncherKey.Paste), new KeyPressed(LauncherKey.Enter));
        Assert.Equal(Ampersand, model.GameFolder);
        Assert.True(model.CanPlay);
    }

    [Fact]
    public void ADroppedFolderIsTheGameFolderAndEndsATypingInProgress()
    {
        var (screen, model, surface, canvas) = Open(new ScriptedSurface { HasDialog = false });
        Send(screen, canvas, Click(Browse(screen)));
        Send(screen, canvas, new TextTyped(@"C:\half typed"));
        Assert.True(screen.Editing);
        Send(screen, canvas, new PathDropped(Ampersand));
        Assert.False(screen.Editing);
        Assert.False(surface.Typing);
        Assert.Equal(Ampersand, model.GameFolder);
        Assert.True(model.CanPlay);
    }

    [Fact]
    public void ADroppedFolderWithNoGameSaysSoAndTheMessageReadsWhole()
    {
        var (screen, model, _, canvas) = Open(new ScriptedSurface());
        var folder = @"D:\Some long folder name\with another long part\and one more\W&W";
        Send(screen, canvas, new PathDropped(folder));
        Assert.False(model.CanPlay);
        Assert.Contains("holds no Wizards & Warriors", screen.Message);
        var lines = screen.NoticeLines;
        Assert.True(lines.Count <= 2);
        Assert.DoesNotContain(lines, l => l.Contains('…'));                                  // nothing is cut: only broken between lines
        Assert.Equal(Squeezed(screen.Message!), Squeezed(string.Concat(lines)));
    }

    private static string Squeezed(string text) => text.Replace(" ", "");

    [Theory]
    [InlineData(LauncherReason.FirstRun, "Welcome. Check the folders, then press Play.")]
    [InlineData(LauncherReason.GameNotFound, "Wizards & Warriors was not found. Browse to your Wizards & Warriors folder (the one with deep6.exe).")]
    public void TheReasonLinesReadWholeOnTwoLinesAtMost(LauncherReason reason, string start)
    {
        var context = Machines.Context(Machines.WithGame(), reason: reason);
        if (reason == LauncherReason.GameNotFound)
        {
            context = context with { CheckGameFolder = _ => null };
        }
        var screen = new LauncherScreen(new LauncherModel(context), context, new ScriptedSurface());
        screen.Render(new Canvas(1280, 720));
        var lines = screen.NoticeLines;
        Assert.InRange(lines.Count, 1, 2);
        Assert.DoesNotContain(lines, l => l.Contains('…'));                                  // nothing is cut: the words are only broken between lines
        Assert.StartsWith(start, string.Join(" ", lines));
    }

    /// <summary>
    /// A game folder whose deep6.exe is refused (neither the GOG build nor a copy of it edited only in its text and data) cannot play: the notice says why
    /// when the launcher opens on it, and again when the player drops such a folder; the sentence reads whole (only the file's hash may be cut).
    /// </summary>
    [Fact]
    public void AFolderWhoseExeIsRefusedCannotPlayAndTheNoticeSaysWhy()
    {
        const string Sentence = "deep6.exe: the code (BEGTEXT) differs from the GOG build's. Only the GOG build, or a copy of it with only its text and data edited, "
            + "is supported";
        const string Refusal = Sentence + " (SHA-256 0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef; the GOG build's "
            + "bff2964ab38c21f333486fdb6dc0319573d0a0f7756777c15df424ba124ecf6c).";
        var context = Machines.Context(Machines.WithGame(), reason: LauncherReason.GameNotFound, found: [Ampersand]) with { ExeRefusal = _ => Refusal };
        var model = new LauncherModel(context);
        Assert.Equal(Machines.Game, model.GameFolderChecked);
        Assert.Equal(Refusal, model.ExeRefusal);
        Assert.False(model.CanPlay);
        var surface = new ScriptedSurface();
        var screen = new LauncherScreen(model, context, surface);
        var canvas = new Canvas(surface.Size.Width, surface.Size.Height);
        screen.Render(canvas);
        Assert.StartsWith(Squeezed(Sentence), Squeezed(string.Concat(screen.NoticeLines)));
        Send(screen, canvas, new PathDropped(Ampersand));
        Assert.False(model.CanPlay);
        Assert.Equal(Refusal, screen.Message);
        Assert.Contains("not supported", ExeRefusedHint);
    }

    [Fact]
    public void AFolderHoldingLudmeistersModNamesItOnItsLine()
    {
        var plain = Machines.Context(Machines.WithGame(), reason: LauncherReason.GameNotFound, found: [Ampersand]);
        var context = plain with { ModName = _ => "Ludmeister mod v1.1" };
        var model = new LauncherModel(context);
        Assert.True(model.CanPlay);
        Assert.Equal("Ludmeister mod v1.1", model.ModName);
        var status = new LauncherScreen(model, context, new ScriptedSurface()).GameFolderStatus();
        Assert.EndsWith(", with Ludmeister mod v1.1.", status);
        var without = new LauncherModel(plain);
        Assert.Null(without.ModName);
        Assert.DoesNotContain("Ludmeister", new LauncherScreen(without, plain, new ScriptedSurface()).GameFolderStatus());
        // a refused exe names no mod
        Assert.Null(new LauncherModel(context with { ExeRefusal = _ => "refused" }).ModName);
    }

    [Fact]
    public void TheGameFolderRowsHintsTellWhatToDo()
    {
        Assert.Contains("Browse", NoGameFoundHint);
        Assert.Contains("deep6.exe", NoGameInFolderHint);
        Assert.Contains("Browse", GogFolderGoneHint);
    }

    [Fact]
    public void FolderOfTakesAFilesFolderAndAnEndingSeparatorOff()
    {
        Assert.Equal(Ampersand, FolderOf(Ampersand + @"\"));
        Assert.Equal(@"D:\", FolderOf(@"D:\"));
        Assert.Equal("first", CleanPath("\"first\"\r\nsecond"));
    }
}
