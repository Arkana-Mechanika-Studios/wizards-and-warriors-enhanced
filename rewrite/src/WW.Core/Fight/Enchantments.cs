using WW.Core.Creatures;
using WW.Core.Physics;
using WW.Core.World;

namespace WW.Core.Fight;

/// <summary>
/// A creature's enchantments: up to 16, each a kind, a power and the game time left. Adding one applies its effect, removing one takes it off again; a list
/// that is full loses the one with the least time left. The kinds: 1 might up; 2 might, agility and damage down; 3 hiding; 4 in the shadows; 5 hit points up;
/// 6 quicker; 7 slower; 8 armour up; 9 armour down; 10 might and damage up; 11 might, agility, armour and damage up; 12 agility up; 13 attention drawn;
/// 14 attention repelled; 15 to 19 a status bit (0x80, 4, 8, 0x20, 2).
/// </summary>
// orig: AddEnchant_ (enchants.c), RemoveEnchant_ (enchants.c), FindEnchantment_ (enchants.c)
// orig: RemoveAllEnchantments_ (enchants.c)
// as the original behaves; tests: WW.FunctionTests SpellHelperAdapters
public sealed class Enchantments(CreatureTable table, ObjectWorld world, SpellWorld spellWorld, KillBook book, IFightSeams seams, IFightDeedWorldSeams deeds)
{
    private const int Most = 16, None = -1;
    private const int FadeOut = 1, FadeIn = -1, HiddenFade = 6, FadePeriod = 500;
    private const byte LightDimmedBit = 0x08;

    // the status bits of kinds 15 to 19
    private static ReadOnlySpan<byte> StatusBits => [CreatureStatus.CheatsDeath, CreatureStatus.FireProof, CreatureStatus.Reflects, CreatureStatus.Reckless, CreatureStatus.ResistBoost];

    /// <summary>The index of the creature's first enchantment of the kind, or -1.</summary>
    // orig: FindEnchantment_ (enchants.c); as the original behaves
    public int Find(int mon, int kind)
    {
        var c = table[mon];
        for (var i = 0; i < c.EnchantCount; i++)
        {
            if (c.EnchantKinds[i] == kind)
            {
                return i;
            }
        }
        return None;
    }

    /// <summary>
    /// An enchantment for a creature in play and not dying: a kind that does not stack (3, 4, 15 to 19) already there only gains the time; otherwise a full list
    /// loses the one with the least time, the new one is added and its effect applied. The panel is marked and the state told.
    /// </summary>
    // orig: AddEnchant_ (enchants.c); as the original behaves. eax creature, edx kind, ebx power, ecx milliseconds
    // C: the least time is compared unsigned, the first of equals kept; the scores are words that wrap
    public void Add(int mon, int kind, int power, int ms)
    {
        if (mon == None || table[mon].InUse == 0 || table[mon].DeathState != 0)
        {
            return;
        }
        var c = table[mon];
        if (kind is 3 or 4 or (>= 15 and <= 19) && Find(mon, kind) is var found && found != None)
        {
            c.EnchantTime[found] += ms;
            Told(mon);
            return;
        }
        if (c.EnchantCount == Most)
        {
            var least = 0;
            for (var i = 0; i < c.EnchantCount; i++)
            {
                if ((uint)c.EnchantTime[i] < (uint)c.EnchantTime[least])
                {
                    least = i;
                }
            }
            Remove(mon, least);
        }
        var n = c.EnchantCount;
        c.EnchantCount++;
        c.EnchantKinds[n] = (short)kind;
        c.EnchantPower[n] = (short)power;
        c.EnchantTime[n] = ms;
        Apply(mon, c, (short)kind, (short)power);
        Told(mon);
    }

    // orig: AddEnchant_ (enchants.c); its switch on the kind, as the original behaves
    // C: kind 3 sets the hiding flag (0x400), which its removal does not clear (it clears 0x80): the original's
    private void Apply(int mon, Creature c, short kind, short p)
    {
        switch (kind)
        {
            case 1: c.Might += p; break;
            case 2: c.Agility -= p; c.DamageBonus -= p; c.Might -= p; break;
            case 3:
                c.AiFlags |= CreatureFlags.Hiding;
                FadeOutUnlessFixed(mon, c);
                break;
            case 4:
                c.AiFlags |= CreatureFlags.Unseen;
                FadeOutUnlessFixed(mon, c);
                world.CreatureObjects[mon].LightFlags &= unchecked((byte)~LightDimmedBit);
                break;
            case 5:
                c.HitPoints += p;
                c.MaxHitPoints += p;
                MemberHitPoints(mon, c);
                break;
            case 6: c.Quickness += p; break;
            case 7: c.Quickness -= p; break;
            case 8: c.ArmorBonus += p; break;
            case 9: c.ArmorBonus -= p; break;
            case 10: c.Might += p; c.DamageBonus += p; break;
            case 11: c.Might += p; c.Agility += p; c.ArmorBonus += p; c.DamageBonus += p; break;
            case 12: c.Agility += p; break;
            case 13: c.Threat += p; break;
            case 14: c.Threat -= p; break;
            case >= 15 and <= 19: c.Status |= StatusBits[kind - 15]; break;
        }
    }

