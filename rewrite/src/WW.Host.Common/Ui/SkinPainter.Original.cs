namespace WW.Host.Common.Ui;

// The original's panels: the inventory's, the creation's and the inn's pictures and buttons, the party panel's portraits and option balls, the talk's words and
// cursor, the guilds' reply words, the info bar's and boxes' texts, and their loads and frees: the product's skin draws these its own way (checked in the original:
// none changes a rule's state; the stack division's count is DivvyItem_'s)
// orig: RedrawEquipSlot_, ItemIcon_ScaleXDraw16_, ItemIcon_SplitDrawInv99_ (pcinvent.c): the skin's own drawing
// orig: LoadPCInv99Icons_, DrawDivvyButt_, LoadDivvyBack_, DoneDivvyBack_ (pcinvent.c): the skin's own drawing
// orig: DoneItemBox_, DrawShopBoxDisplay_, InitShopBoxDisplay_ (pcinvent.c): the skin's own drawing
// orig: CheckShopBoxDisplay_, UseRequest_, RestorePointer_, InvItemText_ (pcinvent.c): the skin's own drawing
// orig: UpperLowerCaseName_, MakeEnchantStr_ (pcinvent.c): the skin's own drawing
// orig: LoadTINNButtons_, DrawPCGrave_, GenderPicHead_, DoneInn_ (pccreate.c): the skin's own drawing
// orig: InitTInn_, DrawPCStatusHeader_, InitInn_, DrawPCButt_ (pccreate.c): the skin's own drawing
// orig: SetSTATUSGOButtons_, DrawROLEButt_, DrawOvlydrop_, LoadRoleIcons_ (pccreate.c): the skin's own drawing
// orig: LoadRoleButts_, ClanPicHead_, LoadPCPortrait_, DoneTINNButtons_ (pccreate.c): the skin's own drawing
// orig: InnOvlydrop_, FreeRoleIcons_, FreeRoleButts_, DoneOvlydrop_ (pccreate.c): the skin's own drawing
// orig: DoneSpellHead_, DonePCStatusHeader_, InitPCStatusHeader_ (pccreate.c): the skin's own drawing
// orig: FreePCPortrait_ (pccreate.c): the skin's own drawing
// orig: REVIEWPlotStatusIcons_, InitPCDisplay_, DrawOp_, DonePCDisplay_ (d6pc.c): the skin's own drawing
// orig: DrawPCShield_, DrawPartyPortrait_, PopSplatter_, ClearOps_ (d6pc.c): the skin's own drawing
// orig: LoadDeadPortrait_, InitOps_, DrawPCBoxOverlay_ (d6pc.c): the skin's own drawing
// orig: DisplayTalkInput_, DrawLexiWord_, HiLiteReplyButt_, DrawReplyWord_ (npc.c): the skin's own drawing
// orig: HiLiteLexiButt_, UpdateNPCCursor_, NpcInitInterp_, DoneNpc_ (npc.c): the skin's own drawing
// orig: NpcDoneInterp_, PCMindMsg_ (npc.c): the skin's own drawing
// orig: GMDrawReplyWord_, GMHiLiteReplyButt_, GMInitInterp_, GMLoadLexiKeys_ (guild.c): the skin's own drawing
// orig: GMDoneInterp_ (guild.c): the skin's own drawing
internal sealed partial class SkinPainter;
