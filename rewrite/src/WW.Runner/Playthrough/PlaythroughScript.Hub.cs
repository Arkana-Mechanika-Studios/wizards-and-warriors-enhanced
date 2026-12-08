using WW.Core.Items;
using WW.Core.Screens;
using WW.HostApi;
using WW.Runner.Screens;

namespace WW.Runner.Playthrough;

// The playthrough's steps in the village's hub: the guide's scene, a shop's buy and sell and its guild, the gate.
// new: no original counterpart; the playthrough's player
public sealed partial class PlaythroughScript
{
    private const int ViewStep = 6, TurnsPerScroll = 3, MostScrolls = 70;

    // the guide's scene over the hub (a new party's first exit from the inn), played to its end as a player who listens
    private IEnumerable<FrameInput> TheTown()
    {
        Begin("the guide");
        var guided = Town.Guide is not null;
        foreach (var t in Until(() => Town.Guide is null, GuideTurns, "the guide's scene's end"))
        {
            yield return t;
        }
        Note(Step, guided ? "the guide's scene played to its end" : "no guide's scene");
        foreach (var t in Shop())
        {
            yield return t;
        }
    }

    // the pawn shop (the armory where the town has none): an item bought and sold back, the guild's ball, the shop left
    private IEnumerable<FrameInput> Shop()
    {
        Begin("the shop");
        var pawn = SpotPoint(TownSpotKind.Shop, PawnShopSpot) is not null || CanTurnTo(PawnShopSpot);
        var balls = pawn ? PawnBalls : ArmoryBalls;
        foreach (var t in Enter(TownSpotKind.Shop, pawn ? PawnShopSpot : ArmorySpot, () => Town.Building is not null).Concat(Quiet()))
        {
            yield return t;
        }
        foreach (var t in Until(() => Arguments("Ball").Contains(balls.Exit), TalkTurns, "the shop's main screen"))
        {
            yield return t;
        }
        _shopMain = _view.Screen.PictureSet;
        Note(Step, pawn ? "the pawn shop" : "the armory (the town has no pawn shop)");
        var steered = Town.Party.Records[Town.Party.Steered]!;
        var (gold, carried) = (steered.Gold, steered.Items.Select(i => i.Id).ToArray());
        foreach (var t in Press("Ball", balls.Buy).Concat(Quiet()))
        {
            yield return t;
        }
        var first = Arguments("Item").FirstOrDefault(-1);
        if (first < 0)
        {
            throw Break("the buy screen lists nothing");
        }
        foreach (var t in Press("Item", first).Concat(Quiet()))
        {
            yield return t;
        }
        var slot = Enumerable.Range(0, carried.Length).FirstOrDefault(s => steered.Items[s].Id != carried[s] && steered.Items[s].Id != 0, -1);
        if (slot < 0)
        {
            throw Break($"nothing new in the steered member's pack after the buy ({gold} gold, {steered.Gold} after)");
        }
        var bought = steered.Items[slot].Id;
        Note(Step, $"bought item {bought} for {gold - steered.Gold} gold");
        foreach (var t in Press("Ball", balls.ListDone).Concat(BackToMain()).Concat(Press("Ball", balls.Sell)).Concat(Quiet()))
        {
            yield return t;
        }
        var entry = Array.IndexOf(Town.Stock.List[ShopStock.Scratch].Ids, bought);
        if (entry < 0)
        {
            throw Break($"the sell screen does not list item {bought}");
        }
        var before = steered.Gold;
        foreach (var t in Press("Item", entry).Concat(Quiet()))
        {
            yield return t;
        }
        if (Inventory.Find(steered, bought) >= 0 && steered.Gold == before)
        {
            throw Break($"item {bought} not sold");
        }
        Note(Step, $"sold it back for {steered.Gold - before} gold");
        foreach (var t in Press("Ball", balls.ListDone).Concat(BackToMain()).Concat(Guild(balls)))
        {
            yield return t;
        }
    }


    // the shop's main screen (its picture set), as it first showed
    private int _shopMain;

    // turns until the shop's main screen shows again and its guildmaster is quiet
    private IEnumerable<FrameInput> BackToMain() =>
        Until(() => _view.Screen.PictureSet == _shopMain, TalkTurns, "the shop's main screen again").Concat(Quiet()).Append(Idle());

    // the balls of the shop's main and list screens: buy, sell, the list's done, the guild, the exit
    // new: no original counterpart; the scripted player's map of a shop's balls
    private readonly record struct ShopBalls(int Buy, int Sell, int ListDone, int Guild, int Exit, int Pool);

    private static readonly ShopBalls PawnBalls = new(0, 1, 5, 3, 5, -1), ArmoryBalls = new(0, 1, 7, 5, 7, 6);

