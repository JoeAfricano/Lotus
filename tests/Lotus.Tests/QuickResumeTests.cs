using Lotus.Core.Diary;
using Lotus.Core.Games;
using Lotus.Infrastructure.Games;
using Xunit;

namespace Lotus.Tests;

public sealed class QuickResumeTests
{
    private sealed class FakeFreezer : IGameFreezer
    {
        public List<FrozenProcess> Running = [new(10, 111), new(11, 222)];
        public List<string> Files = ["Game.exe", @"Data\textures\vanguard_tank.png"];
        public HashSet<int> Frozen = [];
        public FreezeResult Next = FreezeResult.Ok;
        public int Focused, Terminated, FileScans;
        public IReadOnlyList<FrozenProcess> GameProcesses(GameEntry game) => Running;
        public IReadOnlyList<string> GameFiles(GameEntry game) { FileScans++; return Files; }
        public bool Alive(FrozenProcess p) => Running.Contains(p);
        public FreezeResult Suspend(IReadOnlyList<FrozenProcess> list) { if (Next == FreezeResult.Ok) foreach (var p in list) Frozen.Add(p.Pid); return Next; }
        public bool Focus(IReadOnlyList<FrozenProcess> list) { Focused++; return true; }
        public void Terminate(IReadOnlyList<FrozenProcess> list) { Terminated++; Running.RemoveAll(list.Contains); }
        public int CloseAsked; public bool ClosesWhenAsked;
        public void RequestClose(IReadOnlyList<FrozenProcess> list) { CloseAsked++; if (ClosesWhenAsked) Running.Clear(); }
        public Dictionary<int, long> Memory = [];
        public List<long> Shown = [];
        public bool ResumeFails;
        public IReadOnlyList<long> HideWindows(IReadOnlyList<FrozenProcess> list) => [100, 101];
        public void ShowWindows(IReadOnlyList<long> windows) => Shown.AddRange(windows);
        public long? TrimMemory(IReadOnlyList<FrozenProcess> list) => 5L * 1024 * 1024 * 1024;
        public long? MemoryBytes(IReadOnlyList<FrozenProcess> list) =>
            list.Count == 1 && Memory.TryGetValue(list[0].Pid, out var m) ? m : 6L * 1024 * 1024 * 1024;
        public bool Resume(IReadOnlyList<FrozenProcess> list) { if (ResumeFails) return false; foreach (var p in list) Frozen.Remove(p.Pid); return true; }
    }
    private sealed class MemoryStore : IQuickResumeStore
    {
        public QuickResumeData Data = new();
        public int Saves;
        public QuickResumeData Load() => Data;
        public void Save(QuickResumeData data) { Data = data; Saves++; }
    }

