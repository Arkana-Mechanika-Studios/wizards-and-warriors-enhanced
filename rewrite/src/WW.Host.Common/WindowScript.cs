using System.Globalization;

namespace WW.Host.Common;

/// <summary>One step of an input script: at <paramref name="Ms"/> milliseconds after the window opened, what the window is given.</summary>
/// <param name="Ms">The time, in milliseconds after the window opened.</param>
/// <param name="Action">move, click, rclick, hold, release, down, up, press, type or mark.</param>
/// <param name="X">The pointer's place (move, click, rclick, hold, release), in the window's units.</param>
/// <param name="Y">The pointer's place.</param>
/// <param name="Text">The key's name (down, up, press: SDL's names, e.g. Up, Return, Escape, Left Shift), the text typed (type) or the mark's name (mark).</param>
// new: no original counterpart; a check's driver of a real window without a person
public sealed record WindowStep(long Ms, string Action, int X, int Y, string Text);

/// <summary>
/// A script of window input by the wall's time (<c>--input-script FILE</c>): a line a step, "MS ACTION ARGUMENTS", MS the milliseconds after the window opened,
/// lines starting with # and empty lines skipped; the file is followed as it grows (a step added later whose time has passed is given at once). Actions: <c>move X Y</c>, <c>click X Y</c>, <c>rclick X Y</c> (the pointer there, then the button down and up),
/// <c>hold X Y</c> and <c>release X Y</c> (the left button down there, and up),
/// <c>down KEY</c>, <c>up KEY</c>, <c>press KEY</c> (down and up), <c>type TEXT</c> (each character's key pressed; the rest of the line), <c>mark NAME</c> (only
/// the log's line "input: mark NAME", for a tool that takes the window's picture then). The steps go to the window as its own events would, so two programs
/// of a session can be driven at once without a person and without the system's pointer or keyboard; the time is the wall's, as the network's is, unlike the
/// scripted runs' turn clocks (--menu-keys, --menu-clicks).
/// </summary>
// new: no original counterpart (v17b: the two-copy multiplayer check)
public sealed class WindowScript
{
    private readonly List<WindowStep> _pending = [];
    private readonly string? _path;
    private long _read;              // the bytes of the followed file read so far

    private WindowScript(string? path) => _path = path;

    /// <summary>The steps not given yet, in their time's order.</summary>
    public IReadOnlyList<WindowStep> Pending => _pending;

    /// <summary>Reads a script's text.</summary>
    /// <exception cref="FormatException">A line is not a step (its number in the message).</exception>
    public static WindowScript Parse(string text)
    {
        var script = new WindowScript(null);
        script.Add(text);
        return script;
    }

    /// <summary>
    /// A script file followed as it grows: its lines now, and each whole line added to it later (<see cref="Follow"/>), a step whose time has passed given at
    /// once; a person or a tool drives the window a step at a time (time 0: now).
    /// </summary>
    public static WindowScript Following(string path)
    {
        var script = new WindowScript(path);
        script.Follow();
        return script;
    }

    /// <summary>The followed file's lines added since the last reading (whole lines only); nothing for a parsed script.</summary>
    /// <exception cref="FormatException">A new line is not a step.</exception>
    public void Follow()
    {
        if (_path is null || !File.Exists(_path))
        {
            return;
        }
        using var file = new FileStream(_path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        if (file.Length <= _read)
        {
            return;
        }
        file.Position = _read;
        var bytes = new byte[file.Length - _read];
        file.ReadExactly(bytes);
        var whole = Array.LastIndexOf(bytes, (byte)'\n') + 1;
        _read += whole;
        Add(System.Text.Encoding.UTF8.GetString(bytes, 0, whole));
    }

    // a text's steps among the pending ones (a stable order: steps of the same time keep the script's)
    private void Add(string text)
    {
        var lines = text.Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }
            _pending.Add(Step(line) ?? throw new FormatException($"input script line {i + 1}: \"{line}\" is not a step"));
        }
        var ordered = _pending.OrderBy(s => s.Ms).ToList();
        _pending.Clear();
        _pending.AddRange(ordered);
    }

    // a line's step, or null when it is not one
    private static WindowStep? Step(string line)
    {
        var parts = line.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var ms))
        {
            return null;
        }
        var (action, rest) = (parts[1].ToLowerInvariant(), parts[2]);
        switch (action)
        {
            case "move" or "click" or "rclick" or "hold" or "release":
                var xy = rest.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                return xy.Length == 2 && int.TryParse(xy[0], CultureInfo.InvariantCulture, out var x) && int.TryParse(xy[1], CultureInfo.InvariantCulture, out var y)
                    ? new WindowStep(ms, action, x, y, "") : null;
            case "down" or "up" or "press" or "mark":
                return new WindowStep(ms, action, 0, 0, rest.Trim());
            case "type":
                return new WindowStep(ms, action, 0, 0, line[(line.IndexOf(" type ", StringComparison.OrdinalIgnoreCase) + 6)..]);
            default:
                return null;
        }
    }

    /// <summary>The steps due by <paramref name="ms"/> that were not given yet, in order.</summary>
    public IReadOnlyList<WindowStep> Due(long ms)
    {
        var count = _pending.FindIndex(s => s.Ms > ms) is var later and >= 0 ? later : _pending.Count;
        var due = _pending.GetRange(0, count);
        _pending.RemoveRange(0, count);
        return due;
    }
}
