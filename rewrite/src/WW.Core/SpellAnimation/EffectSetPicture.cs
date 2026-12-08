namespace WW.Core.SpellAnimation;

/// <summary>
/// The size of an effect-cache set's pictures and whether the set is compressed: a plain set's pictures are sprites (<c>drawSprite_</c>), a compressed set's
/// are encoded runs drawn at a size in screen pixels (<c>DrawTransAnim_</c>). Presentation's: only the draw halves read it.
/// </summary>
/// <param name="Width">The pictures' width in pixels (a plain set's first sprite's +0, a compressed set's first word).</param>
/// <param name="Height">Their height (+4, the second word).</param>
/// <param name="Compressed">The set is compressed: the effect cache holds no sprites for it (<c>sprites</c> 0), only the encoded pictures.</param>
// orig: FXC_GetItemData_ (efxcache.c), Anim_Load_, Anim_Compressed_Load_ (animtex.c); the set record's sprites and trans
public readonly record struct EffectSetPicture(int Width, int Height, bool Compressed);
