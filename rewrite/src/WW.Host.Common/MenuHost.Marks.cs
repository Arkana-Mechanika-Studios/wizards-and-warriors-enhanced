using System.Globalization;
using System.Text;
using WW.Host.Common.Ui;
using WW.HostApi;
using WW.Runner.Menus;
using WW.Runner.Assets;
using WW.Recording.Marks;

namespace WW.Host.Common;

// new: the host's glitch marker (Ctrl-F11) and inspect box (Ctrl-F10) on every screen the program draws (the walk, the front end, the town, the load screen, the
// options book, the movies): the game waits, the player clicks the spot and types a note, and the mark joins the next problem report
// (rewrite/public/the project's design notes, the project's design notes and "Inspect 2")
internal sealed partial class MenuHost
{
    // the marks of this run are kept on disk as they are made (PendingMarks) and packed into the next problem report, whichever run makes it
    private readonly string _run = PendingMarks.NewRun();
    private int _marksMade;
    private MarkDraft? _marking;
    private Mode _markFrom;                                   // the mode the marker was opened in: the game goes on there
    private bool _inspecting;                                 // the inspect box is on (it follows the player from screen to screen)
    private (string Text, long Until)? _notice;               // a line the tools say on the screen, briefly
    private const long NoticeMs = 3000, SessionEndMs = 10000;     // a session's end (the host lost, a kick) stays longer: the player reads why (v19b)

    // the last picture the host drew outside the walk (a screen or a movie): what the marker, the inspect box and the report's picture work on
    private IWalkDrawing? _shownDrawing;
    private ScreenFrame _shownFrame;
    private TextureImage? _shownMovie;
    private MovieCaption? _shownCaption;
    private string _shownName = "";

    // draws a 2D screen of the host's own and keeps it for the tools
    private void Show(IWalkDrawing drawing, in ScreenFrame frame, string name, (int X, int Y)? cursor = null)
    {
        drawing.Screen(frame, cursor);
        (_shownDrawing, _shownFrame, _shownMovie, _shownName) = (drawing, frame, null, name);
        CheckReturn(frame);
    }

    // draws a movie's picture and keeps it for the tools
    private void ShowMovie(IWalkDrawing drawing, TextureImage picture, MovieCaption? caption, string name)
    {
        drawing.Movie(picture, caption);
        (_shownDrawing, _shownMovie, _shownCaption, _shownName) = (drawing, picture, caption, name);
    }

    /// <summary>
    /// A scripted run (<c>--mark-at FRAME:X,Y:NOTE</c>) opens the marker after FRAME frames of a walk, clicks the window pixel X,Y, types NOTE and presses Enter;
    /// <c>tN:X,Y:NOTE</c> does it after N turns of the host's loop outside the walk (the front end, the town, the load screen, a movie).
    /// </summary>
    public (uint Frame, int X, int Y, string Note, bool Turns)? MarkAt { get; init; }

    /// <summary>With <see cref="MarkAt"/>: the folder the run writes the inspect box's picture (<c>inspect.png</c>) and the marker's (<c>marker.png</c>) to (the software renderer's).</summary>
    public string? MarkPictureFolder { get; init; }

    // the scripted mark: the inspect box shown once, the marker opened, the click, the note typed and Enter, as a player would do them
    private void ScriptedMark(IMarkSurface surface)
    {
        var (_, x, y, note, _) = MarkAt!.Value;
        surface.Inspecting = true;
        var pick = surface.DrawAgain((x, y), null);                       // the pick under the point first (the box shows the last picture's)
        surface.DrawAgain((x, y), surface.InspectOver((x, y)));
        SavePicture(surface, "inspect.png");
        surface.Inspecting = false;
        BeginMark(surface);
        var marking = _marking!;
        var point = surface.ScreenPoint((x, y));
        pick = surface.DrawAgain((x, y), canvas => MarkLayer(canvas, marking, point));
        marking.AddSpot((x, y), pick);
        marking.Type(note);
        surface.DrawAgain((x, y), canvas => MarkLayer(canvas, marking, point));
        SavePicture(surface, "marker.png");
        Keyed(marking, (char)13);
    }

    // the picture the software renderer last drew, into the scripted run's picture folder
    private void SavePicture(IMarkSurface surface, string name)
    {
        if (MarkPictureFolder is { } folder)
        {
            Directory.CreateDirectory(folder);
            var (width, height, rgba) = surface.Drawing.Picture;
            File.WriteAllBytes(Path.Combine(folder, name), PngWriter.Encode(width, height, rgba));
        }
    }

