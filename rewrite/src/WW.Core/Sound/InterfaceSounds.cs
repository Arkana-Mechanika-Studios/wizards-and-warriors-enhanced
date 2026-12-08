namespace WW.Core.Sound;

/// <summary>
/// The interface's sounds: numbers of the game's sound list (MONSOUND.DAT) that the screens play with no place (<c>Audio__WavePlay_(sfxHandle[n], 0)</c>), heard
/// at the master volume only.
/// </summary>
// orig: _sfxHandle (soundefx.c); the screens' loops read its words 22 to 26, 42 to 44 and 666 to 673
public static class InterfaceSounds
{
    /// <summary>A refusal: what was asked cannot be done (ERROR1, the file's SFX_RQERROR).</summary>
    public const int Refuse = 22;

    /// <summary>A button or a field is clicked (ONYXCLICK, SFX_RQBUTTON).</summary>
    public const int Click = 23;

    /// <summary>A request's button is clicked (ONYXCLICK again, SFX_RQDONE).</summary>
    public const int Done = 24;

    /// <summary>A request opens, a level is gained (BELL12, SFX_RQREADY).</summary>
    public const int Ready = 25;

    /// <summary>A book's page is turned (INVSELECT1, SFX_RQPAGE).</summary>
    public const int Page = 26;

    /// <summary>The next or the previous member is chosen (PCNEXT, SFX_PCNEXT).</summary>
    public const int NextMember = 42;

    /// <summary>A member is chosen by its portrait, an item picked (PCSELECT, SFX_PCCHANGE).</summary>
    public const int SelectMember = 43;

    /// <summary>A spell is learnt (SPELL4, SFX_GETSPELL).</summary>
    public const int LearnSpell = 44;

    /// <summary>The town's buildings' welcomes, played once on entering: the smithy, the magic shop, the temple, the tavern, the town hall, the dojo, the pawn shop, the shipyard.</summary>
    // orig: InitSmit_ (townsmit.c), InitMage_ (townmage.c), InitTemple_ (towntmpl.c), InitTavern_ (towntvrn.c)
    // orig: InitHall_ (townhall.c), InitDojo_ (towndojo.c), InitPawn_ (townpawn.c), InitYard_ (townyard.c)
    public const int Smithy = 666, MagicShop = 667, Temple = 668, Tavern = 669, TownHall = 670, Dojo = 671, PawnShop = 672, Shipyard = 673;
}
