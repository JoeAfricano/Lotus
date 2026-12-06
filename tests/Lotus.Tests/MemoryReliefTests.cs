using Lotus.Core;
using Lotus.Core.Games;
using Lotus.Core.Maintenance;
using Xunit;

namespace Lotus.Tests;

public sealed class MemoryReliefTests
{
    private static readonly RunningGame Game = new(100, "game.exe", DateTimeOffset.UtcNow);
    private const int Self = 50, Foreground = 100;

    private sealed class FakeSystem : IMemoryReliefSystem
    {
        public List<ReliefProcess> List = [];
        public long Available = 1L << 30, AfterAvailable = 3L << 30;
        public int Foreground = MemoryReliefTests.Foreground;
        public List<string> Log = [];
        public HashSet<string> Running = new(StringComparer.OrdinalIgnoreCase);
        private bool measured;
        public long AvailableBytes() { var v = measured ? AfterAvailable : Available; measured = true; return v; }
        public IReadOnlyList<ReliefProcess> Processes() => List;
        public int ForegroundPid() => Foreground;
        public bool CloseGracefully(ReliefProcess p) { Log.Add("close " + p.ExeName); return true; }
        public long Trim(ReliefProcess p) { Log.Add("trim " + p.ExeName); return 100L << 20; }
        public bool PauseWallpaper(string exe) { Log.Add("pause " + exe); return true; }
        public bool ResumeWallpaper(string exe) { Log.Add("play " + exe); return true; }
        public bool IsRunning(string exeName) => Running.Contains(exeName);
        public bool Reopen(string exe) { Log.Add("open " + exe); return true; }
        public void Settle(TimeSpan time) { }
        public bool ShutdownAndroid(string? path) { Log.Add("android " + path); return true; }
    }

    private static ReliefProcess P(int pid, string exe, ProcessKind kind = ProcessKind.Normal, bool window = true, string? path = null) =>
        new(pid, exe, path ?? $@"C:\Apps\{exe}.exe", kind, window);

    [Fact]
    public void Trims_only_the_players_idle_programs_and_the_assistant()
    {
        Assert.True(MemoryRelief.CanTrim(P(10, "chrome"), Game.Pid, Foreground, Self));
        Assert.True(MemoryRelief.CanTrim(P(11, "claude", ProcessKind.Lotus), Game.Pid, Foreground, Self));
        Assert.False(MemoryRelief.CanTrim(P(100, "game"), Game.Pid, 7, Self));             // the game
        Assert.False(MemoryRelief.CanTrim(P(12, "notepad"), Game.Pid, 12, Self));          // foreground
        Assert.False(MemoryRelief.CanTrim(P(Self, "Lotus.App", ProcessKind.Lotus), Game.Pid, Foreground, Self));
        Assert.False(MemoryRelief.CanTrim(P(13, "RTSS", ProcessKind.Lotus), Game.Pid, Foreground, Self));
        Assert.False(MemoryRelief.CanTrim(P(14, "svchost", ProcessKind.System), Game.Pid, Foreground, Self));
        Assert.False(MemoryRelief.CanTrim(P(15, "EasyAntiCheat", ProcessKind.AntiCheat), Game.Pid, Foreground, Self));
        Assert.False(MemoryRelief.CanTrim(P(16, "other", ProcessKind.Game), Game.Pid, Foreground, Self));
        Assert.False(MemoryRelief.CanTrim(P(17, "steamwebhelper"), Game.Pid, Foreground, Self)); // the game's launcher and overlay
        Assert.False(MemoryRelief.CanTrim(P(18, "Discord"), Game.Pid, Foreground, Self));        // voice calls
    }

    [Fact]
    public void Never_shrink_list_is_never_trimmed_closed_or_paused()
    {
        var sys = new FakeSystem { List = [P(10, "chrome"), P(20, "spotify"), P(21, "vlc"), P(30, "wallpaper64", path: @"C:\WE\wallpaper64.exe")] };
        var step = new MemoryReliefStep(sys, () => ["chrome"], null, Self, keepList: () => ["Chrome", "spotify", "wallpaper64"]);
        step.Apply(Game);
        Assert.Equal(["trim vlc"], sys.Log);
    }

