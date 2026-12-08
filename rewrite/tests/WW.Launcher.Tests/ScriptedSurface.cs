using WW.Launcher;

namespace WW.Launcher.Tests;

// new: a launcher surface that plays a script of inputs and keeps what was presented (tests only)
internal sealed class ScriptedSurface(int width = 1280, int height = 720) : ILauncherSurface
{
    private readonly Queue<LauncherInput[]> _script = new();

    /// <summary>The frames presented, last one kept.</summary>
    public uint[]? Last { get; private set; }

    /// <summary>How many frames were presented.</summary>
    public int Frames { get; private set; }

    /// <summary>Whether typed-text input is on.</summary>
    public bool Typing { get; private set; }

    /// <summary>The text the clipboard holds.</summary>
    public string? ClipboardText { get; set; }

    /// <summary>The folder dialog's answer (null for cancelled); the dialog is absent when <see cref="HasDialog"/> is false.</summary>
    public string? Picked { get; set; }

    /// <summary>The surface offers a folder dialog.</summary>
    public bool HasDialog { get; set; } = true;

    /// <summary>What the dialog was asked: its title and where it opened.</summary>
    public (string Title, string Start)? Asked { get; private set; }

    public (int Width, int Height) Size { get; } = (width, height);

    public ScriptedSurface Then(params LauncherInput[] inputs)
    {
        _script.Enqueue(inputs);
        return this;
    }

    public void Present(ReadOnlySpan<uint> pixels)
    {
        Last = pixels.ToArray();
        Frames++;
    }

    public IReadOnlyList<LauncherInput> Wait() => _script.Count > 0 ? _script.Dequeue() : [new CloseRequested()];

    public void TextInput(bool on) => Typing = on;

    public string? Clipboard() => ClipboardText;

    public Func<string, string, string?>? PickFolder => HasDialog ? (title, start) =>
    {
        Asked = (title, start);
        return Picked;
    } : null;
}
