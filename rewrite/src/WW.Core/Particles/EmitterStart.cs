namespace WW.Core.Particles;

/// <summary>What an effect starts an emitter with: its type, up to three pictures (-1: the type's), flags added to the type's, and the scale of its sizes and speeds.</summary>
/// <param name="Type">The emitter type (below 31).</param>
/// <param name="Texture0">The first picture's set, -1 the type's.</param>
/// <param name="Texture1">The second's.</param>
/// <param name="Texture2">The third's.</param>
/// <param name="Flags">Flags added to the type's (the effects add <see cref="EmitterFlags.Endless"/> to the emitters they stop themselves).</param>
/// <param name="Scale">The scale of its sizes, speeds, scatter and fall.</param>
// orig: jp_CreateEmitter_ (jhp_part.c); its arguments but the place and the direction, as each caller in spelleff.c pushes them
public readonly record struct EmitterStart(int Type, int Texture0 = -1, int Texture1 = -1, int Texture2 = -1, EmitterFlags Flags = 0, float Scale = 1f);