    // the keys of the two tools, read each turn: Ctrl-F10 the inspect box, Ctrl-F11 the marker; on every screen, and never silent where one cannot work
    private void InspectKeys()
    {
        var (inspect, mark) = (_window.TakeInspectAsked(), _window.TakeMarkAsked());
        if (_mode is Mode.Done || (!inspect && !mark))
        {
            return;
        }
        if (inspect)
        {
            _inspecting = !_inspecting;
            Console.WriteLine("inspect: the box is " + (_inspecting ? "on" : "off"));
            if (_inspecting && Surface() is null)
            {
                Say("inspect: nothing is drawn yet; the box shows with the first picture");
            }
        }
        if (mark && _mode != Mode.Marking)
        {
            if (Surface() is { } surface)
            {
                BeginMark(surface);
            }
            else
            {
                Say("mark: nothing is drawn yet; try again when a picture shows");
            }
        }
    }

    // a line the tools say: on the log, and on the screen for a few seconds (drawn over the next pictures)
    private void Say(string text, long ms = NoticeMs)
    {
        Console.WriteLine(text);
        _notice = (text, Environment.TickCount64 + ms);
    }

    // the picture the marker, the inspect box and the report work on now: the walk's while it plays, the marker's own while it is open, else the last screen or
    // movie the host drew; null before the first picture
    private IMarkSurface? Surface()
    {
        if (_marking is { } marking)
        {
            return marking.Surface;
        }
        if (_session is { } session && _mode == Mode.Playing)
        {
            return session;
        }
        if (_mode is Mode.Settings or Mode.GameMenu or Mode.Players && _pausedUnder is { } under && _menuLayer is { } layer)
        {
            return new MenuOverView(under, layer, $"{_mode switch { Mode.Settings => "settings", Mode.Players => "player list", _ => "in-game menu" }} over {under.ScreenName}");
        }
        if (_shownDrawing is not { } drawing)
        {
            return null;
        }
        var (frame, movie, caption) = (_shownFrame, _shownMovie, _shownCaption);
        Action<(int X, int Y)> redraw = movie is { } picture ? _ => drawing.Movie(picture, caption) : cursor => drawing.Screen(frame, cursor);
        var name = movie is null ? $"{_shownName}: {frame.Kind}" : _shownName;
        return new ScreenView(_window, drawing, name, RecordingLine(), hasInterface: movie is null, redraw);
    }

    // what the recording says of a screen outside a walk: it holds walks' frames only (the front end's turns are not in it)
    private string RecordingLine()
    {
        var (walk, frame, _) = _recorder.Position;
        return walk == 0
            ? "outside a walk, before this run's first walk: the recording holds no frame of this screen (a replay cannot reach it)"
            : $"outside a walk: the recording stands at the end of walk {walk}, frame {frame}; it holds no frame of this screen (a replay reaches that frame, not this screen)";
    }

    // the inspect box and the notice over the screens the host draws itself (the walk draws its own box each frame)
    private void ApplyOverlay()
    {
        if (_session is { } session)
        {
            session.Inspecting = _inspecting;
        }
        if (_mode is Mode.Playing or Mode.Marking)
        {
            return;
        }
        var drawing = _session?.Drawing ?? _menuDrawing;
        var box = _inspecting && _shownDrawing is not null ? Surface()?.InspectOver(_window.MousePixel) : null;
        var notice = _notice is { } said && Environment.TickCount64 < said.Until ? said.Text : null;
        drawing.Over = box is null && notice is null ? null : canvas =>
        {
            box?.Invoke(canvas);
            if (notice is not null)
            {
                InterfaceFacts.Box(canvas, drawing.Skin, notice.Split(WW.Runner.Mods.ModsAtLoad.NoticeBreak), (8, 440));
            }
        };
    }

    // Ctrl-F11: the game is paused where it stands (no frame is played while the marker is open) and the picture is kept
    private void BeginMark(IMarkSurface surface)
    {
        surface.Inspecting = _inspecting;
        (int Width, int Height, byte[] Rgba)? picture = surface.Screenshot() is { } shot ? shot with { Rgba = (byte[])shot.Rgba.Clone() } : null;     // the live picture is drawn over while marking
        _marking = new MarkDraft(_recorder.Position, picture, surface.CameraLine(), surface.ScreenName, surface.RendererName, _window.Pixels, surface);
        _markFrom = _mode;
        _window.TextInput(true);
        Console.WriteLine($"mark: the game is paused at {surface.ScreenName} (recording: walk {_marking.At.Walk}, frame {_marking.At.Frame})");
        if (picture is null)
        {
            Say("mark: no picture yet, the mark holds no screenshot");
        }
        Enter(Mode.Marking);
    }

    // a turn of the marker: the control keys (Enter adds the mark, Escape drops it, Backspace takes a character or, with none, a spot back), the text typed
    // (the window's text events: any character), a left click adds a spot, a right click removes the one it is on; the picture is drawn again with the marks over it
    private void MarkTurn()
    {
        var (marking, surface) = (_marking!, _marking!.Surface);
        marking.Type(_window.TakeText());
        foreach (var key in _window.TakeTyped())
        {
            if (Keyed(marking, key))
            {
                return;
            }
        }
        var (clicked, rightClicked, cursor) = (_window.TakeClick(), _window.TakeRightClick(), _window.MousePixel);
        if (rightClicked)
        {
            marking.RemoveSpotAt(cursor);
        }
        var screenPoint = surface.ScreenPoint(cursor);
        var pick = surface.DrawAgain(cursor, canvas => MarkLayer(canvas, marking, screenPoint));
        if (clicked)
        {
            marking.AddSpot(cursor, pick);
        }
        Rest();
    }

