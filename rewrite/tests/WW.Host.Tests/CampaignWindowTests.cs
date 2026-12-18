using WW.Content.Saves;
using WW.Core.Fight;
using WW.Core.Items;
using WW.Core.RuleSets;
using WW.Host.Sdl;
using WW.Net.Tests;
using WW.Runner.Flow;
using WW.Runner.Menus;
using WW.Runner.Screens;
using WW.TestSupport;

namespace WW.Host.Tests;

// Exercise the actual host menus, guest drawing and disk profiles. Only transport, display and
// audio devices are replaced. Keep SDL and both windows on the same thread.
[Collection("console")]
public sealed class CampaignWindowTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTwoWindowsSaveRetryAndRecoverWithoutTouchingPersonalFiles(bool translated)
    {
        if (TestSettings.GameFolder() is not { } game || TestSettings.SaveFile(game) is not { } save)
        {
            TestSettings.NotRun("NOT RUN: campaign windows need game files and a disposable solo save");
            return;
        }
        var temp = Directory.CreateTempSubdirectory("deep7-windows-");
        var video = Environment.GetEnvironmentVariable("SDL_VIDEODRIVER");
        var audio = Environment.GetEnvironmentVariable("SDL_AUDIODRIVER");
        try
        {
            Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", "dummy");
            Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", "dummy");
            var network = new MemorySessionNetwork();
            using var host = new Player(temp, "Host", game, save, network);
            using var guest = new Player(temp, translated ? "GuestLongName15" : "Guest", game, save, network, translated);
            Start(host, guest, recover: false);
            var folder = SaveTwice(host, guest);
            Reconnect(host, guest);
            Quit(host, guest);

            // Simulate damage after the program has closed the campaign.
            var world = Path.Combine(folder, "world.d7w");
            File.WriteAllBytes(world, [1, 2, 3]);
            Start(host, guest, recover: true);
            Assert.Equal(2, host.Session.Generation);
            Assert.Equal(2, guest.Session.Generation);
            CheckRecoveredTowns(host);
            host.Escape();
            host.Expect("Shared checkpoint #2 saved.");
            host.Click(MenuCommand.SaveAndQuit);
            WaitForMainMenu(host, guest);
            Assert.Equal(3, Assert.Single(new WW.Net.CampaignStore(host.Campaigns).List(Assert.Fail)).Generation);
            StayAndReturn(host, guest);
            ReplaceGuestKey(host, guest);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SDL_VIDEODRIVER", video);
            Environment.SetEnvironmentVariable("SDL_AUDIODRIVER", audio);
            temp.Delete(recursive: true);
        }
    }

    private static void StayAndReturn(Player host, Player guest)
    {
        ResumeLatest(host);
        Join(host, guest, recover: false, rejoin: true);
        TogetherUntil(host, guest, () => guest.Has(MenuCommand.Ready));
        guest.Click(MenuCommand.Ready);
        host.Step();
        host.Click(MenuCommand.StartGame);
        WaitForPlay(host, guest);
        host.Escape();
        guest.Escape();
        Assert.False(host.Has(MenuCommand.StayAtInn));
        var town = host.Flow.Walk!.Seats[1].Town!;
        Assert.True(town.HubWithMembers(1));
        town.OpenBuilding(WW.Core.Screens.GameStage.Tavern);
        Assert.NotNull(town.Building);
        guest.Click(MenuCommand.StayAtInn);
        guest.Expect("Hand over quest items");
        guest.Picture("inn-confirm");
        Assert.False(guest.Session.InnPending);
        guest.Click(MenuCommand.StayAtInn);
        TogetherUntil(host, guest, () => !guest.Session.InnPending);
        guest.Step();
        guest.Expect("Finish actions");
        Assert.True(guest.Session.Playing);
        town.Building!.Leave();
        host.Step();
        guest.Click(MenuCommand.StayAtInn);
        guest.Click(MenuCommand.StayAtInn);
        TogetherUntil(host, guest, () => guest.Has(MenuCommand.Multiplayer));
        Assert.True(host.Flow.Walk.Seats[1].StayingAtInn);
        Assert.Equal(4, host.Session.Generation);
        host.Click(MenuCommand.SaveAndQuit);
        WaitForMainMenu(host, guest);
        ResumeLatest(host, alone: true);
        host.Click(MenuCommand.StartGame);
        TogetherUntil(host, guest, () => host.Flow.Walk?.Seats.Count == 2);
        Assert.True(host.Flow.Walk!.Seats[1].StayingAtInn);
        Assert.Equal(5, host.Session.Generation);
        Join(host, guest, recover: false, rejoin: true);
        WaitForPlay(host, guest);
        Assert.False(host.Flow.Walk.Seats[1].StayingAtInn);
        CheckRecoveredTowns(host);
        host.Escape();
        host.Click(MenuCommand.SaveAndQuit);
        WaitForMainMenu(host, guest);
    }

    private static void ReplaceGuestKey(Player host, Player guest)
    {
        var paper = Assert.Single(Directory.GetFiles(guest.Campaigns, "rescue-*.txt"));
        var code = File.ReadAllText(paper);
        File.Delete(paper);
        File.Delete(Path.Combine(guest.Campaigns, "player.key"));
        ResumeLatest(host);
        guest.OpenWizard(returning: true);
        guest.Click(MenuCommand.Pick, 1);
        guest.Next();
        guest.Next();
        TogetherUntil(host, guest, () => guest.Has(MenuCommand.LostKey));
        guest.Click(MenuCommand.LostKey);
        guest.Expect("Recovery code");
        foreach (var part in code.Chunk(8)) guest.Step($"type {new string(part)}");
        guest.Expect("32/32");
        Assert.DoesNotContain(code, guest.Text);
        guest.Picture("recovery-code");
        guest.Next();
        TogetherUntil(host, guest, () => host.Has(MenuCommand.ApproveKey));
        host.Expect("Replace player 2");
        guest.Expect("Waiting for host approval");
        var check = Path.GetFileNameWithoutExtension(Assert.Single(Directory.GetFiles(guest.Campaigns, "rescue-*.txt"))).Split('-')[2];
        host.Expect(check);
        guest.Expect(check);
        host.Picture("approval");
        host.Click(MenuCommand.ApproveKey);
        TogetherUntil(host, guest, () => guest.Has(MenuCommand.Ready));
        guest.Expect(check);
        guest.Picture("replacement");
        guest.Click(MenuCommand.Ready);
        host.Step();
        host.Click(MenuCommand.StartGame);
        WaitForPlay(host, guest);
        CheckRecoveredTowns(host);
        host.Escape();
        host.Click(MenuCommand.SaveAndQuit);
        WaitForMainMenu(host, guest);
    }

    private static void ResumeLatest(Player host, bool alone = false)
    {
        host.OpenWizard(returning: true);
        host.Next();
        host.Next();
        host.Click(MenuCommand.Pick, 2);
        host.Next();
        host.Click(MenuCommand.Pick, 1);
        if (alone)
        {
            host.Expect("(inn)");
            host.Picture("inn-resume");
        }
        host.Next();
        host.Next();
        host.Expect(MenuCommand.StartGame);
    }

    private static void Start(Player host, Player guest, bool recover)
    {
        host.OpenWizard(recover);
        host.Next();
        if (guest.Translated && !recover)
        {
            // The input queue consumes a limited number of letters each turn.
            foreach (var part in new[] { " through", " the long", " roads of", " the Vale", " to the", " castle", " gates" })
            {
                host.Step($"type {part}");
            }
        }
        host.Next();
        host.Click(MenuCommand.Pick, 2);
        host.Next();
        host.Expect("Shared campaigns");
        host.Expect(recover ? "Recover #2" : "New shared campaign");
        if (recover) host.Click(MenuCommand.Pick, 1);
        if (guest.Translated && recover) host.Expect("...");
        host.Picture(recover ? "recover" : "new");
        host.Next();
        host.Next();
        if (recover)
        {
            host.Expect("Restore checkpoint");
            host.Picture("host-consent");
            host.Click(MenuCommand.Ok);
        }
        host.Expect(MenuCommand.StartGame);
        Join(host, guest, recover);
        if (recover)
        {
            TogetherUntil(host, guest, () => guest.Has(MenuCommand.Ok));
            guest.Expect(guest.Translated ? "Restaurer la sauvegarde" : "Recover checkpoint");
            guest.Picture("consent");
            guest.Click(MenuCommand.Ok);
        }
        TogetherUntil(host, guest, () => guest.Has(MenuCommand.Ready));
        guest.Click(MenuCommand.Ready);
        host.Step();
        host.Click(MenuCommand.StartGame);
        WaitForPlay(host, guest);
    }

    private static void Join(Player host, Player guest, bool recover, bool rejoin = false)
    {
        guest.OpenWizard(recover || rejoin);
        guest.Click(MenuCommand.Pick, 1);
        guest.Next();
        guest.Next();
        TogetherUntil(host, guest, () => guest.Has(MenuCommand.Pick));
        if (guest.Translated) guest.Expect("...");
        guest.Picture(rejoin ? "return" : recover ? "join-recovery" : "join");
        guest.Next();
    }

    private static void WaitForPlay(Player host, Player guest)
    {
        TogetherUntil(host, guest, () => guest.Session.Playing && guest.Session.Drawing is not null);
        host.CheckPersonalFiles();
        guest.CheckPersonalFiles();
    }

    private static void Reconnect(Player host, Player guest)
    {
        guest.Click(MenuCommand.Leave);
        TogetherUntil(host, guest, () => guest.Has(MenuCommand.Multiplayer));
        guest.CheckPersonalFiles();
        host.Click(MenuCommand.SaveAndQuit);
        host.Expect("Finish all actions");
        Assert.Equal(3, host.Session.Generation);
        Join(host, guest, recover: false, rejoin: true);
        WaitForPlay(host, guest);
        Assert.Equal(3, guest.Session.Generation);
        Assert.Equal(99u, host.Flow.Walk!.Seats[1].Town!.Party.Guild.Unique);
    }

    private static string SaveTwice(Player host, Player guest)
    {
        host.Escape();
        guest.Escape();
        host.Expect("Shared checkpoint #1 saved automatically.");
        guest.ExpectSaved(1);
        Assert.False(guest.Has(MenuCommand.Save));
        Assert.False(guest.Has(MenuCommand.SaveAndQuit));
        host.Picture("automatic");
        var town = host.Flow.Walk!.Seats[1].Town!;
        town.OpenInn();
        host.Click(MenuCommand.SaveAndQuit);
        host.Expect("Waiting for Guest");
        host.Picture("waiting");
        Assert.Equal(1, host.Session.Generation);
        town.OpenHub(0);
        foreach (var seat in host.Flow.Walk.Seats)
        {
            var local = seat.Town!;
            local.Party.Guild.Unique = 74;
            local.SaveGuild();
            var stock = new ShopList();
            stock.Ids[0] = 8;
            stock.Counts[0] = 6 + seat.Number;
            local.ShopFiles.Save(GameArchive.ShopFiles[0], stock);
            var roster = local.Roster;
            var slot = Array.FindIndex(roster.Places, p => p > 0);
            var member = roster.Read(slot);
            member.Experience = 525 + seat.Number;
            roster.WriteRecord(slot, member);
            var contents = host.Flow.Walk.Folder.Extras.Pouches.Of(member.Items[9]);
            Assert.Single(contents).Item.Condition = (short)(76 + seat.Number);
        }
        host.Click(MenuCommand.Save);
        host.Expect("Shared checkpoint #2 saved.");
        guest.Step();
        guest.Step();
        guest.ExpectSaved(2);
        host.Picture("saved");
        guest.Picture("guest");
        var folder = Assert.Single(Directory.GetDirectories(host.Campaigns));
        var world = Path.Combine(folder, "world.d7w");
        var first = File.ReadAllBytes(world);
        town.Party.Guild.Unique = 99;
        town.SaveGuild();

        using (File.Open(Path.Combine(folder, "writer.lock"), FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            host.Click(MenuCommand.SaveAndQuit);
            host.Expect("Save failed");
            host.Expect(MenuCommand.Resume);
            host.Picture("failed");
            Assert.Equal(first, File.ReadAllBytes(world));
            guest.Step();
            guest.ExpectSaved(2);
            host.CheckPersonalFiles();
            guest.CheckPersonalFiles();
        }
        host.Click(MenuCommand.Save);
        host.Expect("Shared checkpoint #3 saved.");
        Assert.Equal(first, File.ReadAllBytes(Path.Combine(folder, "previous.d7w")));
        guest.Step();
        guest.Step();
        guest.ExpectSaved(3);
        return folder;
    }

    private static void CheckRecoveredTowns(Player host)
    {
        var game = host.Flow.Walk!;
        foreach (var seat in game.Seats)
        {
            var town = seat.Town!;
            Assert.Equal(74u, town.Party.Guild.Unique);
            var stock = new ShopList();
            Assert.True(town.ShopFiles.Load(GameArchive.ShopFiles[0], stock));
            Assert.Equal(6 + seat.Number, stock.Counts[0]);
            var roster = town.Roster;
            var member = roster.Read(Array.FindIndex(roster.Places, p => p > 0));
            Assert.Equal(525 + seat.Number, member.Experience);
            var contents = game.Folder.Extras.Pouches.Of(member.Items[9]);
            Assert.Equal(76 + seat.Number, Assert.Single(contents).Item.Condition);
        }
    }

    private static void Quit(Player host, Player guest)
    {
        host.Click(MenuCommand.MainMenu);
        host.Expect("Quit again");
        host.Picture("quit");
        host.Click(MenuCommand.MainMenu);
        WaitForMainMenu(host, guest);
    }

    private static void WaitForMainMenu(Player host, Player guest)
    {
        TogetherUntil(host, guest, () => host.Has(MenuCommand.Multiplayer) && guest.Has(MenuCommand.Multiplayer));
        host.CheckPersonalFiles();
        guest.CheckPersonalFiles();
    }

    private static void TogetherUntil(Player host, Player guest, Func<bool> done)
    {
        // Discovery runs in a background task. A fixed number of unpaced frames can finish
        // before the task is scheduled on a busy machine.
        var wait = System.Diagnostics.Stopwatch.StartNew();
        while (!done() && wait.Elapsed < TimeSpan.FromSeconds(15))
        {
            host.Step();
            guest.Step();
            if (!done()) Thread.Sleep(5);
        }
        Assert.True(done(), $"Host {host.Text} / guest {guest.Text}");
    }

    private sealed class Player : IDisposable
    {
        private readonly MenuHost _menu;
        private readonly string _name;
        private readonly string _scriptFile;
        private readonly WindowScript _script;
        private readonly Dictionary<string, byte[]> _original;
        private long _turn;

        public Player(DirectoryInfo temp, string name, string game, string save, MemorySessionNetwork network, bool translated = false)
        {
            _name = name;
            var folder = temp.CreateSubdirectory(name).FullName;
            Translated = translated;
            if (translated)
            {
                File.WriteAllText(Path.Combine(folder, "translation.json"), """
                    {"mp":{"campaign.saved":"Sauvegarde commune #{0}.","campaign.rollback":"Restaurer la sauvegarde #{0} ? Le reste sera perdu."}}
                    """);
            }
            _scriptFile = Path.Combine(folder, "input.txt");
            _script = WindowScript.Following(_scriptFile);
            var profile = Path.Combine(folder, "saves");
            Campaigns = Path.Combine(profile, "campaigns");
            _original = CreateProfile(profile, save, name == "Host");
            var settings = new GameSettings
            {
                Paths = new PathSettings { GameFolder = game, SaveFolder = profile },
                Display = new DisplaySettings { Renderer = "cpu", Width = 640, Height = 480, Fullscreen = false },
            };
            _menu = new MenuHost(new SdlBackend { Scripts = () => _script }, settings, Path.Combine(folder, "settings.json"),
                (640, 480), false, new MenuLayout(), null, plainMenus: true)
            {
                SessionFactory = setup =>
                {
                    Flow = setup.Flow;
                    return Session = NetMenus.Open(setup, network, () => "");
                },
            };
        }

        public bool Translated { get; }
        public ProgramFlow Flow { get; private set; } = null!;
        public void ExpectSaved(int n) => Expect(Translated ? $"Sauvegarde commune #{n}." : $"Shared checkpoint #{n} saved.");
        public string Campaigns { get; }
        public ISessionMenus Session { get; private set; } = null!;
        public string Text => string.Join(" ", _menu.Frames.LastLayout.Elements.Select(e => e.Text));
        public bool Has(MenuCommand command) => _menu.Frames.LastLayout.Fields.Any(e => e.Command == (int)command);
        public void Expect(MenuCommand command) => Assert.True(Has(command), $"{_name} expected {command} in {Text}");
        public void Expect(string text) => Assert.Contains(text, Text);

        public void CheckPersonalFiles()
        {
            foreach (var (path, bytes) in _original) Assert.Equal(bytes, File.ReadAllBytes(path));
        }

        public void OpenWizard(bool returning)
        {
            Step();
            Click(MenuCommand.Multiplayer);
            Step();
            if (!returning) Step($"type {_name}");
            Next();
            Next();
            Expect(MenuCommand.Pick);
        }

        public void Next() => Step("press Return");

        public void Escape()
        {
            Step("press Escape");
            Step();
            Expect(MenuCommand.Resume);
        }

        public void Click(MenuCommand command, int argument = 0)
        {
            var field = _menu.Frames.LastLayout.Fields.FirstOrDefault(e => e.Command == (int)command && e.Argument == argument);
            Assert.True(field is not null, $"{_name} expected {command} {argument} in {Text}");
            var area = field.Area;
            Step($"click {(area.Left + area.Right) / 2} {(area.Top + area.Bottom) / 2}");
        }

        public void Step(string? command = null)
        {
            if (command is not null)
            {
                File.AppendAllText(_scriptFile, $"0 {command}\n");
                _script.Follow();
            }
            Assert.True(_menu.RunTurn(_turn++));
        }

        public void Picture(string name)
        {
            var (width, height, rgba) = _menu.CurrentDrawing.Picture;
            Assert.Equal(640 * 480 * 4, rgba.Length);
            if (Environment.GetEnvironmentVariable("WW_CAMPAIGN_PICTURES") is { Length: > 0 } folder)
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, (Translated ? "fr-" : "") + name + ".png"), PngWriter.Encode(width, height, rgba));
            }
        }

        public void Dispose()
        {
            _menu.Dispose();
            CheckPersonalFiles();
        }
    }

    // Seed two real companion generations. Include shops, guild data and a personal save in the comparison.
    private static Dictionary<string, byte[]> CreateProfile(string path, string save, bool host)
    {
        var folder = new DirectorySaveFolder(path);
        var bytes = File.ReadAllBytes(save);
        folder.Write(0, bytes);
        var archive = GameArchive.OfSave(bytes);
        var roster = new RosterFile(archive.Roster);
        var slot = Array.FindIndex(roster.Places, p => p > 0);
        var member = roster.Read(slot);
        var extras = new GameExtras();
        member.Items[9].Id = 95;
        extras.Pouches.Open(member.Items[9]).Add(new PouchItem(0, new InventoryItem { Id = 8, Charges = 1, Condition = 43 }));
        var personal = SessionRoster.For(folder);
        personal.ReceiveFiles(new Dictionary<string, byte[]> { [TownGame.PouchFile] = ExtrasRecord.Write(extras) });
        for (var i = 0; i < 2; i++)
        {
            member.Experience = (host ? 100 : 200) + i;
            roster.WriteRecord(slot, member);
            personal.Write(roster.Bytes());
        }
        folder.WriteFile(TownFiles.GuildFile, [1, 0, 0, 0, 2, 0, 0, 0]);
        foreach (var name in GameArchive.ShopFiles) folder.WriteFile(name, archive.File(name) ?? [7, 8, 9]);
        return Directory.GetFiles(path).ToDictionary(file => file, File.ReadAllBytes);
    }
}
