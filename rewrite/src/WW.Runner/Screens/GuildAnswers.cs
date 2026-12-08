using WW.Core.Characters;
using WW.Core.Screens;

namespace WW.Runner.Screens;

/// <summary>The guilds' answers through the building's guildmaster.</summary>
// new: Training's seams over a building's talk
internal sealed class GuildAnswers(TownBuilding building) : ITrainingSeams
{
    /// <inheritdoc/>
    // orig: GMProcessButton_ (guild.c); C# BuildingTalk.Button
    public void Answer(int member, int button) => building.Talk.Button(member, button);

    /// <inheritdoc/>
    // orig: _gBlockInput seam: 500 ms
    public void BlockInput() => building.Talk.Blocked = BuildingTalk.BlockMs;
}
