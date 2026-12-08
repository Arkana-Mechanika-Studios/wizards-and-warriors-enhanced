namespace WW.Core.SpellAnimation;

/// <summary>
/// One piece of a storm record (64 bytes): a falling rock or ice shard, a breath's or cloud's flame, a ball or bomb (piece 0) and its trail (pieces 1 to 31), a
/// ring's spark. The fields are the original's by place; what <see cref="Speed"/>, <see cref="Life"/> and <see cref="Previous"/> hold depends on the family.
/// </summary>
// orig: _g_StormSpells (spelleff.c); a record's +0x14 + 64 * n, read from StormSpell_HandleBits_ and the other families' functions
public sealed class StormPiece
{
    /// <summary>The spell the piece lands (+0), -1 once landed or none.</summary>
    public int Spell;

    /// <summary>The caster (+4), -1 none.</summary>
    public int Owner;

    /// <summary>The target (+8), -1 none; a creature the piece met replaces it.</summary>
    public int Target;

    /// <summary>Where the piece was a frame ago (+0x0C); a trail's piece keeps its size in <c>X</c>.</summary>
    public Vec3 Previous;

    /// <summary>Where the piece is (+0x18).</summary>
    public Vec3 Position;

    /// <summary>+0x24: a storm piece's fall speed, a breath's flame's travelled length (then its fade time), a bomb's fall time, a trail's rise speed, a cloud's
    /// fade time.</summary>
    public float Speed;

    /// <summary>The piece's flags (+0x28, the byte; cleared as the whole word): <see cref="Alive"/>, <see cref="Hit"/>, <see cref="Fading"/>, <see cref="InWater"/>.</summary>
    public int Flags;

    /// <summary>The piece's animation frame (+0x2C).</summary>
    public int Frame;

    /// <summary>Which way the piece moves (+0x30).</summary>
    public Vec3 Direction;

    /// <summary>+0x3C: a breath's flame's length, a ball's or bomb's speed, a trail's life, a cloud's flame's age.</summary>
    public float Life;

    /// <summary>The piece is in use.</summary>
    public const int Alive = 1;

    /// <summary>The piece met something this frame (it lands, or ends).</summary>
    public const int Hit = 4;

    /// <summary>The flame is fading out.</summary>
    public const int Fading = 8;

    /// <summary>The ball met water.</summary>
    public const int InWater = 0x10;

    /// <summary>A trail piece's size (it shares <see cref="Previous"/>'s <c>X</c>).</summary>
    public float Size
    {
        get => Previous.X;
        set => Previous = Previous with { X = value };
    }

    /// <summary>The piece as zeroes (the record's <c>memset_</c>).</summary>
    public void Clear()
    {
        Spell = Owner = Target = Flags = Frame = 0;
        Previous = Position = Direction = default;
        Speed = Life = 0f;
    }
}

/// <summary>
/// One storm record (2,204 bytes): a storm, a breath, a cloud, a fire bomb, a ball, or a ring of sparks, with its 32 pieces and what drives them. The kinds share
/// the fields by place; their meaning per family is named on each.
/// </summary>
// orig: _g_StormSpells (spelleff.c); 32 records of 0x89C bytes, read from StormSpell_New_ and the other families' functions
public sealed class StormRecord
{
    /// <summary>The number of pieces.</summary>
    public const int PieceCount = 32;

    /// <summary>The caster (+0), -1 none.</summary>
    public int Owner;

    /// <summary>The target (+4), -1 none.</summary>
    public int Target;

    /// <summary>The spell (+8), -1 none (the lightning storm's one landing clears it).</summary>
    public int Spell;

    /// <summary>The pieces alive (+0x0C).</summary>
    public int Count;

    /// <summary>The time not yet spent on new pieces (+0x10).</summary>
    public float Timer;

