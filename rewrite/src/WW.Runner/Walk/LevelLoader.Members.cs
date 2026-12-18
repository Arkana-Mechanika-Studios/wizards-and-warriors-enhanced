using WW.Content;
using WW.Content.Bsp;
using WW.Content.ExeTables;
using WW.Content.Models;
using WW.Content.Objects;
using WW.Content.Records;
using WW.Content.Saves;
using WW.Content.Scripts;
using WW.Content.Sound;
using WW.Content.Terrain;
using WW.Content.Text;
using WW.Core;
using WW.Core.Characters;
using WW.Core.Collision;
using WW.Core.Events;
using WW.Core.Fight;
using WW.Core.Physics;
using WW.Core.Scripts;
using WW.Core.Composition;
using WW.Content.Maps;
using WW.Core.Automap;
using WW.Core.Screens;
using WW.Core.Text;
using WW.Runner.Assets;
using WW.HostApi;
using MoveFlags = WW.Core.Physics.MoveFlags;
using ObjectKind = WW.Content.Objects.ObjectKind;

namespace WW.Runner.Walk;

// new: the load's party members: their records and bodies, and a member's body of another form
public static partial class LevelLoader
{
    private const int ModelPictureOffset = 0x130, LikenessOffset = 0x134, HeadItemOffset = 0x1FD4, DressItemOffset = 0x298 + 86 * WW.Core.Items.Equipment.DressSlot;
    private const int AlignmentOffset = 0xF2, CapacityOffset = 0xFA, AgeOffset = 0x10C, ExperienceOffset = 0x110, LevelOffset = 0x118, FightJumpStateOffset = 0x2759, RoleLevelsOffset = 0x279C;

    // orig: MyPCPortrait_ (monster.c): 55 with the record's byte 8148 bit 1; by the form word at 10082: 1 gives 49 or 50 (by the word at 24), every
    // other form the portrait word at 306
    internal static short PortraitOf(IReadOnlyList<byte> record)
    {
        short Word(int at) => record.Count >= at + 2 ? (short)(record[at] | record[at + 1] << 8) : (short)0;
        if (record.Count > 8148 && (record[8148] & 2) != 0)
        {
            return 55;
        }
        return Word(10082) == 1 ? (short)(Word(24) != 0 ? 50 : 49) : Word(306);
    }

    // a saved record's robes: its model picture (pc +0x130) and its dress slot's item (pc +0x176C, the 62nd of the 86-byte slots at +0x298)
    // orig: PCInRobes_ (pcmodel.c); C# (MemberForms.InRobes)
    private static bool InRobes(IReadOnlyList<byte> record, IReadOnlyList<WW.Core.Fight.ItemKind> kinds) =>
        MemberForms.InRobes((short)(Dword(record, ModelPictureOffset) & 0xFFFF), (short)(Dword(record, DressItemOffset) & 0xFFFF), kinds);

    // a record's little-endian dword, 0 past its end
    private static int Dword(IReadOnlyList<byte> record, int at) =>
        record.Count >= at + 4 ? record[at] | record[at + 1] << 8 | record[at + 2] << 16 | record[at + 3] << 24 : 0;

    // orig: RestoreCurrentGame_ (segwrite.c); InitPCToMonster_ (monster.c); the fields the moving reads
    private static StartingMember Member(SavedMember m, Model? model)
    {
        // the sex too (pc +0x18): a member's cries and a female's prayer read it
        var record = new PartyMember { Race = m.Character.Race, Sex = m.Character.Gender, ClassCode = m.Character.ClassCode, BodySize = m.Character.BodySize };
        // the use list's kind, which the mode balls read
        record.UseListKind = m.Record.Count > PartyMember.UseListKindOffset ? m.Record[PartyMember.UseListKindOffset] : (byte)0;
        // the byte the fight clock's jump reads (MonsterUpdate_)
        record.FightJumpState = m.Record.Count > FightJumpStateOffset ? m.Record[FightJumpStateOffset] : (byte)0;
        // the experience and the next level's (pc +0x110, +0x114): the sheet's level-up ball reads them
        record.Experience = Dword(m.Record, ExperienceOffset);
        // the portrait's number, for the host's drawing of the panels
        record.Portrait = PortraitOf(m.Record);
        record.NextLevelExperience = Dword(m.Record, ExperienceOffset + 4);
        // the alignment and the second (pc +0xF2, +0xF4, words): AlignString_ on the sheets, the items' alignment bands and the scripts' alignment facts read them
        var alignments = Dword(m.Record, AlignmentOffset);
        (record.Alignment, record.SecondAlignment) = ((short)(alignments & 0xFFFF), (short)(alignments >> 16));
        // the weight it can carry (pc +0xFA, a word): the encumbrance (CharacterSheet) and the sheet's load line read it; its age (pc +0x10C) the sheet's header
        record.Capacity = (short)(Dword(m.Record, CapacityOffset) & 0xFFFF);
        record.Age = Dword(m.Record, AgeOffset);
        // the level (pc +0x118, a word) and the roles' levels (pc +0x279C, a byte each): ClassExpLevel_ reads them (the traps' skills, the spells, the guilds)
        record.Level = (short)(Dword(m.Record, LevelOffset) & 0xFFFF);
        for (var i = 0; i < record.RoleLevels.Length && RoleLevelsOffset + i < m.Record.Count; i++)
        {
            record.RoleLevels[i] = m.Record[RoleLevelsOffset + i];
        }
        // the most hit points (pc +0xF8): the rest's healing, a level's gain and the items' drains read it (the hit points, +0xF6, are the creature's MemberHitPoints)
        record.MaxHitPoints = m.Sheet?.CreatureWords.MaxHitPoints ?? 0;
        // the look (pc +0x130 the model's number, +0x134 the likeness, +0x135 its mark, +0x1FD4 the head item's bits): SetPCCostume_ and PCMSetCostume_ dress the
        // member's model from them (the drawing's: no rule reads them in the walk)
        record.ModelPicture = (short)(Dword(m.Record, ModelPictureOffset) & 0xFFFF);
        (record.Likeness, record.LikenessMark) = m.Record.Count > LikenessOffset + 1 ? (m.Record[LikenessOffset], m.Record[LikenessOffset + 1]) : ((byte)0, (byte)0);
        record.HeadItemFlags = m.Record.Count > HeadItemOffset ? m.Record[HeadItemOffset] : (byte)0;
        // the portrait chosen (pc +0x132) and the form (+0x2762): MyPCPortrait_ and MyPCModel_ read them as the form changes, the spells and the level-up the form
        record.PortraitChoice = (short)(Dword(m.Record, ModelPictureOffset) >> 16);
        record.WisdomTest = (short)m.Character.PolymorphForm;
        m.Character.Abilities.ToArray().CopyTo(record.Abilities, 0);
        m.Character.SkillPoints.ToArray().CopyTo(record.SkillPoints, 0);
        m.Character.TraitWords.ToArray().CopyTo(record.TraitWords, 0);
        var lift = model is null ? 0f : model.Height(0) * HalfHeight;
        return new StartingMember(
            m.Slot, record, m.Character.Player, m.Character.PartyGroup, m.Character.PartyFollow, m.Position, m.Angles, m.AiFlags, m.Visible, m.WalkGoal, m.LastStep, m.Height, m.Character.WalkSpeed, m.Target,
            m.Riding, m.Mount, (MoveFlags)(byte)m.MoveFlags, (MoveFlags2)(byte)(m.MoveFlags >> 8), (PhysicsState)m.PhysicsState, m.FallTime, m.ImpulseDirection, m.ImpulseSpeed, m.Character.LifeState, lift, DefaultRadius);
    }

