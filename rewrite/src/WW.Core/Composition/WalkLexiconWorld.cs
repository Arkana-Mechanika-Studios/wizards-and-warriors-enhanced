using WW.Core.Characters;
using WW.Core.Screens;
using WW.Core.Scripts;

namespace WW.Core.Composition;

/// <summary>The lexicon's facts over the walk: the party, its records and rows, the NPCs in play and whom they talk with.</summary>
// new: the composition of ILexiconWorld over the walk's creatures, records and NPC talk
public sealed class WalkLexiconWorld(WalkWorld world) : ILexiconWorld
{
    /// <inheritdoc/>
    public int PartyCount => world.World.Party.Count;

    /// <inheritdoc/>
    public int Member(int place) => world.World.Party[place];

    /// <inheritdoc/>
    public PartyMember Record(int member) => world.Inventory.Members[member] ?? throw new InvalidOperationException($"member {member} has no record");

    /// <inheritdoc/>
    /// <remarks>The member's creature keeps its row (+0x2758 of the record, read into the creature).</remarks>
    public int Row(int member) => world.Creatures[member].Group;

    /// <inheritdoc/>
    public int RowLeader(int row) => world.Motion.BannerLeader[row];

    /// <inheritdoc/>
    public IReadOnlyList<int> ActiveNpcs => world.Npcs.Active;

    /// <inheritdoc/>
    public bool InUse(int creature) => world.Creatures[creature].InUse != 0;

    /// <inheritdoc/>
    public ScriptStrings? Keywords(int npc) => world.Creatures[npc].Mind?.Script.Keywords;

    /// <inheritdoc/>
    public bool TalksWith(int npc, int member) => member is >= 0 and < Party.Size && world.Creatures[npc].NpcGreeted[member] != 0;

    /// <inheritdoc/>
    public int LocalPlayer => world.Npcs.Messages.LocalPlayer;

    /// <inheritdoc/>
    /// <remarks>The interface's steered member (it sets it as it steers); the walk's own start until then.</remarks>
    public int Steered { get; set; }
}