    // a control key typed in the marker; true when the marker ended (the mark added or dropped)
    private bool Keyed(MarkDraft marking, char key)
    {
        switch (marking.Key(key))
        {
            case MarkOutcome.Dropped:
                Console.WriteLine("mark: dropped");
                EndMark();
                return true;
            case MarkOutcome.Added:
                AddMark(marking);
                EndMark();
                return true;
            default:
                return false;
        }
    }

    // what the marker draws over the picture: a cross at each spot, the box of instructions with the note typed so far (wrapped inside the box), and the inspect box
    // where it is on
    private static void MarkLayer(ICanvas canvas, MarkDraft marking, (int X, int Y) pointer)
    {
        var (surface, skin) = (marking.Surface, marking.Surface.Drawing.Skin);
        foreach (var spot in marking.Spots)
        {
            if (skin?.Placement is not null)
            {
                skin.InspectCross(canvas, (spot.ScreenX, spot.ScreenY));
            }
            else
            {
                canvas.Fill(spot.WindowX - 6, spot.WindowY, spot.WindowX + 6, spot.WindowY, (255, 90, 60));
                canvas.Fill(spot.WindowX, spot.WindowY - 6, spot.WindowX, spot.WindowY + 6, (255, 90, 60));
            }
        }
        InterfaceFacts.Box(canvas, skin, marking.BoxLines(InterfaceFacts.Measure(skin)), (-14, -14), MarkDraft.BoxWidth);
        if (surface.Inspecting)
        {
            InterfaceFacts.Box(canvas, skin, surface.FactsAt(pointer, surface.LastPick).Lines(), pointer);
        }
    }

    // the mark is kept on disk at once (its pictures: the whole picture, a crop at each spot, and what is under each spot), to join the next report
    private void AddMark(MarkDraft marking)
    {
        var number = ++_marksMade;
        var files = new Dictionary<string, byte[]>();
        var picture = "";
        if (marking.Picture is { } shot)
        {
            picture = MarkBook.PictureName(number);
            files[picture] = PngWriter.Encode(shot.Width, shot.Height, shot.Rgba);
        }
        var spots = new List<MarkSpot>();
        foreach (var (spot, at) in marking.Spots.Select((s, i) => (s, i + 1)))
        {
            var crop = "";
            if (marking.Picture is { } whole)
            {
                crop = MarkBook.CropName(number, at);
                files[crop] = MarkPictures.Crop(whole.Rgba, whole.Width, whole.Height, spot.WindowX / (double)Math.Max(1, marking.Window.Width), spot.WindowY / (double)Math.Max(1, marking.Window.Height));
            }
            spots.Add(new MarkSpot(spot.WindowX, spot.WindowY, spot.ScreenX, spot.ScreenY, crop, spot.Facts));
        }
        var mark = new GlitchMark(number, marking.At.Walk, marking.At.Frame, marking.At.Hash.ToString("X16", CultureInfo.InvariantCulture), marking.Note.Text, marking.Renderer,
            marking.Window.Width, marking.Window.Height, marking.Screen, marking.Camera, picture, spots);
        try
        {
            PendingMarks.Save(_settingsPath, _run, mark, files);
            Console.WriteLine($"mark: {number} added ({spots.Count} spot(s)) and kept on disk for the next report: {mark.Note}");
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            Say("mark: could not be kept on disk: " + e.Message);
        }
    }

    // the game goes on where it stopped: the walk, or the screen the marker was opened over (drawn again without the marker's box, which a screen that is not
    // redrawn every turn would keep showing)
    private void EndMark()
    {
        var (from, marking) = (_markFrom, _marking!);
        _window.TextInput(false);
        marking.Surface.DrawAgain(_window.MousePixel, null);
        _marking = null;
        if (from == Mode.Playing)
        {
            Resume();
            return;
        }
        _turnClock.Restart();
        Enter(from);
    }

    // the program ends: glitch marks not yet in a report are said, and a report is offered (not in a scripted run, nor where no window shows)
    private void OfferPendingMarks()
    {
        var count = PendingMarks.Count(_settingsPath);
        if (count == 0 || MarkAt is not null || ReportAt is not null || _scripted || LauncherHost.NoLauncher(_ => null, []))
        {
            return;
        }
        var (number, folder) = (count.ToString(CultureInfo.InvariantCulture), PendingMarks.FolderBeside(_settingsPath));
        Console.WriteLine("report: " + MenuTexts.English.Of("notice.marksUnreported.text", number, folder));
        if (_backend.Ask(_window, _texts["notice.marksUnreported.title"], _texts.Of("notice.marksUnreported.text", number, folder)))
        {
            MakeReport();
        }
    }
}