    [Theory]
    [InlineData(16253, true)]   // 16 GB as Windows reports it (José's PC)
    [InlineData(8192, true)]
    [InlineData(16384, true)]
    [InlineData(32700, false)]  // 32 GB: no RAM tip
    [InlineData(0, false)]      // unknown: nothing invented
    public void Ram_tip_is_for_16_GB_or_less(long ramMb, bool tip) =>
        Assert.Equal(tip, SettingsAdvisor.LowRam(new SystemProfile("RTX 5060", 8192, 12, ramMb, 1920, 1080, 75)));

    [Fact]
    public void Game_tips_mention_memory_only_on_16_GB_or_less_and_say_if_it_is_on()
    {
        var tech = new GameTech(false, false, false, false, "Unreal Engine");
        SettingsRecommendation Rec(int? ramGb) => new(QualityTier.High, QualityTier.High, Upscaler.None, UpscaleMode.Off, 60, 60, 0, [], Game: new GameFpsCurve([60, 60, 60, 60], [60, 60, 60, 60], null, "requirements", RamGb: ramGb));
        SystemProfile Pc(long mb) => new("RTX 5060", 8192, 12, mb, 1920, 1080, 75);

        Assert.Contains(InGameAdvisor.Advise(tech, Rec(16), Pc(16253), memoryRelief: true), t => t.Key == "IgRamOn");
        Assert.Contains(InGameAdvisor.Advise(tech, Rec(16), Pc(16253)), t => t.Key == "IgRamOff");
        Assert.DoesNotContain(InGameAdvisor.Advise(tech, Rec(16), Pc(32700)), t => t.Key.StartsWith("IgRam"));
        var heavy = InGameAdvisor.Advise(tech, Rec(24), Pc(16253)).Single(t => t.Key == "IgRamOff");
        var light = InGameAdvisor.Advise(tech, Rec(8), Pc(16253)).Single(t => t.Key == "IgRamOff");
        Assert.True(heavy.Weight > light.Weight); // the game asks for more RAM than the PC has: higher in the list
    }

    [Fact]
    public void Small_programs_are_left_alone()
    {
        Assert.False(MemoryRelief.CanTrim(P(10, "notepad") with { Bytes = 20L << 20 }, Game.Pid, Foreground, Self));
        Assert.True(MemoryRelief.CanTrim(P(10, "chrome") with { Bytes = MemoryRelief.TrimFrom }, Game.Pid, Foreground, Self));
    }

    [Fact]
    public void Closes_only_listed_normal_programs_with_a_window_never_the_assistant()
    {
        string[] list = ["chrome", "claude", "wallpaper64"];
        Assert.True(MemoryRelief.CanClose(P(10, "chrome"), list, Game.Pid));
        Assert.False(MemoryRelief.CanClose(P(10, "chrome", window: false), list, Game.Pid));
        Assert.False(MemoryRelief.CanClose(P(11, "claude", ProcessKind.Lotus), list, Game.Pid));
        Assert.False(MemoryRelief.CanClose(P(12, "spotify"), list, Game.Pid));          // not in the list
        Assert.False(MemoryRelief.CanClose(P(13, "wallpaper64"), list, Game.Pid));      // paused, never closed
    }

    [Fact]
    public void Apply_closes_pauses_trims_and_reports_the_measured_difference()
    {
        var sys = new FakeSystem
        {
            List = [P(10, "chrome"), P(11, "chrome", window: false), P(20, "spotify"), P(30, "wallpaper64", path: @"C:\WE\wallpaper64.exe"), P(100, "game"), P(40, "svchost", ProcessKind.System)],
        };
        MemoryReliefReport? report = null;
        var step = new MemoryReliefStep(sys, () => ["chrome"], r => report = r, Self);

        var saved = step.Apply(Game);

        Assert.NotNull(saved);
        Assert.Contains("close chrome", sys.Log);
        Assert.Contains(@"pause C:\WE\wallpaper64.exe", sys.Log);
        Assert.Contains("trim spotify", sys.Log);
        Assert.DoesNotContain("trim chrome", sys.Log);   // closing, not trimming
        Assert.DoesNotContain("trim game", sys.Log);
        Assert.DoesNotContain("trim svchost", sys.Log);
        Assert.NotNull(report);
        Assert.Equal(2L << 30, report!.FreedBytes);       // 3 GB after - 1 GB before, measured
        Assert.True(report.WallpaperPaused);
        Assert.Equal([@"C:\Apps\chrome.exe"], report.Closed);
    }