    // a member's body of a model kind, as a change of form or of robes reads it for the member's slot: its model's sets (the member's data sets, no template),
    // attach points, frames' moves, eye groups, height and lift; null where the kind names no model file
    // orig: LoadMonsterModel_ (monster.c); as the original behaves: kinds below 17 from the character folder, the rest from the monsters'
    // orig: PCMChangeModel_ (pcmodel.c); the same names, SetModelReadDefaults_ with 2 and Model_Read_ with the filter on, no fix-ups after
    // C: a character body in robes (PCInRobes_ of the member's record, asked by the caller) reads its robe variant; the polymorph kinds have none
    private static Func<MemberModelRead, StartingBodyModel?> MemberModels(IGameFiles files, GameExeTables tables) => read =>
    {
        var kind = read.Kind;
        if (kind < 0 || kind >= tables.Models.Monsters.Count || tables.Models.Monsters[kind].Model.FileName.Length == 0)
        {
            return null;
        }
        var name = ModelName(tables.Models, (short)kind, read.Robed);
        if (!files.Exists(name))
        {
            return null;
        }
        var model = ModelReader.Parse(files.Read(name));
        var body = read.FixUps ? BodyModel.Load(model, read.Member, kind, null) : BodyModel.Read(model, read.Member);
        var height = model.Height(0);
        return new StartingBodyModel(body.Animations, body.Attachments, body.FrameMotion, ModelEyes.Parts(model), height, height * HalfHeight, DefaultRadius);
    };

    // a member of a save, its body of its form read: the member and its model's file
    private static StartingMember Member(SavedMember m, IGameFiles files, GameExeTables tables, IReadOnlyList<WW.Core.Fight.ItemKind> kinds, out string modelFile)
    {
        // the body of the member's form (RestoreCurrentGame_'s MyPCModel_): its own model, or a polymorph's; a character body in robes its robe variant
        var kind = (short)MemberForms.Model((short)m.Character.PolymorphForm, m.Character.Gender, m.Character.ModelKind);
        var name = ModelName(tables.Models, kind, InRobes(m.Record, kinds));
        modelFile = name;
        var model = files.Exists(name) ? ModelReader.Parse(files.Read(name)) : null;
        var body = BodyModel.Load(model, m.Slot, kind, null);       // a member's own model slot (128 + slot), no template
        return Member(m, model) with { Fight = FightData.Member(m), Animations = body.Animations, Attachments = body.Attachments, FrameMotion = body.FrameMotion, EyeParts = ModelEyes.Parts(model), EyesShutAtLoad = m.Character.PolymorphForm == 0,
            ModelSets = model is null ? [] : Screens.MemberAnimation.Sets(model), SpellMemory = m.SpellMemory, VampireBoon = m.VampireBoon, SpecialOperation = m.SpecialOperation,
            RestoreMan = m.Man is { } man ? c => LevelContents.ManFields(c, man) : null, Frame = m.Man?.ObjectFrame ?? 0 };
    }

    /// <summary>
    /// A member as it comes from its town into a running level (a session's player entering: its roster record, <see cref="StartingMember.FromTown"/>), and
    /// its body model's file: the load's own member set-up for one record.
    /// </summary>
    // orig: ProcMsgADDPC_ (network.c), PCMonsterEntry_ (monster.c): the record made a member on the controller; RestoreCurrentGame_'s
    // MyPCModel_ for its body
    private static (StartingMember Member, string Model) FromTown(byte[] record, int slot, IGameFiles files, GameExeTables tables, IReadOnlyList<WW.Core.Fight.ItemKind> kinds)
    {
        var member = Member(SaveGameReader.MemberOf(record, slot), files, tables, kinds, out var model);
        return (member.FromTown(), model);
    }
}
