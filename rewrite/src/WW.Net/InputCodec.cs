using WW.HostApi;

namespace WW.Net;

/// <summary>
/// A frame's input on the wire (up, from a player's host to the session's host): every field of <see cref="FrameInput"/>, little-endian, in a fixed order.
/// A full input each frame (about 30 bytes): the recording's tape codes only the changed fields, but a lost or reordered message must not change the next.
/// </summary>
// new: no original counterpart; the original sent each act as its own DirectPlay message (about 160 kinds, network.c), the session sends the input
public static class InputCodec
{
    /// <summary>Writes <paramref name="input"/>.</summary>
    public static void Write(BinaryWriter w, in FrameInput input)
    {
        w.Write(input.FrameNumber);
        w.Write(input.ElapsedMilliseconds);
        w.Write(input.PressedButtons);
        w.Write(input.MouseX);
        w.Write(input.MouseY);
        w.Write(input.PickedObjectId);
        w.Write((byte)input.Pointer);
        var typed = input.Typed.ToArray();
        w.Write((byte)typed.Length);
        w.Write(typed);
        w.Write(input.MouseMoveX);
        w.Write(input.MouseMoveY);
        w.Write((byte)input.HotKey);
        w.Write(input.SafeModeOverride);
        w.Write((byte)input.Commands);
        w.Write(input.WideColumns);
        w.Write((byte)input.PickSource);
    }

    /// <summary>Reads an input <see cref="Write"/> wrote.</summary>
    public static FrameInput Read(BinaryReader r)
    {
        var (frame, elapsed, buttons, x, y, picked) = (r.ReadUInt32(), r.ReadUInt32(), r.ReadUInt16(), r.ReadInt16(), r.ReadInt16(), r.ReadInt32());
        var pointer = (PointerButtons)r.ReadByte();
        var typed = r.ReadBytes(r.ReadByte());
        return new FrameInput(frame, elapsed, buttons, x, y, picked)
        {
            Pointer = pointer,
            Typed = TypedKeys.Of(new string([.. typed.Select(b => (char)b)])),
            MouseMoveX = r.ReadInt16(),
            MouseMoveY = r.ReadInt16(),
            HotKey = (WalkHotKey)r.ReadByte(),
            SafeModeOverride = r.ReadBoolean(),
            Commands = (WalkCommands)r.ReadByte(),
            WideColumns = r.ReadInt16(),
            PickSource = (PickSource)r.ReadByte(),
        };
    }

    private const WalkCommands HeldCommands = WalkCommands.YAxisHeld | WalkCommands.ViewDistanceIn | WalkCommands.ViewDistanceOut;
    private const PointerButtons HeldButtons = PointerButtons.LeftHeld | PointerButtons.RightHeld;

    // Steering can be superseded by newer motion, but must never repeat when
    // the guest stops sending updates or changes its destination.
    internal static bool HasAction(in FrameInput input) =>
        (input.Pointer & ~HeldButtons) != 0 || (input.PressedButtons & OneShotButtons) != 0 ||
        (input.Commands & ~(HeldCommands | WalkCommands.StrategicStep)) != 0 || input.HotKey != default || input.Typed.Count != 0;

    // Only motion can be folded into the next input. A press must keep its own target and modifiers.
    internal static FrameInput AddMotion(in FrameInput earlier, in FrameInput later)
    {
        return later with
        {
            ElapsedMilliseconds = earlier.ElapsedMilliseconds + later.ElapsedMilliseconds,
            MouseMoveX = (short)Math.Clamp(earlier.MouseMoveX + later.MouseMoveX, short.MinValue, short.MaxValue),
            MouseMoveY = (short)Math.Clamp(earlier.MouseMoveY + later.MouseMoveY, short.MinValue, short.MaxValue),
        };
    }

    /// <summary>What a player's host sends while it has nothing new: the last input's held keys and pointer, nothing pressed or typed.</summary>
    public static FrameInput Held(in FrameInput last) => last with
    {
        Pointer = last.Pointer & HeldButtons,
        Typed = default,
        MouseMoveX = 0,
        MouseMoveY = 0,
        HotKey = default,
        Commands = last.Commands & HeldCommands,
        PressedButtons = last.Commands.HasFlag(WalkCommands.StrategicStep) ? (ushort)0 : (ushort)(last.PressedButtons & ~OneShotButtons),
    };

    // These buttons act once per press.
    private const ushort OneShotButtons = (ushort)(WalkButtons.Use | WalkButtons.Jump | WalkButtons.FightClock | WalkButtons.Pass | WalkButtons.Disarm
        | WalkButtons.CenterView | WalkButtons.CloseWindow);
}
