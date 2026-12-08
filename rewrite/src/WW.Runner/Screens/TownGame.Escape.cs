using WW.Core.Screens;

namespace WW.Runner.Screens;

// Which of the town's screens reads Escape as the original does: the host gives Escape to the game there and opens its settings with it everywhere else
//.
// orig: MsgReqInputStrVerify_ (msgreq.c), GetNewPCName_ (pccreate.c); Enter and Escape end the town's text requests
// orig: Deep6GarethTown_ (townhub.c); IO_KeyDown_(1) (Escape) ends the guide's scene
// the hub, the inn, the buildings and the sheet read no Escape
public sealed partial class TownGame
{
    /// <summary>
    /// The screen the next turn plays reads Escape (the order of <see cref="Turn"/>): a rename's text request, creation's name request, or the guide's scene over
    /// the hub. Elsewhere in the town (the hub, the inn, a building, the sheet, the graveyard, a yes/no question) the original binds nothing to Escape.
    /// </summary>
    public bool TakesEscape => _nameRequest is not null || (_request is null && (_creation is { } creation ? creation.Request is TextRequest
        : _sheet is null && _building is null && _graveyard is null && _guide is not null && _hub is not null));
}
