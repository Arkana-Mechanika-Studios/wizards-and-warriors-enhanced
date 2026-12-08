namespace WW.Core.Scripts;

/// <summary>
/// A script did what the original treats as fatal: it reported the error and stopped the game (<c>D6Err_</c>). The C# stops the run with this exception at the
/// same place; it also stops where the original would read or write outside its tables (a stand-in for what memory happened to hold).
/// </summary>
// orig: D6Err_ (winmain.c); called by ExecuteCode_ (npc.c) and GMExecuteCode_ (guild.c) on bad operands
public sealed class ScriptFault(string message) : Exception(message);