    [Fact]
    public void Freed_memory_is_never_negative()
    {
        var sys = new FakeSystem { Available = 3L << 30, AfterAvailable = 2L << 30, List = [P(20, "spotify")] };
        MemoryReliefReport? report = null;
        new MemoryReliefStep(sys, () => [], r => report = r, Self).Apply(Game);
        Assert.Equal(0, report!.FreedBytes);
    }

    [Fact]
    public void Revert_plays_wallpaper_and_reopens_closed_programs_not_already_open()
    {
        var sys = new FakeSystem { List = [P(10, "chrome"), P(12, "notepad"), P(30, "wallpaper64", path: @"C:\WE\wallpaper64.exe")] };
        var step = new MemoryReliefStep(sys, () => ["chrome", "notepad"], null, Self);
        var saved = step.Apply(Game)!;
        sys.Log.Clear(); sys.Running.Add("notepad"); // the player opened it again during the game

        Assert.True(step.Revert(saved));
        Assert.Contains(@"play C:\WE\wallpaper64.exe", sys.Log);
        Assert.Contains(@"open C:\Apps\chrome.exe", sys.Log);
        Assert.DoesNotContain(@"open C:\Apps\notepad.exe", sys.Log);
    }

    [Fact]
    public void Only_trimming_still_records_the_step_and_reverts_nothing()
    {
        var sys = new FakeSystem { List = [P(20, "spotify")] };
        var step = new MemoryReliefStep(sys, () => [], null, Self);
        var saved = step.Apply(Game)!;
        sys.Log.Clear();
        Assert.False(step.Revert(saved));
        Assert.Empty(sys.Log);
    }

    private sealed class MemoryJournal : IBoostJournal
    {
        public List<BoostRecord> Stored = [];
        public IReadOnlyList<BoostRecord> Load() => [.. Stored];
        public void Save(IReadOnlyList<BoostRecord> records) => Stored = [.. records];
        public void Clear() => Stored = [];
    }

    [Fact]
    public void Once_per_session_saved_before_the_game_and_recovered_after_a_crash()
    {
        var sys = new FakeSystem { List = [P(10, "chrome"), P(30, "wallpaper64", path: @"C:\WE\wallpaper64.exe")] };
        var journal = new MemoryJournal();
        var boost = new GameBoost([new MemoryReliefStep(sys, () => ["chrome"], null, Self)], journal);

        Assert.Equal([BoostSteps.Memory], boost.Start(Game, new BoostOptions()).Applied);
        Assert.Single(journal.Stored);                                 // on disk before anything else
        Assert.Empty(boost.Start(Game, new BoostOptions()).Applied);   // already done for this session
        Assert.Single(sys.Log, l => l == "close chrome");

        // Lotus closed by force: the next start reads the record and puts things back.
        sys.Log.Clear();
        var next = new GameBoost([new MemoryReliefStep(sys, () => ["chrome"], null, Self)], journal);
        Assert.Equal([BoostSteps.Memory], next.Recover());
        Assert.Contains(@"open C:\Apps\chrome.exe", sys.Log);
        Assert.Contains(@"play C:\WE\wallpaper64.exe", sys.Log);
    }

    [Fact]
    public void Switch_off_means_nothing_happens()
    {
        var sys = new FakeSystem { List = [P(10, "chrome"), P(20, "spotify")] };
        var boost = new GameBoost([new MemoryReliefStep(sys, () => ["chrome"], null, Self)], new MemoryJournal());
        Assert.Empty(boost.Start(Game, new BoostOptions(Memory: false)).Applied);
        Assert.Empty(sys.Log);
        Assert.False(new BoostOptions(Memory: false).Wants(BoostSteps.Memory));
        Assert.True(new InterfacePreferences().BoostMemory); // on by default
    }

    [Fact]
    public void Android_subsystem_stops_only_when_listed_and_is_not_reopened()
    {
        ReliefProcess Wsa() => P(40, "WsaClient", window: false, path: @"C:\Program Files\WSA-Next\WsaClient\WsaClient.exe");
        var sys = new FakeSystem { List = [Wsa()] };
        MemoryReliefReport? report = null;
        new MemoryReliefStep(sys, () => [], r => report = r, Self).Apply(Game);
        Assert.DoesNotContain(sys.Log, l => l.StartsWith("android"));
        Assert.False(report!.AndroidStopped);

        sys = new FakeSystem { List = [Wsa()], Running = new(StringComparer.OrdinalIgnoreCase) { "WsaClient" } };
        var step = new MemoryReliefStep(sys, () => ["wsaclient"], r => report = r, Self);
        var undo = step.Apply(Game)!;
        Assert.Equal([@"android C:\Program Files\WSA-Next\WsaClient\WsaClient.exe"], sys.Log); // shut down, not closed or trimmed
        Assert.True(report!.AndroidStopped);
        sys.Log.Clear();
        step.Revert(undo);
        Assert.Empty(sys.Log); // starts again by itself when an Android app is opened
    }

