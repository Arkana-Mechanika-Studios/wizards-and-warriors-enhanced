using WW.Content.Records;

namespace WW.Content.Tests.Records;

/// <summary>Test-side serialisers for the database records (offsets here are a second, independent statement of the layout).</summary>
// new: replaces nothing in the original; test support for the reader round trips
internal static class RecordWriters
{
    public static byte[] Item(ItemRecord m)
    {
        var w = new FieldWriter(0x11C)
            .Text(0, 22, m.Name).Text(0x16, 22, m.UnidentifiedName)
            .I16(0x2C, (short)m.Type).I16(0x2E, m.Subtype).I16(0x30, m.Icon).I16(0x32, m.Weight)
            .U8(0x34, m.InvokeKind).U8(0x35, m.InvokeParameter).I16(0x36, m.InvokeConsumes).U8(0x3C, m.UseMode)
            .Dice(0x4C, m.Durability).I32(0x58, m.Price).I16(0x5C, m.Spell).Dice(0x60, m.Charges).I32(0x6C, m.ReadTextId)
            .U32(0x70, (uint)m.Restrictions).U8(0x74, m.Cursed).U8(0x75, m.CurseEffect).I16(0x76, m.CurseTicks)
            .U16(0x96, m.Reserved96).U16(0x98, (ushort)m.Flags).I32(0x9C, m.Range).I32(0xA0, m.MinimumRange).I32(0xA4, m.ReservedA4)
            .I16(0xA8, m.MinimumStrength).I16(0xAA, m.AmmoType).U8(0xAC, m.AttackFlags).U8(0xAD, m.AttackFlags2)
            .Dice(0xB0, m.Damage).I16(0xBC, m.DamageExtra[0]).I16(0xBE, m.DamageExtra[1])
            .I16(0x104, m.Enchantment).I16(0x106, m.HitBonus).I16(0x108, m.Penalty).I16(0x10A, m.ArmorClass).I16(0x10C, m.Regeneration)
            .I16(0x10E, m.Reserved10E).I16(0x110, m.Toughness).I16(0x112, m.Costume).I16(0x114, m.Model).I16(0x118, m.Skill)
            .U16(0x11A, (ushort)m.AllowedEnchantments);
        for (var i = 0; i < m.SpecialAttacks.Count; i++)
        {
            var s = m.SpecialAttacks[i];
            w.U8(0xC0 + 8 * i, s.Type).U8(0xC1 + 8 * i, s.ChancePercent).I16(0xC2 + 8 * i, s.DurationRandom).I32(0xC4 + 8 * i, s.DurationBase);
        }
        for (var i = 0; i < m.Resistances.Count; i++)
        {
            w.U8(0xF0 + i, m.Resistances[i]);
        }
        return w.Finish(m.RecordBytes);
    }

