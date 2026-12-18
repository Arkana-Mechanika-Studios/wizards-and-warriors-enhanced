using WW.Core.Characters;
using WW.Core.Creatures;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.Speech;
using WW.Core.Text;

namespace WW.Core.Composition;

/// <summary>
/// The walk's messages: the fight's, the deeds' and the spells' reports become the game's lines (<see cref="FightText"/>)
/// and go to the dialog window's queue, as the original's <c>NetMsg_COMBMSG_</c> does in single play; the events' TEXTMSG queues a numbered message, as
/// <c>NetMsg_TEXTMSG_</c> does. Each frame the queue runs (<c>CheckDialogQueue_</c>) and writes into the window's lines; the host draws the newest four.
/// Speech is the speech queue's (its talk bits time the talk) and the NPCs' gestures are the ported ones; the shopkeepers' talk is
/// labelled a stand-in.
/// </summary>
// new: the walk's composition of the ported message rules
// orig: NetMsg_COMBMSG_ (network.c), NetMsg_TEXTMSG_ (network.c), CheckDialogQueue_ (dialog.c)
// the first two in single play, the third called by D6ProcessSpoke_
public sealed class WalkMessages : ICombatLog, IDialogSeams
{
    private readonly CreatureTable _table;
    private readonly Party _party;
    private readonly Func<int, string> _message;
    private readonly Func<BlowMessage> _blowMessage;
    private readonly Func<bool> _damageWroteLine;
    private readonly Func<int, int> _brokenArmor;
    private readonly SpeechQueue _speech;
    private readonly TalkGestures _gestures;
    private readonly List<FightReport> _heldInBlow = [];
    private (int Attacker, int Defender, int Weapon)? _blow;

    /// <summary>
    /// Builds the messages over the start's texts and the walk's tables; <paramref name="blowMessage"/> reads the last blow's message (BlowLanding.Message),
    /// <paramref name="damageWroteLine"/> whether the last damage wrote the victim's line (Damage.MadeLine); the talk reads <paramref name="speech"/> and
    /// gestures with <paramref name="gestures"/>.
    /// </summary>
    public WalkMessages(StartingTexts texts, CreatureTable table, Party party, IReadOnlyList<ItemKind> items, IReadOnlyList<SpellFacts> spells, Func<BlowMessage> blowMessage,
        Func<bool> damageWroteLine, SpeechQueue speech, TalkGestures gestures, Func<int, int>? brokenArmor = null, Func<int, string>? propName = null, Func<int>? damageSurvivalLine = null)
    {
        _speech = speech;
        _gestures = gestures;
        _damageWroteLine = damageWroteLine;
        _brokenArmor = brokenArmor ?? (_ => 0);
        _message = texts.Messages.Message;
        _table = table;
        _party = party;
        _blowMessage = blowMessage;
        _font = texts.DialogFont;
        _window = NewWindow();
        Text = new FightText(texts.Strings, table, party, items, new Names(texts, table, spells, party, propName ?? (_ => string.Empty), damageSurvivalLine ?? (() => 0)));
        Say = new GameLines(texts.Strings, Text);
    }

    /// <summary>The dialog window's lines: the log the window shows the newest four of (the window in place: the player's whose half is played).</summary>
    public DialogLines Lines => _window.Lines;

    /// <summary>The dialog window's queue (the window in place).</summary>
    public DialogQueue Queue => _window.Queue;

    // the window in place, and in a multiplayer session every player's (the host's first), which a line sent to everyone goes to
    private DialogWindow _window;
    private readonly List<DialogWindow> _windows = [];
    private readonly FontMetrics _font;

    /// <summary>
    /// A dialog window of its own, empty, over the same font and the same NPC and speech rules: the first is the game's; another is a multiplayer session
    /// player's (<see cref="PlayerFront"/>), joined to the windows a line sent to everyone goes to.
    /// </summary>
    // new: the original's one dialog window per machine (gDialogMsg and its queue) as one per player on the host
    public DialogWindow NewWindow()
    {
        var lines = new DialogLines((text, start, width) => _font.StrMax(StringTable.CString(text, 0), start, width));
        var window = new DialogWindow(lines, new DialogQueue(lines, this, _message));
        _windows.Add(window);
        return window;
    }

    /// <summary>The window in place: the player whose half is played sees it and queues into it.</summary>
    public DialogWindow InPlace
    {
        get => _window;
        set => _window = value;
    }

    /// <summary>Every player's window, the game's first: one in single play.</summary>
    public IReadOnlyList<DialogWindow> Windows => _windows;

    /// <summary>
    /// A rule's line goes to every player's window (a multiplayer session's <c>NetMsg_COMBMSG_(0, ...)</c>: the controller's world tells everyone); off, to
    /// the window in place only (a player's own half, <c>QueueCombatMsg_</c> on that player's machine). Single play has one window either way.
    /// </summary>
    public bool ToEveryone { get; set; } = true;