    [Fact]
    public void Heavy_switch_closes_big_unneeded_programs_and_the_android_subsystem_only_when_on()
    {
        static ReliefProcess R(int pid, string exe, long mb, bool window = true, ProcessKind kind = ProcessKind.Normal) => new(pid, exe, $@"C:\Apps\{exe}.exe", kind, window, mb << 20);
        List<ReliefProcess> Procs() => [R(10, "opera", 200), R(11, "opera", 200, window: false), R(20, "Notion", 100), R(30, "Spotify", 500), R(40, "Discord", 900),
            R(50, "claude", 3000, kind: ProcessKind.Lotus), R(60, "WsaClient", 72, window: false), R(70, "NVIDIA app", 300), R(80, "bigtool", 400, window: false)];
        Assert.True(new InterfacePreferences().BoostCloseHeavy); // on by default (José, 06/12/2026)

        var off = new FakeSystem { List = Procs() };
        new MemoryReliefStep(off, () => [], null, Self, closeHeavy: () => false).Apply(Game);
        Assert.DoesNotContain(off.Log, l => l.StartsWith("close") || l.StartsWith("android"));

        var on = new FakeSystem { List = Procs(), Running = new(StringComparer.OrdinalIgnoreCase) { "vmmemWSA" } }; // seen by name only (another session)
        MemoryReliefReport? report = null;
        new MemoryReliefStep(on, () => [], r => report = r, Self, closeHeavy: () => true).Apply(Game);
        Assert.Contains("close opera", on.Log);                      // 400 MB in all its processes
        Assert.Contains(@"android C:\Apps\WsaClient.exe", on.Log);
        Assert.DoesNotContain("close Notion", on.Log);               // under 250 MB
        Assert.DoesNotContain("close Spotify", on.Log);              // music keeps playing
        Assert.DoesNotContain("close Discord", on.Log);              // voice
        Assert.DoesNotContain("close claude", on.Log);
        Assert.DoesNotContain("close NVIDIA app", on.Log);           // overlay
        Assert.DoesNotContain("close bigtool", on.Log);              // no window to close
        Assert.True(report!.AndroidStopped);
        Assert.Equal(["opera"], report.Heavy);
    }

    [Fact]
    public void Browsers_stay_open_when_the_browser_switch_is_off()
    {
        static ReliefProcess R(int pid, string exe, long mb) => new(pid, exe, $@"C:\Apps\{exe}.exe", ProcessKind.Normal, true, mb << 20);
        List<ReliefProcess> Procs() => [R(10, "opera", 900), R(20, "chrome", 600), R(30, "Notion", 500)];
        Assert.True(new InterfacePreferences().BoostCloseBrowsers); // on by default, same as the switch above it

        var keep = new FakeSystem { List = Procs() };
        MemoryReliefReport? report = null;
        new MemoryReliefStep(keep, () => [], r => report = r, Self, closeHeavy: () => true, closeBrowsers: () => false).Apply(Game);
        Assert.DoesNotContain("close opera", keep.Log);
        Assert.DoesNotContain("close chrome", keep.Log);
        Assert.Contains("close Notion", keep.Log);
        Assert.Equal(["Notion"], report!.Heavy);

        var close = new FakeSystem { List = Procs() };
        new MemoryReliefStep(close, () => [], null, Self, closeHeavy: () => true, closeBrowsers: () => true).Apply(Game);
        Assert.Contains("close opera", close.Log);
        Assert.Contains("close chrome", close.Log);
    }

    [Fact]
    public void A_browser_the_player_listed_still_closes_with_the_browser_switch_off()
    {
        var sys = new FakeSystem { List = [new(10, "opera", @"C:\Apps\opera.exe", ProcessKind.Normal, true, 900L << 20)] };
        new MemoryReliefStep(sys, () => ["opera"], null, Self, closeHeavy: () => true, closeBrowsers: () => false).Apply(Game);
        Assert.Contains("close opera", sys.Log); // "Fechar antes de jogar" is the player's own choice
    }
}
