using WW.Core.Creatures;
using WW.Core.Screens;
using WW.Core.SpellAnimation;

namespace WW.Core.Composition;

// new: A level checkpoint can restore the party and the level, but cannot replay unfinished commands.
public sealed partial class WalkWorld
{
    /// <summary>Check before the transfer cancels old targets and again before committing the arrival.</summary>
    public bool CanCheckpointLevel()
    {
        if (!InSession || !AnyoneInTheWorld || Npcs.HasUnfinishedGifts) return false;
        var queue = Fight.Queue;
        if (queue.DeedCount != 0 || queue.MissileCount != 0 || queue.EffectCount != 0 ||
            Deeds.Launcher?.Flight.Missiles.Slots.Any(m => m.Active) == true) return false;

        for (var slot = 0; slot < EffectTable.Slots; slot++)
        {
            if (Effects.Table[slot] is not null) return false;
        }
        if (Effects.Table.StormCount != 0 || Effects.Trails.All.Any(t => t.InUse)) return false;

        foreach (var m in World.Party)
        {
            if (Party[m] is not { Petrified: 0 } || _roster[m] is not { DeathState: 0, HitPoints: > 0 } ||
                _roster[m].Action is not (CreatureAction.Ready or CreatureAction.Walking or CreatureAction.Waiting) ||
                Npcs.Messages.Replies[m].Waiting != 0 || Motion.ActionQueue[m].Action >= 0 ||
                Motion.OrderType[m] != 0 || Motion.LatchedProp[m] != 0 ||
                Controls.Modes[m] is ModeBalls.ShopMode or PartyControls.TalkMode or PartyControls.InspectMode)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>Keep assist credit on earlier levels only for the same occupied party slots.</summary>
    public byte[] CampaignHelpers() => [.. _eligibleHelpers.Select(mask => (byte)mask)];

    /// <summary>StartSession uses these masks when it restores the monsters' damage records.</summary>
    public void RestoreCampaignHelpers(byte[] masks)
    {
        if (InSession || masks.Length != _eligibleHelpers.Length) throw new InvalidOperationException("Invalid level history.");
        for (var i = 0; i < masks.Length; i++) _eligibleHelpers[i] = masks[i];
    }
}