    // the windows a line goes to: every player's, or the one in place
    private IEnumerable<DialogWindow> Addressed => ToEveryone && _windows.Count > 1 ? _windows : [_window];

    /// <summary>The fight's text rules.</summary>
    public FightText Text { get; }

    /// <summary>The other rules' lines (events, traps, trades ...), from the game's strings.</summary>
    public GameLines Say { get; }

    /// <summary>Every line sent to the queue, oldest first: what the walk's tests read.</summary>
    public List<string> Sent { get; } = [];

    /// <summary>The window's lines as it shows them (size 0: the newest four), oldest first.</summary>
    // orig: DisplayDialogText_ (dialog.c); the drawing itself is the host's
    // line i of the window is gDialogMsg[i + gDialogStartLine], drawn from the bottom up
    public IReadOnlyList<string> Shown => Window(0, DialogLines.Shown);

    /// <summary>The part of the dialog ring selected by the current window.</summary>
    public IReadOnlyList<string> Window(int first, int count) => [.. Enumerable.Range(first, count).Reverse().Select(Lines.Text)];

    /// <summary><see cref="Window"/>'s lines as their colour runs, in the same order.</summary>
    public IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>> WindowParts(int first, int count) => [.. Enumerable.Range(first, count).Reverse().Select(Lines.Parts)];

    /// <summary>
    /// The messages the window's <paramref name="rows"/> lines from <paramref name="first"/> come from, and those before them over as many rows again (to
    /// fill the rows an HD window's wider lines free), oldest first (DialogLines.Messages); drawing only.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<(byte Colour, string Text)>> WindowMessages(int first, int rows) => Lines.Messages(first, 2 * rows);

    /// <summary>The frame's turn of the queue.</summary>
    // orig: CheckDialogQueue_ (dialog.c); from D6ProcessSpoke_'s CheckDialogQueue step
    public void Frame(int frameMs) => Queue.Check(frameMs);

    /// <summary>The TEXTMSG instruction: the numbered message to the player (single play: queued at once).</summary>
    // orig: ExecuteEventCode_ (events.c) case 28 ->
    // orig: NetMsg_TEXTMSG_ (network.c) ->
    // orig: QueueTextMsg_ (textmsg.c) -> QueueDialogMsgText_ (dialog.c)
    // C: its player argument 0 queues the message here and sends it to every other player (a session's every window)
    public void TextMessage(int number)
    {
        foreach (var window in Addressed)
        {
            window.Queue.QueueText(number);
        }
    }

    /// <summary>An NPC's message goes to the queue as an NPC message (<c>CheckNpcMsgQueue_</c>'s <c>QueueDialogMsgNPC_</c>, number 0); it counts as sent.</summary>
    // orig: QueueDialogMsgNPC_ (dialog.c); C# (DialogQueue.QueueNpc)
    public void NpcLine(byte[]? text)
    {
        if (text is { Length: > 0 } && text[0] != 0)
        {
            Sent.Add(System.Text.Encoding.Latin1.GetString(text, 0, DialogLines.CLength(text, 0)));
        }
        Queue.QueueNpc(text, 0);
    }

    /// <summary>The SHOWTEXT instruction: the level's message <paramref name="number"/> is copied and written as a line, as the fight's lines are.</summary>
    // orig: ExecuteEventCode_ (events.c), CopyTextMsg_ (textmsg.c), CombatMessage_ (combat.c)
    // the copy, then the line
    public void TextLine(int number) => Send([_message(number)]);

    /// <summary>Lines made by a rule's text: each to the dialog window's queue as the fight's lines.</summary>
    // NetMsg_COMBMSG_(0, line, 1000, 15) in single play: QueueCombatMsg_ -> QueueDialogMsgString_; in a session to every player's window (ToEveryone)
    // orig: NetMsg_COMBMSG_ (network.c); player 0: queued here and sent to every other player
    public void Send(IEnumerable<string> lines)
    {
        foreach (var line in lines)
        {
            Sent.Add(line);
            foreach (var window in Addressed)
            {
                window.Queue.QueueLine(line);
            }
        }
    }

    /// <summary>A blow starts (its reach test): the fight reports made until its message is shown belong to it.</summary>
    // orig: ExecFight_ (combat.c): its lines are written to buffers and sent together at its end (OutputFightMsg_, CombatMessage_)
    public void BlowStarts(int attacker, int defender, int weapon)
    {
        _heldInBlow.Clear();
        _blow = (attacker, defender, weapon);
    }

