using System.Runtime.InteropServices;
using Lotus.Core.Games;
using Lotus.Infrastructure.Games;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Lotus.App;

// Big-screen mode (controller first) and "Pausa rápida" (continue where you left off).
// - Opens from the icon at the top right, F11, or by holding View + Menu while a game runs.
// - Full screen; the controller is read (XInput) only while the big screen is open and Lotus is in front.
// - While a library game runs, a light 10 Hz check watches only for the View + Menu hold that brings Lotus to the front.
// - Pausing freezes the game in memory (nothing on disk): it survives while the PC stays on. Lotus closing lets it run again.
public sealed partial class MainWindow
{
    private QuickResume? quickResume;
    private readonly WindowsGameFreezer freezer = new();
    private readonly XInputPad navPad = new(), comboPad = new();
    private readonly PadNavigator padNavigator = new();
    private readonly ComboHold uiCombo = new(TimeSpan.FromMilliseconds(700)), backgroundCombo = new(TimeSpan.FromMilliseconds(700));
    private readonly System.Diagnostics.Stopwatch padClock = System.Diagnostics.Stopwatch.StartNew();
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? padTimer;
    private System.Threading.Timer? comboTimer;
    private bool padConnected, bigAnimate;
    private Windows.Graphics.RectInt32? windowBeforeBig; // the window comes back exactly where it was
    private GameEntry? bigRunning, verdictPending;

    private void SetUpBigScreen()
    {
        quickResume = new QuickResume(freezer, new JsonQuickResumeStore(), ex => Serilog.Log.Warning(ex, "Quick resume"));
        if (quickResume.Recover() is { } still) Serilog.Log.Information("Quick resume: {Game} is still paused", still.Name);
        BigScreen.Initialize(new Controls.BigScreenHost
        {
            Text = text,
            Games = games,
            Resume = quickResume,
            Running = () => bigRunning,
            RunningSince = () => sessions.StartedAt,
            Exit = ExitBigScreen,
            Pause = PauseGame,
            Continue = ContinueGame,
            BackToGame = BackToGame,
            CloseGame = CloseGame,
            Memory = PcMemory,
            Animate = () => bigAnimate && BigScreenMotion(),
            Motion = BigScreenMotion,
            Profile = () => (preferences.Current.DisplayName is { Length: > 0 } n ? n : text["ObDefaultName"], preferences.Current.AvatarPath),
            Catalog = gameList,
            Want = WantGame,
            DiaryEntry = key => diary.Get(key),
            WantList = () => diary.Entries,
            OpenUri = uri => _ = Windows.System.Launcher.LaunchUriAsync(uri),
            QuickResumeOn = () => preferences.Current.QuickResume,
            SetQuickResume = on =>
            {
                if (preferences.Current.QuickResume == on) return;
                preferences.Update(preferences.Current with { QuickResume = on });
                Serilog.Log.Information("Quick resume {State}", on ? "on" : "off");
            },
            Modes = BigScreenModesAsync,
        });
        BigScreenButton.Click += (_, _) => EnterBigScreen();
        ToolTipService.SetToolTip(BigScreenButton, text["BsOpenHint"]);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(BigScreenButton, text["BsOpen"]);
        var f11 = new KeyboardAccelerator { Key = Windows.System.VirtualKey.F11 };
        f11.Invoked += (_, a) => { a.Handled = true; if (BigScreen.IsOpen) ExitBigScreen(); else EnterBigScreen(); };
        ShellRoot.KeyboardAccelerators.Add(f11);
        ShellRoot.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden; // no F11 chip over the screen
        Activated += (_, _) => DispatcherQueue.TryEnqueueSafe(UpdatePadPolling); // after the shell's own handler updated windowActive
    }

