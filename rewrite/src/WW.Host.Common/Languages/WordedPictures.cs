using WW.Runner.Mods;

namespace WW.Host.Common.Languages;

/// <summary>
/// The game's pictures with English words drawn in them that this program shows (rewrite/packaging/the project's design notes): a language
/// pack translates one by carrying its own <c>textures/NAME.png</c>. The Deep7 Workshop lists them (its Pictures dialog) with where each shows and the
/// version that first showed it, so a pack made for an older version sees the new ones (<see cref="TextHistory"/>). Only the pictures the classic skin
/// loads are here (a test keeps it so); the game's pictures that this program does not draw (the old save page's buttons) are not.
/// </summary>
// new: v18a
public static class WordedPictures
{
    /// <summary>A picture with words.</summary>
    /// <param name="File">The game's file, as the skin names it (<c>config/cfg_gfx.bmp</c>).</param>
    /// <param name="Words">The English words drawn in it.</param>
    /// <param name="Where">Where it shows.</param>
    /// <param name="Since">The version that first showed it (<see cref="TextHistory.First"/>: shown since language packs came).</param>
    // new: v18a
    public sealed record Picture(string File, string Words, string Where, string Since)
    {
        /// <summary>Its name in a pack: <c>textures/NAME.png</c> replaces it (lower case, no ending: <c>config/cfg_gfx</c>).</summary>
        public string Name => ModShelf.PictureNameOfFile(File);

        /// <summary>The pack's file that replaces it, from the pack's top.</summary>
        public string PackFile => $"textures/{Name}.png";
    }

    private const string Book = "the options book (the classic look's settings)";
    private const string SaveBook = "the classic look's save book";
    private const string Request = "a question box's button (the classic look's requests: leave the game, overwrite a save ...)";

    /// <summary>The pictures, the options book's first, then the save book's, the request boxes', the multiplayer's.</summary>
    public static IReadOnlyList<Picture> All { get; } =
    [
        new("config/cfg_game.bmp", "Options Menu; the tabs Game, Graphics, Sound, Keys; the Game page's labels", Book + ", its Game page", TextHistory.First),
        new("config/cfg_gfx.bmp", "Options Menu; the tabs; the Graphics page's labels", Book + ", its Graphics page", TextHistory.First),
        new("config/cfg_snd.bmp", "Options Menu; the tabs; the Sound page's labels", Book + ", its Sound page", TextHistory.First),
        new("config/cfg_key.bmp", "Options Menu; the tabs; the Keys page's labels", Book + ", its Keys page", TextHistory.First),
        new("config/dflt_up.bmp", "Defaults", Book + ", the Defaults button", TextHistory.First),
        new("config/dflt_dn.bmp", "Defaults", Book + ", the Defaults button pressed", TextHistory.First),
        new("config/keydlg.bmp", "Press desired key...", Book + ", the Keys page's box while a key is changed", TextHistory.First),
        new("savegfx/r_screen.bmp", "Restore Game", SaveBook + ", its title when loading", TextHistory.First),
        new("savegfx/s_screen.bmp", "Save Game", SaveBook + ", its title when saving", TextHistory.First),
        new("YESUP.BMP", "Yes", Request, TextHistory.First),
        new("YESDP.BMP", "Yes", Request + ", pressed", TextHistory.First),
        new("NOUP.BMP", "No", Request, TextHistory.First),
        new("NODP.BMP", "No", Request + ", pressed", TextHistory.First),
        new("OKUP.BMP", "OK", Request, TextHistory.First),
        new("OKDP.BMP", "OK", Request + ", pressed", TextHistory.First),
        new("MPC.BMP", "Multiplayer (the emblem's lettering)", "the multiplayer screens' background: the wizard, the game room, their notices", "1.2.0"),
        new("NOTREADY.BMP", "Not Ready", "the game room's seat of a player not ready yet", "1.2.0"),
    ];

    /// <summary>The pictures a pack made for <paramref name="packVersion"/> (its "base") has not seen (<see cref="TextHistory.IsNewer"/>).</summary>
    public static IReadOnlyList<Picture> NewSince(string? packVersion) => [.. All.Where(p => TextHistory.IsNewer(p.Since, packVersion))];
}
