namespace WW.Core.Screens;

/// <summary>
/// The original's places of the inn: the party's name bars and portraits on the right (the world's), the balls on the left panel (create and remove 41 x 40,
/// the others 29 x 29), the roster's pictures (59 x 65) in rows of five over the view, the step buttons. The fields come out in the order <c>TInnReq_</c>
/// registers them; the screen trace compares them every turn.
/// </summary>
// orig: TInnReq_, SetTINNButtons_, D6Roster_ (pccreate.c), LPCStatusUpdate_ (d6pc.c), SetPCNEXTButtons_ (d6spoke.c)
// as the original behaves; the balls' sizes are their pictures' (ICCREATU.BMP ... ICSAVEU.BMP)
// tests: InnTests, CreationReplayTests (the replay: screen trace hook 20)
public sealed class ClassicInnLayout : IInnLayout
{
    private const int RosterLeft = 120, RosterTop = 44, RosterStepX = 85, RosterStepY = 111, RosterRow = 5;
    private static readonly ScreenSize Large = new(41, 40), Small = new(29, 29), Picture = new(59, 65);

    /// <inheritdoc/>
    public ScreenLayout Build(int partyCount, IReadOnlyList<InnBall> balls, IReadOnlyList<int> roster)
    {
        var e = new List<ScreenElement>();
        for (var place = 0; place < partyCount; place++)
        {
            e.Add(new((int)InnCommand.DragMember, place, ClassicInterface.NameBar(place), ScreenElementKind.NameBar));
        }
        for (var place = 0; place < partyCount; place++)
        {
            e.Add(new((int)InnCommand.Member, place, ClassicInterface.Portrait(place), ScreenElementKind.Portrait));
        }
        foreach (var ball in balls)
        {
            e.Add(new((int)InnCommand.Ball, (int)ball, Place(ball), ScreenElementKind.Button, ball.ToString()));
        }
        for (var k = 0; k < roster.Count; k++)
        {
            e.Add(new((int)InnCommand.Roster, roster[k], ScreenArea.OfPicture(RosterLeft + RosterStepX * (k % RosterRow), RosterTop + RosterStepY * (k / RosterRow), Picture),
                ScreenElementKind.Portrait, $"roster {roster[k]}"));
        }
        for (var button = 0; button < 2; button++)
        {
            e.Add(new((int)InnCommand.StepMember, button, ClassicInterface.Step(button), ScreenElementKind.Button, button == 0 ? "<" : ">"));
        }
        return new ScreenLayout(e);
    }

    // orig: SetTINNButtons_ (pccreate.c); the places of SetSHOPOPField_'s calls
    private static ScreenArea Place(InnBall ball) => ball switch
    {
        InnBall.Create => ScreenArea.OfPicture(7, 208, Large),
        InnBall.Remove => ScreenArea.OfPicture(52, 208, Large),
        InnBall.Review => ScreenArea.OfPicture(67, 252, Small),
        InnBall.Pool => ScreenArea.OfPicture(35, 286, Small),
        InnBall.Exit => ScreenArea.OfPicture(67, 286, Small),
        _ => ScreenArea.OfPicture(3, 286, Small),
    };
}
