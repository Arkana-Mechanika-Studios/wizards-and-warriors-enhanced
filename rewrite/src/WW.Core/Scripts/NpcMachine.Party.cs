using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Physics;

namespace WW.Core.Scripts;

// the party's items an NPC takes (TAKEPARTYITEM), apart from the machine's other operations
// orig: ExecuteCode_ (npc.c)
public sealed partial class NpcMachine
{
    // BUG: with switch X4 on (Fixed) the Golden Lamp is taken where it lies when no member holds it: the Jinni (NPC 103) takes it after the third wish of
    // the party (world states 0,100 and 0,101 count the first two) or from a member warned before, and a lamp dropped during the talk was not taken, so it gave
    // more wishes, one to each member who had none (the count stays with the lamp, as the Jinni says: "Now you shall summon me no more!")
    private const int GoldenLamp = 442;

    // orig: ExecuteCode_ (npc.c); L_004AC8D0 TAKEPARTYITEM item, once: from the linked members in play; once above 0 one item only
    private void TakePartyItem()
    {
        int item = Cursor.Word();
        int once = Cursor.Word();
        var searching = true;
        var taken = false;
        for (var k = 0; k < _npc.PartyOrder.Count && searching; k++)
        {
            var m = _npc.PartyOrder[k];
            if (_npc.Creatures[m].InUse == 0 || !_npc.Linked(m))
            {
                continue;
            }
            while (_seams.ItemSlot(_npc.Record(m), item) >= 0 && searching)
            {
                _seams.TakeItem(m, item);
                taken = true;
                if (once > 0)
                {
                    searching = false;
                }
            }
        }
        if (!taken && item == GoldenLamp && Dialogue.GameRules.IsOn(RuleSets.RuleSwitches.LampWishesStayWithLamp))
        {
            _seams.TakeDroppedItems(item);
        }
    }
}