    /// <summary>The blow's message is shown (the queue's CombatMessage_ after a blow that has one): its lines, then those its damage reported.</summary>
    // orig: ExecFight_ (combat.c), OutputFightMsg_ (combat.c); the blow's line first, the damage's (DamageMonster_'s buffer) after it
    public void BlowShown()
    {
        if (_blow is not { } b)
        {
            return;
        }
        _blow = null;
        // the blow's special effects' lines and whether its damage wrote the defender's line (BlowLanding reports it as an attack line of the defender's)
        var effects = _heldInBlow.Where(r => r.Line == FightLine.Effect).SelectMany(r => Text.Fight(r)).ToArray();
        // a close blow (ExecFight_) leaves DamageMonster_'s line in its caller's buffer, read here as Damage.MadeLine when this blow did damage (a hit); a missile's
        // blow (ExecMissile_) reports it as an attack line of the defender's
        var message = _blowMessage();
        var hurt = _heldInBlow.Any(r => r.Line == FightLine.Attack && r.Mon == b.Defender && r.Target == b.Attacker)
            || (message.Line is BlowLine.Hit or BlowLine.HitNothing && _damageWroteLine());
        var others = _heldInBlow.Where(r => r.Line != FightLine.Effect && !(r.Line == FightLine.Attack && r.Mon == b.Defender && r.Target == b.Attacker)).ToArray();
        _heldInBlow.Clear();
        // the armour piece that broke (ArmorDamage_) has its line after the blow's and the effects'
        Send(Text.Blow(message, b.Attacker, b.Defender, b.Weapon, missile: false, effects, hurt, _brokenArmor(b.Defender)));
        foreach (var r in others)
        {
            Send(Text.Fight(r));
        }
    }

    /// <summary>A missile's hit is shown: its line as a blow's, with the missile's texts; the damage's lines came as the defender's attack reports.</summary>
    // orig: Missile_Update_Normal_ (missile.c), ExecMissile_ (combat.c): CombatMessage_ after a hit that wrote a line
    public void MissileShown()
    {
        var m = _blowMessage();
        Send(Text.Blow(m, m.Attacker, m.Defender, 0, missile: true));
    }

    /// <summary>A <c>spokestr</c> line with the creature's name (a fountain's): to the dialog window.</summary>
    // orig: CombatMessage_ (combat.c)
    public void Spoke(int mon, int line) => Send([Text.Spoke(line, mon)]);

    /// <summary>A line made by its caller (a party's flight): to the dialog window, as the fight's lines.</summary>
    // orig: QueueCombatMsg_ (textmsg.c); with 1,000 ms and colour 15
    public void Line(string line) => Send([line]);

    /// <summary>A line the walk writes for what the original shows another way or with a text not mapped yet: sent as it is, labelled by its caller.</summary>
    public void StandIn(string line) => Send([line]);

    // ---- ICombatLog ----

    /// <inheritdoc/>
    public void Report(in FightReport report)
    {
        if (_blow is not null)
        {
            _heldInBlow.Add(report);
            return;
        }
        Send(Text.Fight(report));
    }

    /// <inheritdoc/>
    public void Report(in DeedReport report) => Send(Text.Deed(report));

    /// <inheritdoc/>
    public void UseReport(int mon, int item, int slot, UseLine line) => Send(Text.Use(mon, item, slot, line));

    /// <inheritdoc/>
    public void SpecialDeedReport(int mon, int deed, SpecialDeedLine line) => Send(Text.SpecialDeed(mon, deed, line));

    /// <inheritdoc/>
    public void SmashReport(int attacker, int slot) => Send(Text.Smash(attacker, slot));

    /// <inheritdoc/>
    public void CastReport(int mon, int target, CastLine line, int spell) => Send(Text.Cast(mon, target, line, spell));

    /// <inheritdoc/>
    /// <remarks>Sent at once: every spell rule sends its own line as it writes it (a heal's, a cure's, an affliction's); the lines the original keeps in
    /// RDMsg0 and RDMsg1 until OutputRDMsg_ (a damage's line after the spell's own) are reported in that order, so nothing waits.</remarks>
    // orig: SpellCollide_ (combat.c), RadialParty_, MonsterAffli_, SpellAffli_
    // orig: RadialAffli_, SpellPoison_, CureMonster_, ResurrectMonster_ (combat.c)
    // C: each sends its line with NetMsg_COMBMSG_ (0, line, 1000, 15) at once
    public void Report(in SpellReport report) => Send(Text.Spell(report));

    /// <inheritdoc/>
    /// <remarks>Nothing waits: the lines were sent as they were reported (<see cref="Report(in SpellReport)"/>).</remarks>
    // orig: OutputRDMsg_ (combat.c); RDMsg0, then RDMsg1, then both emptied
    public void ShowMessages()
    {
    }

    // ---- IDialogSeams: the NPCs' messages are the NPC talk's; speech and the gestures are ported, the shops are stand-ins ----

