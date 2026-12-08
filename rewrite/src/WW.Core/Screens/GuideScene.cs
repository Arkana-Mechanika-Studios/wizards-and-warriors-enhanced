using WW.Core.Composition;

namespace WW.Core.Screens;

/// <summary>
/// The guide's scene over the hub at a new game: the village's guide (guildmaster 21, Gareth) greets the steered member, his script says its lines in the
/// dialog window under the hub's view, each shown while its voice plays (the guide's speech files), and its EXIT, or Escape, ends the scene; the hub then
/// runs. Clicks do nothing but hold the dialog's skull.
/// </summary>
// orig: Deep6GarethTown_ (townhub.c); its loop: GMUpdate_, ProcessMouseIO_(2) (the skull's fields: ShopScrollDialog_), CheckDialogQueue_,
// CheckSFXQueue_ and CheckShopMsgQueue_, then IO_KeyDown_(1) (Escape) sets gGameState 2; it runs while gGameState is not 2
// orig: InitGareth_ (townhub.c): InitDialogWindow_, LoadAnim_(24), GMInitSpoke_, GMInitGM_(21), GMGreet_(gConPC); C# BuildingTalk
// tests: GuideSceneTests
public sealed class GuideScene : IBuildingSeams
{
    /// <summary>The guide's guildmaster number (<c>GMInitGM_(0x15)</c>).</summary>
    public const int Guildmaster = 21;

    /// <summary>The guide's keeper model (<c>LoadAnim_(0x18)</c>: <c>gareth.mdl</c>).</summary>
    public const int Keeper = 24;

    private const byte Escape = 0x1B;

    /// <summary>The guide greets <paramref name="member"/> (the member steered).</summary>
    // orig: InitGareth_ (townhub.c); GMGreet_(gConPC) after GMInitGM_
    public GuideScene(Func<IBuildingSeams, BuildingTalk> talk, int member)
    {
        Talk = talk(this);
        Talk.Greet(member);
    }

    /// <summary>The guide's talk: his script, his lines said.</summary>
    public BuildingTalk Talk { get; }

    /// <summary>The dialog's skull, held to read the earlier lines.</summary>
    public DialogDrag Dialog { get; } = new();

    /// <summary>The scene is over (the script's EXIT or Escape: <c>gGameState</c> 2).</summary>
    public bool Left { get; private set; }

    /// <summary>The rules the script called that are not ported, by name.</summary>
    public List<string> Asked { get; } = [];

    /// <summary>
    /// One pass of the scene's loop: the voice's time, the script's frame, the skull held (<paramref name="onSkull"/>: the pointer is on the hub's skull), the
    /// message queue and the speech queue, then Escape among <paramref name="typed"/> ends the scene.
    /// </summary>
    // orig: Deep6GarethTown_ (townhub.c); GMUpdate_, ProcessMouseIO_, CheckDialogQueue_, IO_KeyDown_(1)
    public void Turn(ScreenPointer pointer, bool onSkull, int elapsedMs, IReadOnlyList<byte> typed)
    {
        if (Left)
        {
            return;
        }
        Talk.Hear(elapsedMs);
        Talk.Frame(elapsedMs);
        if (Dialog.Active)
        {
            Dialog.Move(pointer);
        }
        else if (onSkull && pointer.Held && pointer.Clicked)
        {
            Dialog.Begin(pointer.Y, trap: false);
        }
        Talk.QueueTurn(elapsedMs);
        if (typed.Contains(Escape))
        {
            Left = true;
        }
    }

    /// <inheritdoc/>
    // orig: GMExecuteCode_ (guild.c); EXIT sets gGameState 2: the scene's loop ends at its test, the rest of the pass runs
    public void Leave() => Left = true;

    void IBuildingSeams.Asked(string what) => Asked.Add(what);
}