    public void EnterBigScreen(bool animate = true)
    {
        if (quickResume is null) return;
        if (BigScreen.IsOpen) { BigScreen.FocusFirst(); return; }
        bigAnimate = animate;
        windowBeforeBig = AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Restored } ? new(AppWindow.Position.X, AppWindow.Position.Y, AppWindow.Size.Width, AppWindow.Size.Height) : null;
        try { AppWindow.SetPresenter(AppWindowPresenterKind.FullScreen); }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: full screen"); }
        BigScreen.SetPad(navPad.Read().Connected);
        tray?.ClearBalloon(); // no Windows notice left over the big screen
        BigScreen.Open();
        UpdatePadPolling();
        Serilog.Log.Information("Big screen opened");
    }

    private void ExitBigScreen()
    {
        if (!BigScreen.IsOpen) return;
        BigScreen.Close();
        try
        {
            AppWindow.SetPresenter(AppWindowPresenterKind.Overlapped);
            if (windowBeforeBig is { } r) AppWindow.MoveAndResize(r);
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: leave full screen"); }
        UpdatePadPolling();
        Serilog.Log.Information("Big screen closed");
    }

    // Controller navigation: ~60 reads a second, only while the big screen is open and Lotus is the active window.
    private bool BigScreenMotion() => !preferences.Current.ReduceMotion && (Motion.Active || preferences.Current.AnimateDespiteWindows);

    private void UpdatePadPolling()
    {
        BigScreen.SetActive(windowActive);
        var want = BigScreen.IsOpen && windowActive;
        if (!want) { padTimer?.Stop(); return; }
        if (padTimer is null)
        {
            padTimer = DispatcherQueue.CreateTimer();
            padTimer.Interval = TimeSpan.FromMilliseconds(16);
            padTimer.Tick += (_, _) => PollPad();
        }
        if (!padTimer.IsRunning) padTimer.Start();
    }

    private void PollPad()
    {
        try
        {
            var state = navPad.Read();
            if (state.Connected != padConnected) { padConnected = state.Connected; BigScreen.SetPad(padConnected); }
            var now = padClock.Elapsed;
            if (uiCombo.Step(state, now) && bigRunning is { } game) { OpenInGameMenu(game); return; }
            foreach (var command in padNavigator.Step(state, now)) BigScreen.HandlePad(command);
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: controller"); padTimer?.Stop(); }
    }

    // Called with each "which game is open" check (every few seconds, already running for light mode).
    private void OnBigScreenGameCheck(GameEntry? running)
    {
        var changed = !string.Equals(bigRunning?.Key, running?.Key, StringComparison.OrdinalIgnoreCase);
        bigRunning = running;
        if (quickResume?.Paused is not null && quickResume.Recover() is null) Serilog.Log.Information("Quick resume: the paused game is gone");
        if (changed && BigScreen.IsOpen && !BigScreen.SheetOpen) BigScreen.Refresh(); // redraw only when a game opened or closed
        if (running is null) { comboTimer?.Dispose(); comboTimer = null; return; }
        comboTimer ??= new System.Threading.Timer(_ =>
        {
            try
            {
                if (backgroundCombo.Step(comboPad.Read(), padClock.Elapsed) && bigRunning is { } game)
                    DispatcherQueue.TryEnqueueSafe(() => OpenInGameMenu(game));
            }
            catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen: combo check"); }
        }, null, TimeSpan.Zero, TimeSpan.FromMilliseconds(100));
    }

    // View + Menu while playing: Lotus comes to the front in big-screen mode with the in-game menu.
    private void OpenInGameMenu(GameEntry game)
    {
        if (BigScreen.SheetOpen && windowActive) return;
        if (!BigScreen.IsOpen) EnterBigScreen(animate: false);
        ShowFromTray();
        try { WindowsGameFreezer.Bring(WinRT.Interop.WindowNative.GetWindowHandle(this)); }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Big screen: bring to front"); }
        var ask = verdictPending; verdictPending = null;
        BigScreen.ShowInGameMenu(game, ask);
    }

    // Modo PC / Modo Console for the big screen's game page: the same plans and actions as "Otimizar este jogo".
    private async Task<Controls.BigScreenModes?> BigScreenModesAsync(GameEntry game)
    {
        var tune = await games.TuneAsync(game);
        if (tune is null) return null;
        var (hz, rate) = await games.MaxRateAsync();
        var prefs = games.PrefsFor(game);
        var vrr = tune.Settings.Recommendation.AdaptiveSync;
        var info = tune.LowLatency is { } i ? i with { UsesFrameGen = prefs.UseFrameGen } : null;
        var nvidia = info?.Nvidia == true;
        return new(PlayModes.Current(prefs), PlayModes.For(PlayModes.Pc, hz, rate, prefs.UseFrameGen, nvidia, vrr), PlayModes.For(PlayModes.Console, hz, rate, prefs.UseFrameGen, nvidia, vrr), tune.Running,
            mode => mode == PlayModes.Console ? games.UseConsoleModeAsync(game, info, vrr) : games.UsePcModeAsync(game, info, vrr));
    }

    private FreezeResult PauseGame(GameEntry game)
    {
        if (!preferences.Current.QuickResume) return FreezeResult.Failed; // switched off by the player
        var result = quickResume!.Pause(game, DateTimeOffset.Now);
        Serilog.Log.Information("Quick resume: pause {Game} → {Result}", game.Name, result);
        if (result == FreezeResult.Ok) sessions.Pause(DateTimeOffset.Now);
        return result;
    }

    private bool ContinueGame()
    {
        var paused = quickResume!.Paused;
        var ok = quickResume.Continue(focus: true);
        sessions.Resume(DateTimeOffset.Now);
        Serilog.Log.Information("Quick resume: continue {Game} → {Ok}", paused?.Name, ok);
        if (ok && paused is not null) verdictPending = games.InstalledGames().FirstOrDefault(g => string.Equals(g.Key, paused.GameKey, StringComparison.OrdinalIgnoreCase));
        return ok;
    }

    private void BackToGame(GameEntry game)
    {
        var pids = freezer.GameProcesses(game).Select(p => p.Pid).ToList();
        if (!WindowsGameFreezer.FocusWindowOf(pids)) Serilog.Log.Information("Big screen: no window to focus for {Game}", game.Name);
    }

    // Confirmed on screen first ("anything not saved in the game will be lost").
    private void CloseGame(GameEntry game)
    {
        if (quickResume?.IsPaused(game) == true) { quickResume.Close(); return; }
        freezer.Terminate(freezer.GameProcesses(game));
        Serilog.Log.Information("Big screen: closed {Game}", game.Name);
    }

    // Lotus closing: a frozen game must never stay frozen without Lotus around to continue it.
    private void ReleasePausedGame()
    {
        comboTimer?.Dispose(); comboTimer = null;
        padTimer?.Stop();
        if (quickResume?.Paused is not { } p) return;
        var ok = quickResume.Continue(focus: false);
        sessions.Resume(DateTimeOffset.Now);
        Serilog.Log.Information("Quick resume: Lotus closing, {Game} runs again → {Ok}", p.Name, ok);
    }

    private static (double Used, double Total)? PcMemory()
    {
        var status = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        if (!GlobalMemoryStatusEx(ref status) || status.TotalPhys == 0) return null;
        const double gb = 1073741824.0;
        return ((status.TotalPhys - status.AvailPhys) / gb, status.TotalPhys / gb);
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus { public uint Length, MemoryLoad; public ulong TotalPhys, AvailPhys, TotalPageFile, AvailPageFile, TotalVirtual, AvailVirtual, AvailExtendedVirtual; }
    [DllImport("kernel32.dll")] private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);
}
