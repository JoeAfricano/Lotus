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
// - Full screen; the controller is read (XInput) only while the big screen is open, and obeyed only while the player sees
//   Lotus: in front and not covered by the game (PadGate).
// - While a library game runs, a light 10 Hz check watches only for the View + Menu hold that brings Lotus to the front.
// - Pausing freezes the game in memory (nothing on disk): it survives while the PC stays on. Lotus closing lets it run again.
public sealed partial class MainWindow
{
    private QuickResume? quickResume;
    private WindowsSessionGuard? sessionGuard;
    private readonly WindowsGameFreezer freezer = new();
    private readonly XInputPad navPad = new(), comboPad = new();
    private readonly PadNavigator padNavigator = new();
    private readonly PadGate padGate = new();
    private readonly FocusHandover focusHandover = new();
    private WindowPlace bigPlace = WindowPlace.Behind;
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
            Seen = () => LotusPlace() != WindowPlace.Covered,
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
            Achievements = () => achievements.SummaryText,
            OpenUri = uri => _ = Windows.System.Launcher.LaunchUriAsync(uri),
            QuickResumeOn = () => preferences.Current.QuickResume,
            SetQuickResume = on =>
            {
                if (preferences.Current.QuickResume == on) return;
                preferences.Update(preferences.Current with { QuickResume = on });
                Serilog.Log.Information("Quick resume {State}", on ? "on" : "off");
            },
            Modes = BigScreenModesAsync,
            CanHibernate = () => WindowsSessionGuard.HibernateAvailable,
            Assets = id => catalog.AssetsAsync(id, CancellationToken.None),
            Details = id => catalog.SteamDetailsAsync(id, CancellationToken.None),
            Hibernate = HibernateKeepingGame,
            TvStreaming = () => tvStreaming,
            Tv = tvHost ??= new Lotus.Infrastructure.TvStream.SunshineHost(new WindowsTokenVault("Lotus.Sunshine"), Serilog.Log.Logger),
        });
        Closed += (_, _) => tvHost?.Dispose();
        try
        {
            sessionGuard = new WindowsSessionGuard(WinRT.Interop.WindowNative.GetWindowHandle(this),
                () => quickResume?.BlocksShutdown == true && quickResume.Paused is { } kept ? text.Format("BsShutdownReason", kept.Name) : null);
            sessionGuard.Woke += (_, _) => DispatcherQueue.TryEnqueueSafe(OnWoke);
            quickResume.Changed += (_, _) => DispatcherQueue.TryEnqueueSafe(() => sessionGuard?.Update());
            sessionGuard.Update();
            Closed += (_, _) => sessionGuard?.Dispose();
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Kept game: shutdown guard unavailable"); }
        BigScreenButton.Click += (_, _) => EnterBigScreen();
        SetUpModeButton();
        ToolTipService.SetToolTip(BigScreenButton, text["BsOpenHint"]);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(BigScreenButton, text["BsOpen"]);
        var f11 = new KeyboardAccelerator { Key = Windows.System.VirtualKey.F11 };
        f11.Invoked += (_, a) => { a.Handled = true; if (BigScreen.IsOpen) ExitBigScreen(); else EnterBigScreen(); };
        ShellRoot.KeyboardAccelerators.Add(f11);
        ShellRoot.KeyboardAcceleratorPlacementMode = KeyboardAcceleratorPlacementMode.Hidden; // no F11 chip over the screen
        Activated += (_, _) => DispatcherQueue.TryEnqueueSafe(UpdatePadPolling); // after the shell's own handler updated windowActive
    }

    private Lotus.Infrastructure.TvStream.SunshineHost? tvHost;

    // Started from the TV (the "Lotus" app in Moonlight, through Sunshine): the window comes back and Modo Lotus opens.
    // Opened from the TV (the "Lotus" app in Moonlight). streaming: launched by Sunshine, so the TV is playing now.
    // At launch the window has no layout yet: wait for its first one before opening.
    public void OpenLotusModeFromTv(bool streaming)
    {
        if (streaming) TvStreamBegan();
        BringBack();
        if (Content is FrameworkElement { IsLoaded: false } root)
        {
            void Ready(object? s, RoutedEventArgs e) { root.Loaded -= Ready; DispatcherQueue.TryEnqueueSafe(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => OpenLotusModeFromTv(false)); }
            root.Loaded += Ready;
            return;
        }
        EnterBigScreen(animate: true);
        Serilog.Log.Information("Modo Lotus opened from the TV (stream {Streaming})", tvStreaming);
        UpdateTvDim();
    }
    private bool tvStreaming;
    private Lotus.Infrastructure.TvStream.TvDimmer? tvDimmer;

    // The PC monitor goes dark only while a game runs during a TV stream (the TV's picture is captured before the
    // monitor's brightness and the card's color curve, so it is not affected). Back to normal when the game closes.
    private void UpdateTvDim()
    {
        tvDimmer ??= new Lotus.Infrastructure.TvStream.TvDimmer(CalibrationDriver);
        var dimmer = tvDimmer;
        var want = tvStreaming && bigRunning is not null;
        if (want == dimmer.Dimmed)
        {
            if (want) _ = Task.Run(() => { try { dimmer.Keep(); } catch (Exception ex) { Serilog.Log.Warning(ex, "TV stream: monitor"); } });
            return;
        }
        _ = Task.Run(() =>
        {
            try { var ok = want ? dimmer.Dim() : dimmer.Restore(); Serilog.Log.Information("TV stream: PC monitor {Action} {Ok}", want ? "dimmed" : "restored", ok); }
            catch (Exception ex) { Serilog.Log.Warning(ex, "TV stream: monitor"); }
        });
    }

    // Sunshine sets the PC screen to the TV's frame rate (60 Hz) before it starts Lotus. A game can put its own rate back
    // when it opens (RDR2, 18/12/2026: 60 -> 74.973 Hz mid-stream, so 75 frames were squeezed into the TV's 60 and the
    // picture stuttered). While the stream lasts and a game runs, Lotus asks the stream's rate again, a few times at
    // most (never a fight). Sunshine itself puts the player's rate back when the stream ends.
    private Lotus.Core.Games.GameDisplayMode? tvRate;
    private int tvRateTries;
    private void CaptureTvRate()
    {
        tvRate = null; tvRateTries = 0;
        var display = games.DisplayControl;
        if (display is null) return;
        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(3000); // Sunshine sets the TV's rate as the stream starts: read it once that is done
                if (!tvStreaming) return;
                var device = display.Modes().Select(m => m.Device).FirstOrDefault();
                tvRate = device is null ? null : display.Current(device);
                Serilog.Log.Information("TV stream: screen at {Hz} Hz when the stream started", tvRate?.Hz);
            }
            catch (Exception ex) { Serilog.Log.Warning(ex, "TV stream: screen rate"); }
        });
    }
    private void HoldTvRate()
    {
        if (!tvStreaming || bigRunning is null || tvRate is not { } want || games.DisplayControl is not { } display || tvRateTries >= 3) return;
        _ = Task.Run(() =>
        {
            try
            {
                if (display.Current(want.Device) is not { } now || now.Hz == want.Hz || !now.SameOutput(want)) return;
                tvRateTries++;
                var ok = display.SetHz(now, want.Hz);
                Serilog.Log.Information("TV stream: screen was at {Now} Hz during the game; asked {Want} Hz again: {Ok}", now.Hz, want.Hz, ok);
            }
            catch (Exception ex) { Serilog.Log.Warning(ex, "TV stream: screen rate"); }
        });
    }

    // Sunshine says the TV stopped (or Lotus starts after a stream that ended while it was closed).
    // Sunshine says the TV started playing (any app in Moonlight, also "Desktop"), or Lotus opened during a stream:
    // from now on the player has only the controller. The per-game rate switch (Modo Console) steps aside: the rate
    // is the TV's, and Lotus holds it while a game runs.
    public void TvStreamBegan()
    {
        if (tvStreaming) return;
        tvStreaming = true; tvAway = null;
        tray?.SetStatus(text["BsTvStreaming"]);
        presentation?.Suspend(true);
        CaptureTvRate();
        UpdateTvDim();
        if (lightTimer is not null) lightTimer.Interval = TimeSpan.FromSeconds(3); // controller only: notice games and covers sooner
        Serilog.Log.Information("TV stream: started");
    }

    // Controller only: a launcher, a crash reporter or an error box can cover Modo Lotus with no game running, and from
    // the TV there is no mouse to bring it back. Lotus comes back to the front by itself: after a game was seen and
    // is gone for a few seconds, or when nothing was launched and something else stays in front. A game still loading
    // after "Jogar" gets two minutes (launchers such as Rockstar's take long) before Lotus steps in.
    private DateTimeOffset? tvAway;
    private DateTimeOffset tvGameSeen, tvBrought;
    private void KeepLotusInFront()
    {
        if (!tvStreaming || !BigScreen.IsOpen) { tvAway = null; return; }
        var now = DateTimeOffset.Now;
        if (bigRunning is { } game)
        {
            // Lotus came forward over a launcher that then started the real game: the game gets the screen.
            if (now - tvBrought < TimeSpan.FromMinutes(2) && LotusPlace() == WindowPlace.Front) { tvBrought = default; GiveFocus(game); }
            tvGameSeen = now; tvAway = null; return;
        }
        if (quickResume?.Paused is not null) { tvGameSeen = now; tvAway = null; return; }
        if (LotusPlace() == WindowPlace.Front) { tvAway = null; return; }
        tvAway ??= now;
        var launched = BigScreen.LastLaunch;
        var wait = now - launched < TimeSpan.FromMinutes(2) && launched > tvGameSeen ? TimeSpan.FromMinutes(2) - (now - launched) : TimeSpan.FromSeconds(10);
        if (now - tvAway.Value < wait) return;
        tvAway = null; tvBrought = now;
        Serilog.Log.Information("TV stream: Lotus was not in front with no game running; brought back");
        ShowFromTray();
        try { WindowsGameFreezer.Bring(WinRT.Interop.WindowNative.GetWindowHandle(this)); }
        catch (Exception ex) { Serilog.Log.Debug(ex, "TV stream: bring to front"); }
        BigScreen.Reveal();
    }

    public void TvStreamEnded()
    {
        Lotus.Infrastructure.TvStream.TvStreamMarker.Clear();
        presentation?.Suspend(false);
        tvStreaming = false; tvRate = null; tvAway = null;
        if (lightTimer is not null) lightTimer.Interval = TimeSpan.FromSeconds(10);
        tray?.SetStatus(null);
        UpdateTvDim();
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
        bigPlace = windowActive ? LotusPlace() : WindowPlace.Behind;
        BigScreen.SetActive(bigPlace == WindowPlace.Front);
        var want = BigScreen.IsOpen && windowActive;
        if (!want) { padTimer?.Stop(); padGate.Close(); return; }
        if (padTimer is null)
        {
            padTimer = DispatcherQueue.CreateTimer();
            padTimer.Interval = TimeSpan.FromMilliseconds(16);
            padTimer.Tick += (_, _) => PollPad();
        }
        if (!padTimer.IsRunning) padTimer.Start();
    }

    private WindowPlace LotusPlace() => WindowPlacement.Of(WinRT.Interop.WindowNative.GetWindowHandle(this));

    private void PollPad()
    {
        try
        {
            var place = LotusPlace();
            if (place != bigPlace)
            {
                if (WindowPlace.Covered == place || WindowPlace.Covered == bigPlace) Serilog.Log.Information("Big screen: Lotus {Before} -> {Place}, game {Game}", bigPlace, place, bigRunning?.Name);
                bigPlace = place;
                BigScreen.SetActive(place == WindowPlace.Front); // nothing moves behind the game
            }
            if (focusHandover.Step(place, bigRunning is not null, padClock.Elapsed) && bigRunning is { } covering) GiveFocus(covering);
            var state = navPad.Read();
            if (state.Connected != padConnected) { padConnected = state.Connected; BigScreen.SetPad(padConnected); }
            var now = padClock.Elapsed;
            var listening = padGate.Open(place, state);
            var commands = padNavigator.Step(state, now); // also while not listening: what is held stays known
            if (place != WindowPlace.Front) return;
            if (uiCombo.Step(state, now) && bigRunning is { } game) { OpenInGameMenu(game); return; }
            if (listening) foreach (var command in commands) BigScreen.HandlePad(command);
        }
        catch (Exception ex) { Serilog.Log.Warning(ex, "Big screen: controller"); padTimer?.Stop(); }
    }

    // Called with each "which game is open" check (every few seconds, already running for light mode).
    private void OnBigScreenGameCheck(GameEntry? running)
    {
        var changed = !string.Equals(bigRunning?.Key, running?.Key, StringComparison.OrdinalIgnoreCase);
        bigRunning = running;
        if (quickResume?.Paused is { } paused && quickResume.Recover() is null)
        {
            // The game itself closed while paused: its helpers run again (and close), the session ends at the next check.
            sessions.Resume(DateTimeOffset.Now);
            Serilog.Log.Information("Quick resume: {Game} is gone; helpers released", paused.Name);
            if (changed is false) DispatcherQueue.TryEnqueueSafe(() => _ = CheckGameAsync());
        }
        if (changed && BigScreen.IsOpen && !BigScreen.SheetOpen) BigScreen.Refresh(); // redraw only when a game opened or closed
        if (changed) tvRateTries = 0;
        UpdateTvDim(); // also puts the dark curve back if the game reset it
        HoldTvRate();
        KeepLotusInFront();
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
        if (BigScreen.SheetOpen && LotusPlace() == WindowPlace.Front) return;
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

    // Guardar: the game's sound fades out first, then it is frozen; its level is put back while it sleeps (a frozen
    // process makes no sound), so nothing is left changed if Lotus closes.
    private async Task<FreezeResult> PauseGame(GameEntry game)
    {
        if (!preferences.Current.QuickResume) return FreezeResult.Failed; // switched off by the player
        var audio = await Task.Run(() => GameAudio.Of(freezer.GameProcesses(game).Select(p => p.Pid)));
        FreezeResult result;
        try
        {
            await audio.RampAsync(1f, 0f, 380);
            result = quickResume!.Pause(game, DateTimeOffset.Now);
        }
        finally { await Task.Run(audio.Restore); }
        Serilog.Log.Information("Quick resume: keep {Game} → {Result}, {Windows} windows hidden, {Freed} MB moved out of RAM", game.Name, result,
            quickResume.Paused?.Windows?.Count ?? 0, (quickResume.Paused?.FreedBytes ?? 0) >> 20);
        if (result == FreezeResult.Ok) sessions.Pause(DateTimeOffset.Now);
        return result;
    }

    // The Modo Lotus pill in the title bar: its name, the sheen clipped to its round shape, and on hover a
    // rosé glow plus one light passing over it (once per hover; nothing loops). Without motion only the glow shows.
    private void SetUpModeButton()
    {
        ModeText.Text = text["BsOpen"];
        ModeInner.SizeChanged += (_, e) => ModeInner.Clip = new Microsoft.UI.Xaml.Media.RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, e.NewSize.Width, e.NewSize.Height) };
        Microsoft.UI.Xaml.Media.Animation.Storyboard? hover = null;
        void Glow(bool on)
        {
            hover?.Stop();
            var motion = BigScreenMotion();
            var sb = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
            void Animate(DependencyObject target, string property, double? from, double to, int ms)
            {
                var a = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation { From = from, To = to, Duration = TimeSpan.FromMilliseconds(motion ? ms : 1), EnableDependentAnimation = true,
                    EasingFunction = new Microsoft.UI.Xaml.Media.Animation.CubicEase { EasingMode = Microsoft.UI.Xaml.Media.Animation.EasingMode.EaseOut } };
                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(a, target);
                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(a, property);
                sb.Children.Add(a);
            }
            Animate(ModeGlow, "Opacity", null, on ? 1 : 0, on ? 240 : 320);
            if (on && motion)
            {
                ModeSheen.Opacity = 1;
                Animate(ModeSheenMove, "TranslateX", -50, ModeInner.ActualWidth + 20, 700);
            }
            else ModeSheen.Opacity = 0;
            hover = sb;
            sb.Begin();
        }
        BigScreenButton.PointerEntered += (_, _) => Glow(true);
        BigScreenButton.PointerExited += (_, _) => Glow(false);
        // Keyboard focus keeps the system focus ring: the window gives this button focus when it opens, and a glow that
        // stays lit from the start would not be "on hover" anymore.
    }

    // "Desligar guardando": Windows hibernates (everything open goes to the disk), the kept game included. Lotus comes
    // back with the PC and opens the big screen on it (OnWoke). False when Windows did not hibernate.
    private bool HibernateKeepingGame()
    {
        Serilog.Log.Information("Kept game: hibernating with {Game} kept", quickResume?.Paused?.Name);
        var ok = WindowsSessionGuard.Hibernate();
        if (!ok) Serilog.Log.Warning("Kept game: hibernation refused ({Error})", System.Runtime.InteropServices.Marshal.GetLastWin32Error());
        return ok;
    }

    // The PC woke up (hibernation or sleep). The game's screen mode is checked and asked again only if it was lost; a kept
    // game brings the big screen back on it, with Continuar first.
    private void OnWoke()
    {
        presentation?.Verify();
        if (quickResume?.Recover() is not { } kept) return;
        Serilog.Log.Information("Kept game: PC woke with {Game} still kept", kept.Name);
        if (!BigScreen.IsOpen) EnterBigScreen(animate: false);
        else { BigScreen.Refresh(); BigScreen.Reveal(); }
        ShowFromTray();
        try { WindowsGameFreezer.Bring(WinRT.Interop.WindowNative.GetWindowHandle(this)); }
        catch (Exception ex) { Serilog.Log.Debug(ex, "Kept game: bring to front"); }
    }

    // Continuar: the game wakes silent and comes up in front, then its sound fades in (always back to the player's level).
    private async Task<bool> ContinueGame()
    {
        var paused = quickResume!.Paused;
        var audio = paused is null ? null : await Task.Run(() => GameAudio.Of(paused.Processes.Select(p => p.Pid)));
        bool ok;
        try
        {
            audio?.Set(0f);
            ok = quickResume.Continue(focus: true);
            if (ok && audio is not null) { await Task.Delay(450); await audio.RampAsync(0f, 1f, 800); }
        }
        finally { if (audio is not null) await Task.Run(audio.Restore); }
        if (!ok && quickResume.Paused is not null) { Serilog.Log.Warning("Quick resume: {Game} could not run again; still kept", paused?.Name); return false; }
        sessions.Resume(DateTimeOffset.Now);
        Serilog.Log.Information("Quick resume: continue {Game} → {Ok}", paused?.Name, ok);
        if (ok && paused is not null) verdictPending = games.InstalledGames().FirstOrDefault(g => string.Equals(g.Key, paused.GameKey, StringComparison.OrdinalIgnoreCase));
        return ok;
    }

    // The game is on top of Lotus but Windows left the focus here: it gets the focus, if it really is the one on top.
    private void GiveFocus(GameEntry game)
    {
        var pids = freezer.GameProcesses(game).Select(p => p.Pid).ToList();
        if (!pids.Contains(WindowPlacement.PidOver(WinRT.Interop.WindowNative.GetWindowHandle(this)))) return;
        Serilog.Log.Information("Big screen: {Game} was on top without the focus; given to it → {Ok}", game.Name, WindowsGameFreezer.FocusWindowOf(pids));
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