    /// <summary>The pieces (+0x14).</summary>
    public StormPiece[] Pieces { get; } = [.. Enumerable.Range(0, PieceCount).Select(_ => new StormPiece())];

    /// <summary>The matrix's first row (+0x814): across the way.</summary>
    public Vec3 Side;

    /// <summary>The matrix's second row (+0x820).</summary>
    public Vec3 Up;

    /// <summary>The matrix's third row (+0x82C): the way the pieces go.</summary>
    public Vec3 Forward;

    /// <summary>Where it starts (+0x838): the caster's hand or mouth, a storm's sky point.</summary>
    public Vec3 Start;

    /// <summary>Where it goes (+0x844): the target's body.</summary>
    public Vec3 End;

    /// <summary>The time between new pieces (+0x850); also a breath's landing reach.</summary>
    public float Interval;

    /// <summary>A storm piece's least speed (+0x854).</summary>
    public float LeastSpeed;

    /// <summary>The pieces' speed (+0x858); a storm piece's most speed.</summary>
    public float Speed;

    /// <summary>A storm's or cloud's spread (+0x85C).</summary>
    public float Spread;

    /// <summary>How long it lasts (+0x860); also a breath's and cloud's spell strength.</summary>
    public float Duration;

    /// <summary>Its age (+0x864), counted by the frame.</summary>
    public float Age;

    /// <summary>A cloud's age (+0x868), counted by its own frame.</summary>
    public float CloudAge;

    /// <summary>The effect kind it was made as (+0x86C).</summary>
    public int Kind;

    /// <summary>The record is in use (+0x870).</summary>
    public int InUse;

    /// <summary>The word <c>EFX_Init_</c> passes (+0x874): the kind again.</summary>
    public short KindWord;

    /// <summary>The time not yet spent on the pieces' animation frames (+0x878).</summary>
    public float FrameTimer;

    /// <summary>The caster's attach point it starts from (+0x87C), -1 none; a cloud's number among its kind's (0 for the extra ones).</summary>
    public int Attach;

    /// <summary>+0x880: a breath's sideways direction; a cloud's centre.</summary>
    public Vec3 Across;

    /// <summary>A breath's sweep turns back (+0x88C).</summary>
    public int SweepBack;

    /// <summary>A breath's sweep, -512 to 512 (+0x890).</summary>
    public float Sweep;

    /// <summary>A second age (+0x894), counted by the frame and read by no rule.</summary>
    public float Age2;

    /// <summary>A cloud has reached its target (+0x898).</summary>
    public int Arrived;

    /// <summary>A cloud's centre (it shares <see cref="Across"/>).</summary>
    public Vec3 Centre
    {
        get => Across;
        set => Across = value;
    }

    /// <summary>The record as zeroes (<c>StormSpell_Clear_</c>'s <c>memset_</c>).</summary>
    public void Clear()
    {
        Owner = Target = Spell = Count = Kind = InUse = Attach = SweepBack = Arrived = 0;
        KindWord = 0;
        Timer = Interval = LeastSpeed = Speed = Spread = Duration = Age = CloudAge = FrameTimer = Sweep = Age2 = 0f;
        Side = Up = Forward = Start = End = Across = default;
        ClearPieces();
    }

    /// <summary>The first piece not alive from <paramref name="first"/> on (0, or 1 for a trail behind piece 0), or none.</summary>
    // orig: StormSpell_CreateBits_ (spelleff.c); its search, which every family's piece maker repeats inline
    public StormPiece? FreePiece(int first)
    {
        for (var i = first; i < PieceCount; i++)
        {
            if ((Pieces[i].Flags & StormPiece.Alive) == 0)
            {
                return Pieces[i];
            }
        }
        return null;
    }

    /// <summary>The pieces as zeroes (the <c>memset_</c> of the 2,048 bytes at +0x14 every maker does).</summary>
    public void ClearPieces()
    {
        foreach (var p in Pieces)
        {
            p.Clear();
        }
    }
}