    // orig: AddEnchant_ (enchants.c); Monster_SetFade_(mon, 1, the fade level, 6, 500) unless the creature does not fade (AI flag 0x200000)
    private void FadeOutUnlessFixed(int mon, Creature c)
    {
        if ((c.AiFlags & CreatureFlags.GhostLike) == 0)
        {
            deeds.Fade(mon, FadeOut, (sbyte)c.FadeLevel, HiddenFade, FadePeriod);
        }
    }

    /// <summary>The enchantment at the index ends: its effect is taken off and the later ones move up.</summary>
    // orig: RemoveEnchant_ (enchants.c); as the original behaves. eax creature, edx index; no state is told
    public void Remove(int mon, int index)
    {
        var c = table[mon];
        var p = c.EnchantPower[index];
        switch (c.EnchantKinds[index])
        {
            case 1: c.Might -= p; break;
            case 2: c.Might += p; c.Agility += p; c.DamageBonus += p; break;
            case 3:
                c.AiFlags &= ~CreatureFlags.Hidden;
                Reappear(mon, c);
                break;
            case 4:
                c.AiFlags &= ~(CreatureFlags.Hidden | CreatureFlags.Unseen);
                Reappear(mon, c);
                break;
            case 5:
                c.MaxHitPoints -= p;
                if (c.HitPoints > c.MaxHitPoints)
                {
                    c.HitPoints = c.MaxHitPoints;
                }
                MemberHitPoints(mon, c);
                break;
            case 6: c.Quickness -= p; break;
            case 7: c.Quickness += p; break;
            case 8: c.ArmorBonus -= p; break;
            case 9: c.ArmorBonus += p; break;
            case 10: c.Might -= p; c.DamageBonus -= p; break;
            case 11: c.DamageBonus -= p; c.Might -= p; c.Agility -= p; c.ArmorBonus -= p; break;
            case 12: c.Agility -= p; break;
            case 13: c.Threat -= p; break;
            case 14: c.Threat += p; break;
            case var k and >= 15 and <= 19: c.Status &= unchecked((byte)~StatusBits[k - 15]); break;
        }
        c.EnchantCount--;
        for (var i = index; i < c.EnchantCount; i++)
        {
            c.EnchantKinds[i] = c.EnchantKinds[i + 1];
            c.EnchantPower[i] = c.EnchantPower[i + 1];
            c.EnchantTime[i] = c.EnchantTime[i + 1];
        }
    }

    // orig: RemoveEnchant_ (enchants.c)
    // Monster_SetFade_(mon, -1, the fade level, 0, 500) unless the creature does not fade, then the light's dimmed bit cleared
    private void Reappear(int mon, Creature c)
    {
        if ((c.AiFlags & CreatureFlags.GhostLike) == 0)
        {
            deeds.Fade(mon, FadeIn, (sbyte)c.FadeLevel, 0, FadePeriod);
        }
        world.CreatureObjects[mon].LightFlags &= unchecked((byte)~LightDimmedBit);
    }

    /// <summary>Every enchantment of the creature ends (on the machine that runs the game); the panel is marked, and the state told when there were any.</summary>
    // orig: RemoveAllEnchantments_ (enchants.c); as the original behaves
    public void RemoveAll(int mon)
    {
        if (book.MultiPlayer && !book.Controller)
        {
            return;
        }
        var c = table[mon];
        var had = c.EnchantCount > 0;
        while (c.EnchantCount > 0)
        {
            Remove(mon, 0);
        }
        c.EnchantCount = 0;
        if (mon < CreatureTable.PartySlots)
        {
            book.PanelStale[mon] = true;
        }
        if (had)
        {
            seams.StateTold(mon);
        }
    }

    // a member's sheet keeps its hit points (pc +0xF6) and most hit points (pc +0xF8)
    private void MemberHitPoints(int mon, Creature c)
    {
        if (mon < CreatureTable.PartySlots)
        {
            spellWorld.MemberMaxHitPoints[mon] = c.MaxHitPoints;
            c.MemberHitPoints = c.HitPoints;
        }
    }

    // orig: AddEnchant_ (enchants.c); its end: gPartyU for a member, NetMsg_PMAN_
    private void Told(int mon)
    {
        if (mon < CreatureTable.PartySlots)
        {
            book.PanelStale[mon] = true;
        }
        seams.StateTold(mon);
    }
}