    // the shop's guild ball after the party's gold pooled to the steered member (the guild's fee): it joins where its role is admitted; the guild's screens
    // left by their last ball; then the building
    private IEnumerable<FrameInput> Guild(ShopBalls balls)
    {
        Begin("the guild");
        var main = _shopMain;
        var steered = Town.Party.Records[Town.Party.Steered]!;
        foreach (var t in (balls.Pool >= 0 ? Press("Ball", balls.Pool).Concat(Quiet()) : []).Concat(Press("Ball", balls.Guild)).Concat(Quiet()).Append(Idle()))
        {
            yield return t;
        }
        var entered = _view.Screen.PictureSet != main;
        Note(Step, entered ? $"the guild's menu (screen {_view.Screen.PictureSet}), {steered.Gold} gold left" : $"the guild refused the steered member ({steered.Gold} gold)");
        for (var n = 0; n < 4 && Town.Building is not null && _view.Screen.PictureSet != main; n++)
        {
            foreach (var t in Press("Ball", Arguments("Ball").Max()).Concat(Quiet()).Append(Idle()))
            {
                yield return t;
            }
        }
        foreach (var t in Press("Ball", balls.Exit).Concat(Until(() => Town.Building is null && Town.Hub is not null, TalkTurns, "the hub after the shop")))
        {
            yield return t;
        }
    }

    // the village's gate: the view turned until a gate shows, a click on it; the new game then enters the world
    private IEnumerable<FrameInput> OutOfTheGate()
    {
        Begin(GateStep);
        foreach (var t in Enter(TownSpotKind.Gate, 0, () => _view.Walk is not null || _view.NewGame?.Entered == true))
        {
            yield return t;
        }
        Note(Step, $"through gate 0: level {Town.Gate?.Spoke ?? 0}");
    }

    // turns while the building's guildmaster talks or holds the input
    private IEnumerable<FrameInput> Quiet() =>
        Until(() => Town.Building is not { } b || (!b.Talk.Queued && b.Talk.Blocked <= 0), TalkTurns, "the guildmaster's silence");

    // the hub's view turned (the right arrow held) until the spot shows, the pointer on it, a click; then turns until entered
    private IEnumerable<FrameInput> Enter(TownSpotKind kind, int number, Func<bool> entered)
    {
        for (var scrolls = 0; SpotPoint(kind, number) is null; scrolls++)
        {
            if (scrolls >= MostScrolls)
            {
                throw Break($"no {kind} {number} in any view of the town");
            }
            foreach (var t in HoldRight())
            {
                yield return t;
            }
        }
        var (x, y) = SpotPoint(kind, number)!.Value;
        yield return At(x, y, PointerButtons.None);
        yield return At(x, y, PointerButtons.None);
        if (Town.Hub!.Hub.View.Spot is var under && (under.Kind != kind || under.Number != number))
        {
            throw Break($"the pointer at {x},{y} is over {under.Kind} {under.Number}, not {kind} {number}");
        }
        foreach (var t in ClickAt(x, y).Concat(Until(entered, CreateTurns, $"{kind} {number} entered")))
        {
            yield return t;
        }
    }

    // the right arrow held a few turns
    private IEnumerable<FrameInput> HoldRight()
    {
        var arrow = Element("Scroll", 1) ?? throw Break("the hub has no right arrow");
        var (x, y) = ((short)((arrow.Left + arrow.Right) / 2), (short)((arrow.Top + arrow.Bottom) / 2));
        yield return At(x, y, Click);
        for (var n = 0; n < TurnsPerScroll; n++)
        {
            yield return At(x, y, PointerButtons.LeftHeld);
        }
        yield return At(x, y, PointerButtons.None);
    }

    // where in the hub's view as it stands the spot shows (the middle of its points), or null
    private (short X, short Y)? SpotPoint(TownSpotKind kind, int number)
    {
        if (Town.Hub is not { } hub)
        {
            return null;
        }
        var content = Town.HubContent;
        var frame = hub.Hub.View.MapFrame;
        var points = new List<(int X, int Y)>();
        for (var y = ViewStep; y < ClassicTownHubLayout.ViewHeight - ViewStep; y += ViewStep)
        {
            for (var x = ViewStep; x < ClassicTownHubLayout.ViewWidth - ViewStep; x += ViewStep)
            {
                var spot = content.Tables.Spot(Town.Town, content.Map.ValueAt(Town.Town, frame, x, y));
                if (spot.Kind == kind && spot.Number == number)
                {
                    points.Add((x, y));
                }
            }
        }
        if (points.Count == 0)
        {
            return null;
        }
        // the point nearest the middle of the spot's points, so that it lies on the spot itself
        var (mx, my) = (points.Average(p => p.X), points.Average(p => p.Y));
        var best = points.MinBy(p => ((p.X - mx) * (p.X - mx)) + ((p.Y - my) * (p.Y - my)));
        return ((short)(best.X + ClassicTownHubLayout.ViewLeft), (short)best.Y);
    }

    // whether any frame of the town's panorama shows the building (the map read without turning the view)
    private bool CanTurnTo(int number)
    {
        var content = Town.HubContent;
        for (var frame = 0; frame <= TownView.LastFrame; frame++)
        {
            for (var y = ViewStep; y < ClassicTownHubLayout.ViewHeight; y += 4 * ViewStep)
            {
                for (var x = ViewStep; x < ClassicTownHubLayout.ViewWidth; x += 4 * ViewStep)
                {
                    if (content.Tables.Spot(Town.Town, content.Map.ValueAt(Town.Town, frame, x, y)) is { Kind: TownSpotKind.Shop } s && s.Number == number)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }
}