    public static byte[] Monster(MonsterRecord m)
    {
        var w = new FieldWriter(0x154)
            .Text(0, 22, m.Name).I16(0x16, m.CreatureClass).I16(0x18, m.NpcId).I16(0x1A, m.Gender).I16(0x1C, m.Clan).I16(0x1E, m.Role)
            .I16(0x20, m.Alignment).I16(0x22, m.Reserved22).I16(0x24, m.Weight).I16(0x26, m.Reserved26).I32(0x28, m.Speed)
            .Dice(0x6C, m.HitPoints).I16(0x78, m.Reserved78).I16(0x7A, m.Hit).I16(0x7C, m.Parry).I16(0x7E, m.Armor).I16(0x80, m.KungFu)
            .I16(0x82, m.BloodType).I16(0x84, m.NpcAnimationA).I16(0x86, m.NpcAnimationB).I16(0x88, m.Shadow).I16(0x8A, m.Reach)
            .I16(0x8C, m.Reserved8C).I16(0x8E, m.HitSoundVariant).I16(0x90, m.SpecialPowerA).I16(0x92, m.SpecialPowerB)
            .I32(0x94, m.SpecialRange).I32(0x98, m.ModelHeight).I32(0x9C, m.Experience).I16(0xA2, m.DropTreasure)
            .I16(0xA4, m.CarriedTreasure).I16(0xB0, m.Model)
            .U8(0x118, m.MeleePercent).U8(0x119, m.SpellPercent).U8(0x11A, m.Reserved11A).U8(0x11B, m.SpecialAPercent)
            .U8(0x11C, m.SpecialBPercent).U8(0x11D, m.StealPercent).U8(0x120, m.Reserved120).U8(0x121, m.FlyPercent)
            .I32(0x128, m.AttackDelay).I32(0x12C, m.Reserved12C).U8(0x130, (byte)m.BodyFlags).U8(0x131, (byte)m.MovementFlags)
            .U8(0x132, (byte)m.SpecialFlags).Dice(0x13C, m.GroupSize).I16(0x148, m.CompanionPercent).I16(0x14A, m.CompanionA)
            .I16(0x14C, m.CompanionB).I16(0x14E, m.SoundRecord);
        for (var i = 0; i < m.Abilities.Count; i++)
        {
            w.I16(0x2C + 2 * i, m.Abilities[i]);
        }
        for (var i = 0; i < m.Resistances.Count; i++)
        {
            w.I16(0x4C + 2 * i, m.Resistances[i]);
        }
        for (var i = 0; i < m.Overlays.Count; i++)
        {
            w.I16(0xB2 + 2 * i, m.Overlays[i]);
        }
        for (var i = 0; i < m.Equipment.Count; i++)
        {
            w.U8(0xBC + 4 * i, m.Equipment[i].Kind).U8(0xBD + 4 * i, m.Equipment[i].ChancePercent).I16(0xBE + 4 * i, m.Equipment[i].ItemId);
        }
        for (var i = 0; i < m.Mana.Count; i++)
        {
            w.I16(0xFC + 2 * i, m.Mana[i]);
        }
        for (var i = 0; i < m.Spells.Count; i++)
        {
            w.U8(0x108 + i, m.Spells[i]);
        }
        return w.Finish(m.RecordBytes);
    }

    public static byte[] Prop(PropRecord m) =>
        new FieldWriter(0x38).Text(0, 24, m.Name).I32(0x18, m.Model).I16(0x1C, m.ObjectType).I16(0x1E, m.DragIcon).U8(0x20, (byte)m.Flags)
            .U8(0x21, m.Flags2).U8(0x22, m.Flags3).F32(0x24, m.Scale).F32(0x28, m.Mass).I16(0x2C, m.BrokenProp).I16(0x2E, m.SmashEffect)
            .I16(0x30, m.Sound).I32(0x34, m.SoundRadius).Finish(m.RecordBytes);

    public static byte[] Treasure(TreasureRecord m)
    {
        var w = new FieldWriter(200);
        for (var i = 0; i < m.Entries.Count; i++)
        {
            var e = m.Entries[i];
            w.I16(20 * i, (short)e.Kind).I16(20 * i + 2, e.ChancePercent).I32(20 * i + 4, e.ValueA).I32(20 * i + 8, e.ValueB)
                .I32(20 * i + 12, e.ValueC).I16(20 * i + 16, e.PercentA).I16(20 * i + 18, e.PercentB);
        }
        return w.Finish(m.RecordBytes);
    }

    public static byte[] TreasureList(TreasureListRecord m)
    {
        var w = new FieldWriter(0x3C).Text(0, 20, m.Name);
        for (var i = 0; i < m.Ranges.Count; i++)
        {
            w.I16(0x14 + 4 * i, m.Ranges[i].First).I16(0x16 + 4 * i, m.Ranges[i].Last);
        }
        return w.Finish(m.RecordBytes);
    }

    public static byte[] Npc(NpcRecord m) =>
        new FieldWriter(0x24).Text(0, 24, m.Name).U32(0x18, m.Gold).U16(0x1C, m.InventoryTreasureA).U16(0x1E, m.PricePercent)
            .U16(0x20, m.Trader).U16(0x22, m.InventoryTreasureB).Finish(m.RecordBytes);

    public static byte[] MonsterSound(MonsterSoundRecord m)
    {
        var w = new FieldWriter(0xB8).U32(0, m.ModelNumber).Text(4, 20, m.Label);
        for (var i = 0; i < m.Slots.Count; i++)
        {
            var s = m.Slots[i];
            w.U8(0x18 + 10 * i, s.Count).U8(0x19 + 10 * i, s.Reserved).I16(0x1A + 10 * i, s.RuntimeTimer);
            for (var k = 0; k < s.Sounds.Count; k++)
            {
                w.I16(0x1C + 10 * i + 2 * k, s.Sounds[k]);
            }
        }
        return w.Finish(m.RecordBytes);
    }
}
