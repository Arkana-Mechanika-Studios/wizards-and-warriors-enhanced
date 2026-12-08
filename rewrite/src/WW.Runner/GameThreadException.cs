namespace WW.Runner;

/// <summary>The game failed on its thread; <see cref="Exception.InnerException"/> is what it threw. Raised by <see cref="GameRunner.Advance"/>.</summary>
// new: no original counterpart (the original crashes the process); carries a game-thread failure to the host instead of a hang
public sealed class GameThreadException(Exception inner)
    : Exception("the game failed on its thread: " + inner.Message, inner);

/// <summary>
/// Thrown inside the game when its runner is disposed while it waits for input: it unwinds every screen on the stack, running their
/// <c>finally</c> blocks, and ends the game thread. Game code never catches it (it never catches <see cref="Exception"/> broadly).
/// </summary>
// new: no original counterpart; the runner's own stop, so that a host can drop a game at any frame
public sealed class GameThreadStoppedException() : Exception("the runner was disposed");
