using Lotus.Core;
using Lotus.Core.Benchmark;
using Lotus.Infrastructure.Benchmark;
using Lotus.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Serilog;
using Serilog.Formatting.Json;
using System.Globalization;
using Lotus.Core.Telemetry;
using Lotus.Infrastructure.Telemetry;

namespace Lotus.App;

public partial class App : Application
{
    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern int MessageBoxW(IntPtr hwnd, string text, string caption, uint type);
    public static ITextCatalog Text { get; private set; } = new TextCatalog();
    private ServiceProvider? services;
    private Window? window;
    // Needed by WinUI pickers in an unpackaged app.
    public static nint WindowHandle { get; private set; }
    private bool restoreFailed; // a backup that could not be put back at start: said once the window is open
    public App() => InitializeComponent();
    // Reversible per-user feature actions offered by the profiles (same journal as the power plan).
    private static Dictionary<string, Lotus.Core.Optimization.OptimizationEngine> FeatureEngines(Lotus.Infrastructure.Optimization.SqliteOptimizationJournal journal)
    {
        var registry = new Lotus.Infrastructure.Optimization.WindowsUserRegistry();
        return new()
        {
            ["background-recording"] = new(journal, Lotus.Core.Optimization.RegistryDwordAction.BackgroundRecording(registry)),
            ["gamemode"] = new(journal, Lotus.Core.Optimization.RegistryDwordAction.GameMode(registry)),
            [Lotus.Core.Optimization.DisplayRefreshAction.FeatureId] = new(journal, new Lotus.Core.Optimization.DisplayRefreshAction(new Lotus.Infrastructure.Optimization.WindowsDisplayModes()))
        };
    }
    private static void CleanBeforeUninstall(ITextCatalog text, bool silent)
    {
        var data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus");
        var failed = Task.Run(() => Lotus.Infrastructure.Setup.UninstallCleanup.RunAsync(Lotus.Infrastructure.Setup.UninstallCleanup.Steps(data, new WindowsTokenVault("Lotus.Sunshine")))).GetAwaiter().GetResult();
        if (silent) return; // nobody to answer: the player's DNS, RivaTuner and NVIDIA settings stay as they are
        if (failed.Contains("sunshine")) MessageBoxW(IntPtr.Zero, text["SetupTvLeft"], "Lotus", 0x30);
        if (Lotus.Infrastructure.Setup.UninstallCleanup.HasSystemChanges(data) && MessageBoxW(IntPtr.Zero, text["SetupUndoAsk"], "Lotus", 0x24) == 6
            && !Lotus.Infrastructure.Setup.UninstallCleanup.UndoSystemChanges(data)) MessageBoxW(IntPtr.Zero, text["SetupUndoFailed"], "Lotus", 0x30);
    }
    private Mutex? single;          // held for the life of the main instance
    private EventWaitHandle showSignal = null!, lotusModeSignal = null!, tvEndSignal = null!, tvStartSignal = null!, tvBeginSignal = null!;
    private static bool FromSunshine => Environment.GetEnvironmentVariable("SUNSHINE_APP_ID") is { Length: > 0 };
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Short-lived elevated helper for RivaTuner profile edits: no window, no services, fixed allow-list.
        if (Lotus.Infrastructure.Integrations.RtssElevatedHelper.TryRun(Environment.GetCommandLineArgs()) is { } helperExit) { Environment.Exit(helperExit); return; }
        // Short-lived elevated helper that saves the GPU tune into MSI Afterburner's profiles (backup, check, roll back).
        if (Lotus.Infrastructure.Integrations.AfterburnerElevatedHelper.TryRun(Environment.GetCommandLineArgs()) is { } abExit) { Environment.Exit(abExit); return; }
        // Short-lived elevated helper for the DNS switch (fixed provider list, backup in the user's Lotus folder).
        if (Lotus.Infrastructure.Tools.DnsElevatedHelper.TryRun(Environment.GetCommandLineArgs()) is { } dnsExit) { Environment.Exit(dnsExit); return; }
        // Short-lived elevated helper that stops ETW sessions Lotus left stuck (names "Lotus*-<32 hex>" only) before a recording.
        if (Lotus.Infrastructure.Benchmark.EtwElevatedHelper.TryRun(Environment.GetCommandLineArgs()) is { } etwExit) { Environment.Exit(etwExit); return; }
        // Uninstall: puts back what other programs and Windows would be left with (see UninstallCleanup).
        if (Lotus.Infrastructure.Setup.UninstallCleanup.TryRunElevated(Environment.GetCommandLineArgs()) is { } undoExit) { Environment.Exit(undoExit); return; }
        if (Environment.GetCommandLineArgs().Contains(Lotus.Infrastructure.Setup.UninstallCleanup.Argument))
        {
            CleanBeforeUninstall(new TextCatalog(System.Globalization.CultureInfo.CurrentUICulture.Name.StartsWith("pt") ? "pt-BR" : "en-US"),
                silent: Environment.GetCommandLineArgs().Contains(Lotus.Infrastructure.Setup.UninstallCleanup.SilentArgument));
            Environment.Exit(0); return;
        }
        // Uninstall from Windows' "Installed apps": asks first, keeps the player's data unless they choose otherwise.
        if (Environment.GetCommandLineArgs().Contains(Lotus.Infrastructure.Setup.LotusSetup.UninstallArgument))
        {
            var text = new TextCatalog(System.Globalization.CultureInfo.CurrentUICulture.Name == "en-US" ? "en-US" : "pt-BR");
            if (MessageBoxW(IntPtr.Zero, text["SetupUninstallAsk"], "Lotus", 0x24) == 6) // Yes/No, question
            {
                var removeData = MessageBoxW(IntPtr.Zero, text["SetupUninstallData"], "Lotus", 0x124) == 6; // default No
                CleanBeforeUninstall(text, silent: false); // before the data goes: the backups to undo from are in it
                new Lotus.Infrastructure.Setup.LotusSetup().Uninstall(removeData);
            }
            Environment.Exit(0); return;
        }
        // Overlay preview: a separate, unelevated process that only shows the 3D scene so RivaTuner draws its overlay on it.
        if (Environment.GetCommandLineArgs().Contains(Lotus.Infrastructure.Score.D3D11GpuBenchmark.PreviewArgument))
        {
            var ok = false;
            try { ok = Lotus.Infrastructure.Score.D3D11GpuBenchmark.Preview(); } catch (Exception) { }
            Environment.Exit(ok ? 0 : 2); return;
        }
        // One Lotus at a time: a second launch (Start menu, shortcut) just brings the running one back, even from the tray.
        bool firstInstance;
        // --dev-instance: a development build next to an installed Lotus (its own single-instance names).
        var instance = Environment.GetCommandLineArgs().Contains("--dev-instance") ? @"Local\Lotus.App.Dev" : @"Local\Lotus.App";
        if (Environment.GetCommandLineArgs().Contains("--restarted"))
        {
            // Restarted by Lotus itself (after a restore): wait for the previous instance to close.
            single = new Mutex(false, instance + ".Main");
            try { firstInstance = single.WaitOne(TimeSpan.FromSeconds(20)); } catch (AbandonedMutexException) { firstInstance = true; }
        }
        else single = new Mutex(true, instance + ".Main", out firstInstance);
        if (!firstInstance)
        {
            // "--modo-lotus" (the "Lotus" app in Sunshine, started from the TV): the running Lotus opens Modo Lotus.
            var cmd = Environment.GetCommandLineArgs();
            // Only a launch by Sunshine (it sets SUNSHINE_APP_ID for the apps it starts) counts as the TV playing.
            // Sunshine's start/end commands (any stream) must return at once: Sunshine waits for them.
            if (cmd.Contains(Lotus.Core.TvStream.TvStreamPlan.StreamBeginArgument)) Lotus.Infrastructure.TvStream.TvStreamMarker.Set();
            if (cmd.Contains(Lotus.Core.TvStream.TvStreamPlan.StreamEndArgument)) Lotus.Infrastructure.TvStream.TvStreamMarker.Clear();
            var signal = cmd.Contains(Lotus.Core.TvStream.TvStreamPlan.StreamEndArgument) ? ".TvEnd"
                : cmd.Contains(Lotus.Core.TvStream.TvStreamPlan.StreamBeginArgument) ? ".TvBegin"
                : cmd.Contains(Lotus.Core.TvStream.TvStreamPlan.LotusModeArgument) ? (FromSunshine ? ".TvStart" : ".LotusMode") : ".Show";
            try { using var show = EventWaitHandle.OpenExisting(instance + signal); show.Set(); } catch (WaitHandleCannotBeOpenedException) { }
            Environment.Exit(0); return;
        }
        // The TV stopped playing and Lotus is not open: put the PC monitor back and leave without a window.
        // The TV started playing and Lotus is not open: note it (the Lotus that opens next knows) and leave.
        if (Environment.GetCommandLineArgs().Contains(Lotus.Core.TvStream.TvStreamPlan.StreamBeginArgument))
        {
            Lotus.Infrastructure.TvStream.TvStreamMarker.Set();
            Environment.Exit(0); return;
        }
        if (Environment.GetCommandLineArgs().Contains(Lotus.Core.TvStream.TvStreamPlan.StreamEndArgument))
        {
            Lotus.Infrastructure.TvStream.TvStreamMarker.Clear();
            try { new Lotus.Infrastructure.TvStream.TvDimmer(new Lotus.Infrastructure.Display.WindowsDisplayCalibration()).Restore(); } catch (Exception) { }
            Environment.Exit(0); return;
        }
        showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instance + ".Show");
        tvEndSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instance + ".TvEnd");
        tvStartSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instance + ".TvStart");
        tvBeginSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instance + ".TvBegin");
        lotusModeSignal = new EventWaitHandle(false, EventResetMode.AutoReset, instance + ".LotusMode");
        var logPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "Logs", "lotus-.jsonl");
        Log.Logger = new LoggerConfiguration().WriteTo.File(new JsonFormatter(), logPath,
            rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7, fileSizeLimitBytes: 5_000_000, rollOnFileSizeLimit: true).CreateLogger();
        // A restored backup is applied here, before any service reads its files; then the weekly automatic copy.
        try
        {
            var archive = new Lotus.Infrastructure.Backup.LotusBackupArchive();
            if (archive.ApplyPendingReset() is { } archived) Log.Information("Lotus restored to the start; earlier data kept in {Folder}", archived);
            if (archive.ApplyPending() is { } restored) Log.Information("Backup restored from {Created} ({Files} files)", restored.CreatedAt, restored.Files.Count);
            _ = Task.Run(() => { try { archive.AutoBackup(TimeSpan.FromDays(7), keep: 4); } catch (Exception ex) { Log.Warning(ex, "Automatic backup"); } });
        }
        catch (Exception ex) { Log.Warning(ex, "Restore failed"); restoreFailed = true; }
        // XAML errors inside deferred (x:Load) content are swallowed by the framework; keep them visible in the log.
        AppDomain.CurrentDomain.FirstChanceException += (_, e) => { if (e.Exception is Microsoft.UI.Xaml.Markup.XamlParseException || (e.Exception is UnauthorizedAccessException u && u.Message.Contains("Composition"))) Log.Warning(e.Exception, "XAML/composition error"); };
        services = new ServiceCollection().AddSingleton<Serilog.ILogger>(Log.Logger)
            .AddSingleton<IPreferencesStore>(_ => new JsonPreferencesStore(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "preferences.json"), Log.Logger))
            .AddSingleton<PreferencesService>()
            .AddSingleton(_ => new ThemePalette(Resources))
            .AddSingleton<ITextCatalog>(provider => new TextCatalog(provider.GetRequiredService<PreferencesService>().Current.Language))
            .AddSingleton<PreferencesViewModel>()
            .AddSingleton<WindowsHardwareTelemetryProvider>()
            .AddSingleton<IGpuTelemetryProvider, NvmlGpuTelemetryProvider>()
            .AddSingleton<IHardwareTelemetryProvider>(provider => new CompositeHardwareTelemetryProvider(
                provider.GetRequiredService<WindowsHardwareTelemetryProvider>(), provider.GetRequiredService<IGpuTelemetryProvider>(),
                error => Log.Warning(error, "Telemetry source failed")))
            .AddSingleton(provider => new HardwareMonitoringService(provider.GetRequiredService<IHardwareTelemetryProvider>(),
                diagnostic: (message, error) => { if (error is null) Log.Information("{MonitoringEvent}", message); else Log.Warning(error, "{MonitoringEvent}", message); }))
            .AddSingleton<IUiDispatcher>(_ => new UiDispatcher(Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread()))
            .AddSingleton<MonitoringViewModel>()
            .AddSingleton<Lotus.Core.Diagnostics.MemoryAnalysisViewModel>()
            .AddSingleton<ExperienceViewModel>()
            .AddSingleton<ICaptureTargetSource, WindowsCaptureTargets>()
            .AddSingleton<IFrameCaptureProvider>(_ => new PresentMonCaptureProvider(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "Benchmarks"), Log.Logger))
            .AddSingleton<IBenchmarkRepository>(_ => new SqliteBenchmarkRepository(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "benchmarks.db")))
            .AddSingleton(p => new BenchmarkViewModel(p.GetRequiredService<IFrameCaptureProvider>(),
                p.GetRequiredService<IBenchmarkRepository>(), p.GetRequiredService<ICaptureTargetSource>(),
                p.GetRequiredService<MonitoringViewModel>(), p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Benchmark operation failed")))
            .AddSingleton(_ => new Lotus.Infrastructure.Optimization.DisposableOptimizationStore(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "OptimizerSandbox", "journal.db")))
            .AddSingleton(p => new Lotus.Core.Optimization.OptimizationEngine(
                p.GetRequiredService<Lotus.Infrastructure.Optimization.DisposableOptimizationStore>(),
                p.GetRequiredService<Lotus.Infrastructure.Optimization.DisposableOptimizationStore>()))
            .AddSingleton(p => new Lotus.Core.Optimization.OptimizationViewModel(
                p.GetRequiredService<Lotus.Core.Optimization.OptimizationEngine>(), p.GetRequiredService<ITextCatalog>(),
                ex => Log.Warning(ex, "Optimizer test operation failed")))
            .AddSingleton<Lotus.Core.Optimization.IPowerSchemeService, Lotus.Infrastructure.Optimization.WindowsPowerSchemes>()
            .AddSingleton<Lotus.Core.Optimization.IStartupInventory, Lotus.Infrastructure.Optimization.WindowsStartupInventory>()
            .AddSingleton(_ => new Lotus.Infrastructure.Optimization.SqliteOptimizationJournal(
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "Optimizer", "journal.db")))
            .AddSingleton(p => new Lotus.Core.Optimization.PowerProfilesViewModel(
                new Lotus.Core.Optimization.OptimizationEngine(p.GetRequiredService<Lotus.Infrastructure.Optimization.SqliteOptimizationJournal>(),
                    new Lotus.Core.Optimization.PowerSchemeAction(p.GetRequiredService<Lotus.Core.Optimization.IPowerSchemeService>())),
                p.GetRequiredService<Lotus.Core.Optimization.IPowerSchemeService>(), p.GetRequiredService<Lotus.Infrastructure.Optimization.SqliteOptimizationJournal>(),
                p.GetRequiredService<Lotus.Core.Optimization.IStartupInventory>(), p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Power profile operation failed"), new Lotus.Infrastructure.Optimization.WindowsGameFeatures(new Lotus.Infrastructure.Optimization.WindowsDisplayModes()),
                new Lotus.Core.Optimization.OptimizationEngine(p.GetRequiredService<Lotus.Infrastructure.Optimization.SqliteOptimizationJournal>(),
                    new Lotus.Core.Optimization.WindowedOptimizationsAction(new Lotus.Infrastructure.Optimization.WindowsDirectXUserSettings())),
                FeatureEngines(p.GetRequiredService<Lotus.Infrastructure.Optimization.SqliteOptimizationJournal>()),
                new Lotus.Infrastructure.Optimization.WindowsStartupApprovalStore(),
                action => new Lotus.Core.Optimization.OptimizationEngine(p.GetRequiredService<Lotus.Infrastructure.Optimization.SqliteOptimizationJournal>(), action)))
            .AddSingleton(p => new Lotus.Core.Diagnostics.HardwareDiagnosticsViewModel(new Lotus.Infrastructure.Diagnostics.WindowsHardwareFacts(),
                p.GetRequiredService<MonitoringViewModel>(), p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Hardware diagnostics failed")))
            .AddSingleton(p => new Lotus.Core.Games.GamesViewModel(new Lotus.Infrastructure.Games.WindowsGameLibrary(),
                new Lotus.Infrastructure.Games.JsonManualGameStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "games.json")),
                new Lotus.Infrastructure.Games.WindowsGameLauncher(), p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Games operation failed"),
                new Lotus.Infrastructure.Games.WindowsSystemProfile(new Lotus.Infrastructure.Optimization.WindowsDisplayModes()),
                [new Lotus.Infrastructure.Games.UnrealEngineRecipe(), new Lotus.Infrastructure.Games.NoRestForTheWickedRecipe(), new Lotus.Infrastructure.Games.MinecraftJavaRecipe()],
                new Lotus.Infrastructure.Games.FileGameSettingsStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "GameSettingsBackups")),
                new Lotus.Infrastructure.Games.WindowsGameProcessCheck(),
                new Lotus.Infrastructure.Games.RtssPreferredCaptureProvider(p.GetRequiredService<IFrameCaptureProvider>()), new Lotus.Infrastructure.Games.PdhGpuLoadSampler(), new Lotus.Infrastructure.Games.ScsKillerCli()))
            .AddSingleton(p => new Lotus.Core.Integrations.IntegrationsViewModel(new Lotus.Infrastructure.Integrations.WindowsRtssIntegration(),
                new Lotus.Infrastructure.Integrations.WindowsToolDetector(), p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Integration operation failed"),
                () => { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Environment.ProcessPath!) { UseShellExecute = false, ArgumentList = { Lotus.Infrastructure.Score.D3D11GpuBenchmark.PreviewArgument } })?.Dispose(); return true; }))
            .AddSingleton(p => { var gpu = new Lotus.Infrastructure.Score.D3D11GpuBenchmark(); return new Lotus.Core.Score.LotusScoreViewModel(new Lotus.Infrastructure.Score.CpuRayBenchmark(), gpu,
                new Lotus.Infrastructure.Score.JsonScoreHistory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "score-history.json")),
                new Lotus.Infrastructure.Score.WindowsScoreMachine(gpu), p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Lotus Score failed")); })
            .AddSingleton(p => new Lotus.Core.Tools.ToolsViewModel(new Lotus.Infrastructure.Tools.WindowsAppCloser(), new Lotus.Infrastructure.Tools.WindowsTempCleaner(),
                new Lotus.Infrastructure.Tools.PingConnectionTester(), new Lotus.Infrastructure.Tools.WindowsDiskHealth(), new Lotus.Infrastructure.Tools.WindowsDriverInfo(),
                p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Tools operation failed"), new Lotus.Infrastructure.Tools.WindowsDnsService(), new Lotus.Infrastructure.Tools.TrustedDriverUpdates(),
                new Lotus.Core.Tools.UninstallerViewModel(new Lotus.Infrastructure.Tools.WindowsUninstaller(), p.GetRequiredService<ITextCatalog>(), ex => Log.Warning(ex, "Uninstaller failed"))))
            .AddSingleton<IAppEvents, AppEvents>().AddSingleton<ShellViewModel>().AddSingleton<MainWindow>().BuildServiceProvider();
        Text = services.GetRequiredService<ITextCatalog>();
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo(Text.Language);
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo(Text.Language);
        var preferences = services.GetRequiredService<PreferencesService>();
        try { var palette = services.GetRequiredService<ThemePalette>(); palette.ApplyAccent(preferences.Current.Accent); palette.Apply(preferences.Current.Theme, preferences.Current.ActiveCustom()); }
        catch (Exception ex) { Log.Error(ex, "Theme palette failed"); }
        Log.Information("Preferences initialized {Status} {Language} {Theme}", preferences.LoadStatus, Text.Language, preferences.Current.Theme);
        // A glitch in one screen (an animation, a binding, an event handler) must not close the whole app: log it
        // and keep going. Only out-of-memory still ends the process.
        UnhandledException += (_, e) =>
        {
            if (e.Exception is OutOfMemoryException) { Log.Fatal(e.Exception, "Unhandled UI exception"); return; }
            Log.Error(e.Exception, "UI error handled; Lotus keeps running"); e.Handled = true;
        };
        // RivaTuner's frametime pipe: open before any game starts, so games opened afterwards send every frame.
        try { Lotus.Infrastructure.Games.RtssFrametimeListener.Shared.Start(); } catch (Exception ex) { Log.Warning(ex, "RTSS frametime pipe not opened"); }
        window = services.GetRequiredService<MainWindow>();
        WindowHandle = WinRT.Interop.WindowNative.GetWindowHandle(window);
        var readyToClose = false;
        var closeRequested = false;
        window.AppWindow.Closing += async (_, e) =>
        {
            if (readyToClose) return;
            e.Cancel = true;
            if (!closeRequested && ((MainWindow)window).WillHideToTray) return; // closing to the tray: keep everything running
            if (closeRequested) return;
            closeRequested = true;
            ((MainWindow)window).PrepareForClose();
            await services.GetRequiredService<BenchmarkViewModel>().ShutdownAsync();
            await services.GetRequiredService<HardwareMonitoringService>().DisposeAsync();
            readyToClose = true;
            window.Close();
        };
        window.Closed += async (_, _) =>
        {
            await services.GetRequiredService<HardwareMonitoringService>().DisposeAsync();
            Log.Information("Application closed"); await services.DisposeAsync(); Log.CloseAndFlush();
        };
        Log.Information("Application started {Version}", (System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)?.InformationalVersion.Split('+')[0] ?? "?");
        window.Activate();
        if (restoreFailed) ((MainWindow)window).SayRestoreFailed();
        StartIntro((MainWindow)window, preferences);
        StartPortsIntegration(window);
        var main = (MainWindow)window;
        new Thread(() => { while (showSignal.WaitOne()) main.DispatcherQueue.TryEnqueueSafe(main.BringBack); }) { IsBackground = true, Name = "Lotus single instance" }.Start();
        new Thread(() => { while (lotusModeSignal.WaitOne()) main.DispatcherQueue.TryEnqueueSafe(() => main.OpenLotusModeFromTv(false)); }) { IsBackground = true, Name = "Lotus mode request" }.Start();
        new Thread(() => { while (tvEndSignal.WaitOne()) main.DispatcherQueue.TryEnqueueSafe(main.TvStreamEnded); }) { IsBackground = true, Name = "TV stream end" }.Start();
        new Thread(() => { while (tvBeginSignal.WaitOne()) main.DispatcherQueue.TryEnqueueSafe(main.TvStreamBegan); }) { IsBackground = true, Name = "TV stream begin" }.Start();
        new Thread(() => { while (tvStartSignal.WaitOne()) main.DispatcherQueue.TryEnqueueSafe(() => main.OpenLotusModeFromTv(streaming: true)); }) { IsBackground = true, Name = "TV stream start" }.Start();
        if (Environment.GetCommandLineArgs().Contains(Lotus.Core.TvStream.TvStreamPlan.LotusModeArgument)) { var tv = FromSunshine; main.DispatcherQueue.TryEnqueueSafe(() => main.OpenLotusModeFromTv(tv)); }
        else if (Lotus.Infrastructure.TvStream.TvStreamMarker.Active) main.DispatcherQueue.TryEnqueueSafe(main.TvStreamBegan); // opened while the TV plays
        else main.DispatcherQueue.TryEnqueueSafe(main.TvStreamEnded); // a stream that ended while Lotus was closed: monitor back to normal
        // Started with Windows: go straight to the tray (the hotkey and background features keep working).
        if (Environment.GetCommandLineArgs().Contains(Lotus.Infrastructure.Setup.WindowsStartup.MinimizedArgument)) (window as MainWindow)?.HideToTray(firstTime: false);
    }

    // Opening intro (full on first run and after updates, short otherwise). Marked as seen when the full one starts,
    // so a crash during it never makes it play again on every launch.
    private static void StartIntro(MainWindow main, PreferencesService preferences)
    {
        try
        {
            var args = Environment.GetCommandLineArgs();
            if (args.Contains(Lotus.Core.TvStream.TvStreamPlan.LotusModeArgument)) return; // opened from the TV: straight to Modo Lotus
            var version = (System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)?.InformationalVersion.Split('+')[0] ?? "";
            var current = preferences.Current;
            var kind = Lotus.Core.Brand.IntroPlan.Decide(current.PlayIntro, current.ReduceMotion, current.IntroSeenVersion, version,
                args.Contains(Lotus.Infrastructure.Setup.WindowsStartup.MinimizedArgument), args.Contains("--restarted"), args.Contains("--dev-instance"),
                args.Contains(Lotus.Core.Brand.IntroPlan.SkipArgument), args.Contains(Lotus.Core.Brand.IntroPlan.ForceArgument));
            if (kind == Lotus.Core.Brand.IntroKind.None) return;
            if (kind == Lotus.Core.Brand.IntroKind.Full) preferences.Update(current with { IntroSeenVersion = version });
            var volume = current.UiSounds ? current.UiSoundVolume / 100.0 * 0.8 : 0;
            main.Intro.Play(kind, Text["IntroSkip"], volume);
        }
        catch (Exception ex) { Log.Warning(ex, "Intro not started"); }
    }

    // Lotus Ports (sibling app): Lotus answers its questions on a local pipe (system checks, runtimes, recent changes,
    // game sessions). Only the installed Lotus writes the registry entry that lets Lotus Ports find it; a development
    // build serves the pipe but stays out of the registry.
    private static Lotus.Infrastructure.PortsLink.LotusIntegrationServer? portsServer;
    private void StartPortsIntegration(Window shown)
    {
        try
        {
            var version = (System.Reflection.Assembly.GetExecutingAssembly().GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false).FirstOrDefault() as System.Reflection.AssemblyInformationalVersionAttribute)?.InformationalVersion.Split('+')[0] ?? "";
            if (services is null) return;
            var handler = new Lotus.Infrastructure.PortsLink.LotusIntegrationHandler(services.GetRequiredService<Lotus.Infrastructure.Optimization.SqliteOptimizationJournal>(),
                services.GetRequiredService<IFrameCaptureProvider>(), Log.Logger,
                () => services.GetRequiredService<PreferencesService>().Current.MeasurePortsSessions);
            (shown as MainWindow)?.AttachPortsSessions(handler); // tray while playing, diary afterwards
            portsServer = new Lotus.Infrastructure.PortsLink.LotusIntegrationServer(Lotus.Integration.Contracts.Protocol.LotusPipeName, handler,
                Lotus.Infrastructure.PortsLink.PipePeer.ClientIsPorts, Log.Logger, version);
            portsServer.Start();
#if !DEBUG
            if (!Environment.GetCommandLineArgs().Contains("--dev-instance") && Environment.ProcessPath is { } exe)
            {
                Lotus.Infrastructure.PortsLink.IntegrationRegistry.RegisterLotus(version, exe);
                shown.Closed += (_, _) => { try { Lotus.Infrastructure.PortsLink.IntegrationRegistry.UnregisterLotus(); } catch (Exception) { } };
            }
#endif
            shown.Closed += async (_, _) => { if (portsServer is not null) await portsServer.DisposeAsync(); };
        }
        catch (Exception ex) { Log.Warning(ex, "Lotus Ports integration not started"); }
    }
}
