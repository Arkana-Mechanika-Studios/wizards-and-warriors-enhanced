namespace WW.HostApi;

/// <summary>A plain colour, one byte per channel (the game keeps its fog colour as a 24-bit 0x00RRGGBB integer; the runner unpacks it).</summary>
/// <param name="R">Red, 0..255.</param>
/// <param name="G">Green, 0..255.</param>
/// <param name="B">Blue, 0..255.</param>
// orig: Color__24to16_ (color.c) reads red from bits 16..23, green from 8..15 and blue from 0..7 of the 24-bit colour
public readonly record struct SceneColor(byte R, byte G, byte B);