    /// <summary>The NPCs' message queue (NpcMessages), which the dialog window's NPC messages call back, or null.</summary>
    public Scripts.NpcMessages? Npc { get; set; }

    /// <inheritdoc/>
    // orig: NpcMsgTalker_ (npc.c); C# (NpcMessages.Talker); without the NPCs' queue nobody speaks
    public int NpcTalker(int message) => Npc?.Talker(message) ?? -1;

    /// <inheritdoc/>
    // orig: NpcMsgTerminate_ (npc.c); C# (NpcMessages.Terminate)
    public void NpcTerminate(int message) => Npc?.Terminate(message);

    /// <inheritdoc/>
    // orig: NpcMsgStartDialog_ (npc.c); C# (NpcMessages.StartDialog)
    public int NpcStartDialog(int message) => Npc?.StartDialog(message) ?? 0;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(ShopMsgTalker_): no shops in the walk.</remarks>
    public int ShopTalker(int message) => -1;

    /// <inheritdoc/>
    /// <remarks>STAND-IN(ShopMsgTerminate_): no shops in the walk.</remarks>
    public void ShopTerminate(int message)
    {
    }

    /// <inheritdoc/>
    /// <remarks>STAND-IN(ShopMsgStartDialog_): no shops in the walk.</remarks>
    public int ShopStartDialog(int message) => 0;

    /// <inheritdoc/>
    // orig: NpcTalkAnim_ (npc.c); C# (TalkGestures.Talk)
    public void NpcTalkAnim(int mon, int argument) => _gestures.Talk(mon, argument != 0);

    /// <inheritdoc/>
    // orig: NpcTalkAnimEnd_ (npc.c); C# (TalkGestures.End)
    public void NpcTalkAnimEnd(int mon) => _gestures.End(mon);

    /// <inheritdoc/>
    // orig: PlayPCTalk_ (soundefx.c); C# (SpeechQueue.Queue)
    public void PlayTalk(int who, int message, int kind) => _speech.Queue(who, (short)message, (short)kind);

    /// <inheritdoc/>
    // orig: _gTalkBit (soundefx.c); C# (SpeechQueue)
    public sbyte TalkBit(int who) => _speech.TalkBit(who);

    /// <inheritdoc/>
    // orig: _gNarratorPageSeg (soundefx.c); C# (SpeechQueue)
    public int NarratorPage => _speech.NarratorPage;

    /// <inheritdoc/>
    public int Species(int mon) => mon < _table.Count ? _table[mon].Species : 0;

    /// <inheritdoc/>
    public int Flags(int mon) => mon < _table.Count ? _table[mon].AiFlags : 0;

    // the names a line uses, from the start's texts
    // new: the walk's IFightNames
    private sealed class Names(StartingTexts texts, CreatureTable table, IReadOnlyList<SpellFacts> spells, Party party, Func<int, string> propName, Func<int> survivalLine) : IFightNames
    {
        private const int SpellNames = 9000;

        // orig: LoadStrings_ (d6string.c); its loop copies string 9000 + id - 1 into every row of that id (1 to 105)
        public string SpellName(int row) => (uint)row < spells.Count ? texts.Strings.Text(SpellNames + spells[row].Id - 1) : string.Empty;

        public IReadOnlyDictionary<int, string>? RecordNames => texts.TemplateNames;

        public string MemberName(int member) => texts.MemberNames[member] ?? string.Empty;

        public string? TemplateName(int mon) => table[mon] is { HasTemplate: true } c && texts.TemplateNames.TryGetValue(c.Kind, out var n) ? n : null;

        public string KindName(int kind) => (uint)kind < texts.KindNames.Count ? texts.KindNames[kind] : string.Empty;

        public string KindUnknownName(int kind) => (uint)kind < texts.KindUnknownNames.Count ? texts.KindUnknownNames[kind] : string.Empty;

        // orig: ExecSmash_ (combat.c); the smash line names the prop by its record's name
        public string PropName(int slot) => propName(slot);

        public int DamageSurvivalLine => survivalLine();

        // orig: ItemName_ (combat.c): the inventory entry's own name (+0xA)
        public string? OwnItemName(int member, int slot) => party[member] is { } m ? System.Text.Encoding.Latin1.GetString(ItemNames.Text(ShownName.Instance, new ItemKind(), m.Items[slot])) : null;
    }
}

/// <summary>One machine's dialog window: its ring of lines and the queue that writes into it.</summary>
/// <param name="Lines">The ring (<c>gDialogMsg</c>).</param>
/// <param name="Queue">The queue <c>CheckDialogQueue_</c> runs.</param>
// new: the original's dialog window's globals (dialog.c) as one object per player's machine on the host
public sealed record DialogWindow(DialogLines Lines, DialogQueue Queue);