    private static readonly GameEntry Game = new(GameStores.Steam, "1174180", "Red Dead Redemption 2", @"D:\Games\RDR2");
    private static readonly GameEntry Other = new(GameStores.Epic, "x", "Outro jogo", @"D:\Games\Outro");
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 12, 0, 0, TimeSpan.FromHours(-3));

    [Fact]
    public void PauseFreezesEveryProcessAndRemembersMeasuredMemory()
    {
        var freezer = new FakeFreezer(); var store = new MemoryStore();
        var qr = new QuickResume(freezer, store);
        Assert.Equal(FreezeResult.Ok, qr.Pause(Game, Now));
        Assert.Equal(new[] { 10, 11 }, freezer.Frozen.Order());
        Assert.True(qr.IsPaused(Game));
        Assert.Equal(6L * 1024 * 1024 * 1024, qr.Paused!.MemoryBytes);
        Assert.Equal(Now, store.Data.Paused!.Since);
    }

    [Fact]
    public void ContinueResumesAndFocusesTheGame()
    {
        var freezer = new FakeFreezer();
        var qr = new QuickResume(freezer, new MemoryStore());
        qr.Pause(Game, Now);
        Assert.True(qr.Continue());
        Assert.Empty(freezer.Frozen);
        Assert.Equal(1, freezer.Focused);
        Assert.Null(qr.Paused);
    }

    [Fact]
    public void ContinueAfterRestartReportsTheGameIsGone()
    {
        var freezer = new FakeFreezer();
        var qr = new QuickResume(freezer, new MemoryStore());
        qr.Pause(Game, Now);
        freezer.Running.Clear(); // PC restarted: the processes no longer exist
        Assert.False(qr.Continue());
        Assert.Null(qr.Paused);
        Assert.Equal(0, freezer.Focused);
    }

    [Fact]
    public void RecoverKeepsAPauseOnlyWhileTheGameStillExists()
    {
        var freezer = new FakeFreezer(); var store = new MemoryStore();
        new QuickResume(freezer, store).Pause(Game, Now);
        Assert.NotNull(new QuickResume(freezer, store).Recover());
        freezer.Running.Clear();
        Assert.Null(new QuickResume(freezer, store).Recover());
        Assert.Null(store.Data.Paused);
    }

    [Fact]
    public void AntiCheatBlocksThePauseAndIsScannedOnce()
    {
        var freezer = new FakeFreezer { Files = ["Game.exe", @"EasyAntiCheat\EasyAntiCheat_EOS_Setup.exe"] };
        var qr = new QuickResume(freezer, new MemoryStore());
        var check = qr.Check(Game);
        Assert.Equal(PauseBlock.AntiCheat, check.Block);
        Assert.Equal("Easy Anti-Cheat", check.AntiCheat);
        Assert.Equal(FreezeResult.Failed, qr.Pause(Game, Now));
        Assert.Empty(freezer.Frozen);
        Assert.Equal(1, freezer.FileScans);
    }

    [Theory]
    [InlineData(@"BattlEye\BEService_x64.exe", "BattlEye")]
    [InlineData(@"bin\x64\BEClient_x64.dll", "BattlEye")]
    [InlineData("start_protected_game.exe", "Easy Anti-Cheat")]
    [InlineData(@"EAAntiCheat.GameServiceLauncher.exe", "EA Javelin")]
    [InlineData(@"Win64\mhyprot3.sys", "HoYoverse")]
    [InlineData(@"Textures\vanguard_tank.png", null)]
    [InlineData(@"Sound\ricochet_01.wav", null)]
    [InlineData("RDR2.exe", null)]
    public void AntiCheatIsMatchedByFileAndFolderNames(string path, string? expected) => Assert.Equal(expected, AntiCheatScan.Detect([path]));

    [Fact]
    public void OnlineOnlySteamGamesAreBlocked()
    {
        var qr = new QuickResume(new FakeFreezer(), new MemoryStore());
        Assert.Equal(PauseBlock.OnlineOnly, qr.Check(new GameEntry(GameStores.Steam, "730", "Counter-Strike 2", @"D:\Games\CS2")).Block);
        Assert.True(qr.Check(Game).CanPause);
    }

    [Fact]
    public void OnlyOneGameCanBePausedAtATime()
    {
        var qr = new QuickResume(new FakeFreezer(), new MemoryStore());
        qr.Pause(Game, Now);
        Assert.Equal(PauseBlock.AnotherPaused, qr.Check(Other).Block);
        Assert.Equal(FreezeResult.Failed, qr.Pause(Other, Now));
        Assert.True(qr.Check(Game).CanPause);
    }

    [Fact]
    public void AFailedFreezeLeavesNothingPaused()
    {
        var freezer = new FakeFreezer { Next = FreezeResult.AccessDenied };
        var qr = new QuickResume(freezer, new MemoryStore());
        Assert.Equal(FreezeResult.AccessDenied, qr.Pause(Game, Now));
        Assert.Null(qr.Paused);
    }

    [Fact]
    public async Task CloseAsksTheGameToCloseAndEndsItOnlyWhenItDoesNot()
    {
        var freezer = new FakeFreezer();
        var qr = new QuickResume(freezer, new MemoryStore());
        qr.Pause(Game, Now);
        await qr.CloseAsync(TimeSpan.Zero);
        Assert.Equal(1, freezer.CloseAsked);
        Assert.Equal(1, freezer.Terminated); // the fake game ignores the request

        var polite = new FakeFreezer { ClosesWhenAsked = true };
        var qr2 = new QuickResume(polite, new MemoryStore());
        qr2.Pause(Game, Now);
        await qr2.CloseAsync(TimeSpan.FromSeconds(2));
        Assert.Equal(0, polite.Terminated);
        Assert.Null(qr2.Paused);
        Assert.Null(qr.Paused);
    }

    [Fact]
    public void VerdictIsRememberedAndShownOnTheNextCheck()
    {
        var store = new MemoryStore();
        var qr = new QuickResume(new FakeFreezer(), store);
        Assert.Null(qr.Verdict(Game));
        qr.SetVerdict(Game, cameBackWell: false);
        Assert.True(new QuickResume(new FakeFreezer(), store).Check(Game).CameBackBadly);
    }

    [Fact]
    public void JsonStoreRoundTripsThePausedGame()
    {
        var dir = Path.Combine(Path.GetTempPath(), "lotus-qr-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new JsonQuickResumeStore(Path.Combine(dir, "quick-resume.json"));
            var data = new QuickResumeData { Paused = new("Steam:1174180", "Red Dead Redemption 2", Now, [new(10, 111)], 123) };
            data.Verdicts["Steam:1174180"] = "good";
            store.Save(data);
            store.Save(data); // second save goes through File.Replace with a .bak
            var back = store.Load();
            Assert.Equal("Red Dead Redemption 2", back.Paused!.Name);
            Assert.Equal(111, back.Paused.Processes[0].StartTime);
            Assert.Equal("good", back.Verdicts["steam:1174180"]);
        }
        finally { try { Directory.Delete(dir, true); } catch (IOException) { } }
    }

    [Fact]
    public void PausedTimeIsNotPlayTime()
    {
        var t = new PlaySessionTracker();
        var start = Now;
        for (var m = 0; m <= 30; m += 2) t.Update(Game, start.AddMinutes(m)); // the check runs every few seconds; 2 min steps are enough here
        t.Pause(start.AddMinutes(30));
        t.Update(Game, start.AddMinutes(90));  // frozen for an hour: still the same session
        t.Resume(start.AddMinutes(90));
        t.Update(Game, start.AddMinutes(92));
        t.Update(Game, start.AddMinutes(95));
        t.Update(Game, start.AddMinutes(98));
        t.Update(Game, start.AddMinutes(100));
        var done = t.Update(null, start.AddMinutes(101));
        Assert.NotNull(done);
        Assert.Equal(40, done!.Minutes);
    }

    [Fact]
    public void NavigatorTurnsPressesIntoCommandsWithRepeat()
    {
        var nav = new PadNavigator();
        var t = TimeSpan.Zero;
        Assert.Equal(new[] { PadCommand.Accept }, nav.Step(new(true, PadButtons.A), t));
        Assert.Empty(nav.Step(new(true, PadButtons.A), t + TimeSpan.FromMilliseconds(16))); // held: no second press
        Assert.Equal(new[] { PadCommand.Right }, nav.Step(new(true, PadButtons.None, 30000, 0), t + TimeSpan.FromMilliseconds(32)));
        Assert.Empty(nav.Step(new(true, PadButtons.None, 30000, 0), t + TimeSpan.FromMilliseconds(200)));
        Assert.Equal(new[] { PadCommand.Right }, nav.Step(new(true, PadButtons.None, 30000, 0), t + TimeSpan.FromMilliseconds(500)));
        Assert.Equal(new[] { PadCommand.Down }, nav.Step(new(true, PadButtons.None, 0, -30000), t + TimeSpan.FromMilliseconds(520)));
        Assert.Empty(nav.Step(new(true, PadButtons.None, 3000, 3000), t + TimeSpan.FromMilliseconds(540))); // inside the dead zone
    }

    [Fact]
    public void ControllerIsIgnoredWhileTheGameIsOnTopAndUntilEverythingIsReleased()
    {
        var gate = new PadGate(); PadState idle = new(true, PadButtons.None), a = new(true, PadButtons.A), stick = new(true, PadButtons.None, 0, 30000);
        Assert.True(gate.Open(WindowPlace.Front, idle)); Assert.True(gate.Open(WindowPlace.Front, a));
        // The game's window shows up over Lotus, which kept the focus (Final Fantasy Resonance, 12/12/2026).
        Assert.False(gate.Open(WindowPlace.Covered, a)); Assert.False(gate.Open(WindowPlace.Covered, idle)); Assert.False(gate.Open(WindowPlace.Behind, stick));
        // Back in Lotus with something still held: nothing until it is released.
        Assert.False(gate.Open(WindowPlace.Front, a)); Assert.False(gate.Open(WindowPlace.Front, stick));
        Assert.True(gate.Open(WindowPlace.Front, idle)); Assert.True(gate.Open(WindowPlace.Front, a));
        gate.Close(); Assert.False(gate.Open(WindowPlace.Front, a));
    }

    [Fact]
    public void GameOnTopWithoutTheFocusGetsItAfterAWaitAndAFewTries()
    {
        static TimeSpan Ms(int v) => TimeSpan.FromMilliseconds(v);
        var f = new FocusHandover();
        Assert.False(f.Step(WindowPlace.Covered, true, Ms(0))); Assert.False(f.Step(WindowPlace.Covered, true, Ms(700)));
        Assert.True(f.Step(WindowPlace.Covered, true, Ms(800))); Assert.False(f.Step(WindowPlace.Covered, true, Ms(900)));
        Assert.True(f.Step(WindowPlace.Covered, true, Ms(1600))); Assert.True(f.Step(WindowPlace.Covered, true, Ms(2400)));
        Assert.False(f.Step(WindowPlace.Covered, true, Ms(9000))); // never insists
        Assert.False(f.Step(WindowPlace.Front, true, Ms(9100))); Assert.False(f.Step(WindowPlace.Covered, true, Ms(9200)));
        Assert.True(f.Step(WindowPlace.Covered, true, Ms(10000)));
        Assert.False(f.Step(WindowPlace.Covered, false, Ms(20000))); Assert.False(f.Step(WindowPlace.Behind, true, Ms(30000))); // no game, or the player is elsewhere
    }

    [Fact]
    public void KeepHidesWindowsFreesMemoryAndRemembersTheGameItself()
    {
        var freezer = new FakeFreezer(); freezer.Memory[10] = 50L << 20; freezer.Memory[11] = 9L << 30; // launcher, game
        var qr = new QuickResume(freezer, new MemoryStore());
        Assert.Equal(FreezeResult.Ok, qr.Pause(Game, Now));
        Assert.Equal(11, qr.Paused!.MainPid);
        Assert.Equal(new long[] { 100, 101 }, qr.Paused.Windows);
        Assert.Equal(5L << 30, qr.Paused.FreedBytes);
        Assert.True(qr.BlocksShutdown);
        Assert.True(qr.Continue());
        Assert.Equal(new long[] { 100, 101 }, freezer.Shown); // windows back on screen
        Assert.False(qr.BlocksShutdown);
    }

    [Fact]
    public void GameGoneWhileKeptReleasesTheFrozenLauncher()
    {
        // RDR2, 08/12/2026: RDR2.exe ended while kept; PlayRDR2.exe stayed frozen and the game looked open forever.
        var freezer = new FakeFreezer(); freezer.Memory[10] = 50L << 20; freezer.Memory[11] = 9L << 30;
        var qr = new QuickResume(freezer, new MemoryStore());
        qr.Pause(Game, Now);
        freezer.Running.RemoveAll(p => p.Pid == 11);
        Assert.Null(qr.Recover());
        Assert.DoesNotContain(10, freezer.Frozen); // the launcher runs again and can close on its own
        Assert.False(qr.BlocksShutdown);
    }

    [Fact]
    public void OlderPauseWithoutMainProcessEndsWhenAnyFrozenProcessIsGone()
    {
        var freezer = new FakeFreezer();
        var store = new MemoryStore { Data = new QuickResumeData { Paused = new("Steam:1174180", "Red Dead Redemption 2", Now, [new(10, 111), new(11, 222)], 1) } };
        freezer.Frozen.UnionWith([10, 11]);
        freezer.Running.RemoveAll(p => p.Pid == 11);
        var qr = new QuickResume(freezer, store);
        Assert.Null(qr.Recover());
        Assert.DoesNotContain(10, freezer.Frozen); // what is left runs again
    }

    [Fact]
    public void ContinueThatWindowsRefusesKeepsTheGameKept()
    {
        var freezer = new FakeFreezer();
        var qr = new QuickResume(freezer, new MemoryStore());
        qr.Pause(Game, Now);
        freezer.ResumeFails = true;
        Assert.False(qr.Continue());
        Assert.True(qr.IsPaused(Game)); // never lost: the screen says so and the player tries again
        Assert.Empty(freezer.Shown);
        freezer.ResumeFails = false;
        Assert.True(qr.Continue());
    }

    [Fact]
    public void KeptGameSurvivesAWakeAndStaysKeptUntilContinued()
    {
        // Hibernation keeps every process: after waking, Recover finds the same frozen game.
        var freezer = new FakeFreezer(); var store = new MemoryStore();
        new QuickResume(freezer, store).Pause(Game, Now);
        var afterWake = new QuickResume(freezer, store);
        Assert.NotNull(afterWake.Recover());
        Assert.True(afterWake.BlocksShutdown);
        Assert.True(afterWake.Continue());
    }

    [Fact]
    public void ViewPlusMenuIsTheComboNotAMenuPress()
    {
        var nav = new PadNavigator();
        Assert.Empty(nav.Step(new(true, PadButtons.View | PadButtons.Menu), TimeSpan.Zero));
        var combo = new ComboHold(TimeSpan.FromMilliseconds(700));
        var both = new PadState(true, PadButtons.View | PadButtons.Menu);
        Assert.False(combo.Step(both, TimeSpan.Zero));
        Assert.False(combo.Step(both, TimeSpan.FromMilliseconds(600)));
        Assert.True(combo.Step(both, TimeSpan.FromMilliseconds(720)));
        Assert.False(combo.Step(both, TimeSpan.FromMilliseconds(900)));   // once per hold
        Assert.False(combo.Step(new(true, PadButtons.View), TimeSpan.FromMilliseconds(950)));
        Assert.False(combo.Step(both, TimeSpan.FromMilliseconds(1000)));
        Assert.True(combo.Step(both, TimeSpan.FromMilliseconds(1800)));
    }
}
