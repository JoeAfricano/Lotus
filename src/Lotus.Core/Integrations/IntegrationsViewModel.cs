using CommunityToolkit.Mvvm.ComponentModel;

namespace Lotus.Core.Integrations;

// Complements Lotus can use on the player's behalf: SCSKiller (shaders), RivaTuner (overlay/limiter), MSI Afterburner (sensors).
public sealed record ToolState(bool Installed, string? Version);
public interface IRtssIntegration
{
    ToolState State();
    bool? OverlayConfigured();           // null = profile unreadable
    bool HasBackup();
    Task<bool> ApplyLotusOverlayAsync(); // elevated helper; true only when verified by reading the profile back
    Task<bool> RestoreAsync();
    // Full Lotus overlay (OverlayEditor layout): export without admin, activate/restore through the elevated helper.
    string ExportLayout(string variant = "top"); // "top" (main) or "neon" (optional card)
    bool LayoutActive();
    string? ActiveLayoutName(); // file name of the OverlayEditor layout in use, or null
    bool HasLayoutBackup();
    Task<bool> ActivateLayoutAsync(string variant = "top", bool restart = false); // restart: reopen RivaTuner in the same approved step
    Task<bool> RestoreLayoutAsync();
    // Why the last ActivateLayoutAsync or RestoreLayoutAsync failed: "uac" (permission declined), "plugin" (RivaTuner without OverlayEditor,
    // too old or partly installed), "other", or null.
    string? LastFailure => null;
    // Show/hide key of the overlay: RivaTuner's own (HotkeyHandler plugin, an OverlayHotkeys code, 0 = none) and MSI
    // Afterburner's (null when it is not installed or has none). Setting it goes through the elevated helper.
    uint OverlayHotkey() => 0;
    uint? AfterburnerOverlayHotkey() => null;
    Task<bool> SetOverlayHotkeyAsync(string choice) => Task.FromResult(false);
    // Low latency per game (RivaTuner NVIDIA Reflex frame limiter, which also turns on Reflex low-latency in games
    // without native Reflex). Only that game's profile changes; disabling restores the profile exactly as it was.
    // Mode: "fluid" = front edge sync (flat frame pacing, any GPU) | "responsive" = NVIDIA Reflex limiter.
    string? LimiterMode(string exe) => null;
    double? LimiterCap(string exe) => null; // the cap written in that game's profile
    Task<bool> EnableLimiterAsync(string exe, double fpsCap, string mode) => Task.FromResult(false);
    Task<bool> DisableLowLatencyAsync(string exe) => Task.FromResult(false);
    // Running state and opening (RivaTuner asks Windows for administrator itself); null = unknown.
    bool? Running() => null;
    Task<bool> StartAsync() => Task.FromResult(false);
    double? GlobalCap() => null;           // the limit of RivaTuner's Global profile (every game without its own), or null
    string? GameApi(string exe) => null;   // "Direct3D 12", "Vulkan"... only while the game runs with RivaTuner
}
public interface IToolDetector { ToolState Afterburner(); ToolState ScsKiller(); }

public sealed class IntegrationsViewModel(IRtssIntegration rtss, IToolDetector tools, ITextCatalog text, Action<Exception> log, Func<bool>? openOverlayPreview = null) : ObservableObject
{
    public IRtssIntegration Rtss => rtss; // shared with the game panel (low latency per game)
    public ITextCatalog Text { get; } = text;
    public string RtssStatus { get; private set; } = "";
    public string AfterburnerStatus { get; private set; } = "";
    public string ScsStatus { get; private set; } = "";
    public string Message { get; private set; } = "";
    public bool RtssInstalled { get; private set; }
    public bool CanRestoreRtss { get; private set; }
    public bool CanRestoreLayout { get; private set; }
    public string LayoutStatus { get; private set; } = "";
    public bool LayoutOn { get; private set; } // a Lotus layout is the one RivaTuner shows
    public string? ActiveVariant { get; private set; } // "top" or "neon" when a Lotus layout is active, else null
    public string? ExportedPath { get; private set; }
    public bool Busy { get; private set; }
    public string OverlayHotkey { get; private set; } = OverlayHotkeys.None; // an OverlayHotkeys choice, or Custom
    public string? OverlayHotkeyText { get; private set; }  // RivaTuner's key, as text ("Ctrl + F10"), or null
    public string? AfterburnerHotkeyText { get; private set; } // MSI Afterburner's own key, or null

    public void Refresh()
    {
        try
        {
            var r = rtss.State(); RtssInstalled = r.Installed;
            RtssStatus = !r.Installed ? Text["IntNotInstalled"]
                : rtss.OverlayConfigured() switch { true => Text.Format("IntRtssLotus", r.Version ?? "?"), false => Text.Format("IntRtssDefault", r.Version ?? "?"), _ => Text.Format("IntRtssUnreadable", r.Version ?? "?") };
            if (r.Installed)
            {
                if (rtss.Running() is not null || rtss.GlobalCap() is not null) RtssStatus = RtssStatus.TrimEnd('.');
                // Read only: open or closed now, and the limit RivaTuner gives every game without its own profile.
                if (rtss.Running() is { } open) RtssStatus += " · " + Text[open ? "IntRtssOpen" : "IntRtssClosed"];
                if (rtss.GlobalCap() is { } cap) RtssStatus += " · " + Text.Format("IntRtssGlobalCap", cap.ToString("0.##", System.Globalization.CultureInfo.GetCultureInfo(Text.Language)));
            }
            CanRestoreRtss = r.Installed && rtss.HasBackup();
            CanRestoreLayout = r.Installed && rtss.HasLayoutBackup();
            var active = r.Installed && rtss.LayoutActive();
            LayoutOn = active || (r.Installed && rtss.ActiveLayoutName() is { } name && name.StartsWith("Lotus", StringComparison.OrdinalIgnoreCase)); // incl. the player's own Lotus layouts
            ActiveVariant = !active ? null : rtss.ActiveLayoutName() switch { "Lotus-Premium-equilibrio" => "premium-top", "Lotus-Premium-neon" => "premium-neon", "Lotus-Premium-pulse" => "premium-pulse", "Lotus-Neon" => "neon", "Lotus-Lateral" => "lateral", "Lotus-Pulse" => "pulse", "Lotus-Window" => "window", _ => "top" };
            LayoutStatus = !r.Installed ? "" : active ? Text[rtss.ActiveLayoutName() == "Lotus-Neon" ? "IntLayoutActiveNeon" : "IntLayoutActive"] : rtss.ActiveLayoutName() is { } other ? Text.Format("IntLayoutOther", other) : Text["IntLayoutInactive"];
            var key = r.Installed ? rtss.OverlayHotkey() : 0u;
            OverlayHotkey = OverlayHotkeys.ChoiceOf(key); OverlayHotkeyText = OverlayHotkeys.Describe(key);
            AfterburnerHotkeyText = rtss.AfterburnerOverlayHotkey() is { } abKey ? OverlayHotkeys.Describe(abKey) : null;
            var ab = tools.Afterburner(); AfterburnerStatus = ab.Installed ? Text.Format("IntAfterburnerOn", ab.Version ?? "?") : Text["IntNotInstalled"];
            var scs = tools.ScsKiller(); ScsStatus = scs.Installed ? Text.Format("IntScsOn", scs.Version ?? "?") : Text["IntScsOff"];
        }
        catch (Exception ex) { log(ex); }
        foreach (var p in new[] { nameof(RtssStatus), nameof(AfterburnerStatus), nameof(ScsStatus), nameof(RtssInstalled), nameof(CanRestoreRtss), nameof(CanRestoreLayout), nameof(LayoutStatus), nameof(ActiveVariant), nameof(OverlayHotkey), nameof(OverlayHotkeyText), nameof(AfterburnerHotkeyText) }) OnPropertyChanged(p);
    }

    public Task ApplyOverlayAsync() => Run(async () => Message = Text[await rtss.ApplyLotusOverlayAsync() ? "IntOverlayApplied" : "IntOverlayFailed"]);
    public Task RestoreOverlayAsync() => Run(async () => Message = Text[await rtss.RestoreAsync() ? "IntOverlayRestored" : "IntOverlayFailed"]);
    // Opens the 3D preview window (separate process) so RivaTuner draws the overlay on it, like a benchmark.
    public Func<bool>? OpenPreview { get; set; }
    public bool CanPreview => OpenPreview is not null || openOverlayPreview is not null;
    public void PreviewOverlay()
    {
        try { Message = Text[(OpenPreview ?? openOverlayPreview)?.Invoke() == true ? "IntPreviewOpened" : "IntPreviewFailed"]; }
        catch (Exception ex) { log(ex); Message = Text["IntPreviewFailed"]; }
        OnPropertyChanged(nameof(Message));
    }
    public Task ActivateLayoutAsync(string variant = "top") => Run(async () => Message = Text[await rtss.ActivateLayoutAsync(variant) ? "IntLayoutApplied" : "IntOverlayFailed"]);
    // Choosing a style: outside a game it turns on and RivaTuner reopens (when open) so it shows at once; with a game
    // running it waits and is applied when the game closes (a running game is never disturbed).
    public Func<Task<bool>>? GameRunning { get; set; }
    public string? PendingVariant { get; private set; }
    // The display's extra video plane (MPO), set by the app: without it the Lotus overlay window costs about one frame.
    public Lotus.Core.Benchmark.MpoStatus DisplayMpo { get; set { field = value; OnPropertyChanged(); } }
    // "Janela Lotus" settings (profiles live in the preferences; the app wires these).
    public Func<Lotus.Core.Benchmark.OverlayWindowSettings>? WindowSettings { get; set; }
    public Action<Func<Lotus.Core.Benchmark.OverlayWindowSettings, Lotus.Core.Benchmark.OverlayWindowSettings>>? ChangeWindowSettings { get; set; }
    public Func<int>? WindowProfile { get; set; }
    public Action<int>? UseWindowProfile { get; set; }
    public async Task UseStyleAsync(string variant)
    {
        await Run(async () =>
        {
            if (GameRunning is not null && await GameRunning())
            {
                PendingVariant = variant; Message = Text["OsPendingGame"]; OnPropertyChanged(nameof(PendingVariant));
                return;
            }
            PendingVariant = null; OnPropertyChanged(nameof(PendingVariant));
            // One click leaves everything ready: layout, OverlayEditor plugin, OSD on, and RivaTuner (re)opened, all in the
            // same Windows permission step. StartAsync is only a fallback when RivaTuner did not come up from that step.
            var wasOpen = rtss.Running() == true;
            if(!await rtss.ActivateLayoutAsync(variant,true)){Message=Text[rtss.LastFailure switch{"uac"=>"OsFailedUac","plugin"=>"OsFailedPlugin","presentmon"=>"OsFailedPresentMon",_=>"OsFailed"}];return;}
            if(rtss.Running()!=true&&!await rtss.StartAsync()){Message=Text["OsPreparedRtssClosed"];return;}
            Message=Text[wasOpen?"OsAppliedReopened":"OsAppliedOpened"];
        });
    }
    // The key that shows and hides the overlay, kept by RivaTuner itself (it works with or without Lotus open). RivaTuner
    // reads it when it starts, so an open RivaTuner is reopened in the same approved step; never under a running game.
    // A key MSI Afterburner already uses is refused: both would flip the overlay at once and it would stay as it was.
    public async Task SetOverlayHotkeyAsync(string choice)
    {
        if (!OverlayHotkeys.Choices.Contains(choice) || choice == OverlayHotkey) return;
        if (GameRunning is not null && await GameRunning()) { Message = Text["OsHotkeyCloseGame"]; OnPropertyChanged(nameof(Message)); return; }
        if (OverlayHotkeys.Code(choice) is { } code && rtss.AfterburnerOverlayHotkey() == code)
        { Message = Text.Format("OsHotkeyAfterburnerSame", OverlayHotkeys.Describe(code) ?? ""); OnPropertyChanged(nameof(Message)); return; }
        await Run(async () => Message = await rtss.SetOverlayHotkeyAsync(choice)
            ? choice == OverlayHotkeys.None ? Text["OsHotkeyRemoved"] : Text.Format("OsHotkeySaved", OverlayHotkeys.Describe(OverlayHotkeys.Code(choice)!.Value) ?? "")
            : Text[rtss.LastFailure == "uac" ? "OsFailedUac" : "OsHotkeyFailed"]);
    }
    public async Task OnGameClosedAsync() { if (PendingVariant is { } v) await UseStyleAsync(v); }
    public async Task RestoreLayoutAsync()
    {
        if(GameRunning is not null&&await GameRunning()){Message=Text["OsRestoreCloseGame"];OnPropertyChanged(nameof(Message));return;}
        await Run(async()=>Message=Text[await rtss.RestoreLayoutAsync()?"IntLayoutRestored":rtss.LastFailure=="uac"?"OsFailedUac":"IntOverlayFailed"]);
    }
    // null when the file could not be written (locked, disk full); the message explains it.
    public string? ExportLayout()
    {
        try { ExportedPath = rtss.ExportLayout(ActiveVariant is { } v && v != "window" ? v : "premium-top"); Message = Text.Format("IntLayoutExported", ExportedPath); }
        catch (Exception ex) { log(ex); ExportedPath = null; Message = Text["IntOverlayFailed"]; }
        OnPropertyChanged(nameof(Message));
        return ExportedPath;
    }

    private async Task Run(Func<Task> work)
    {
        if (Busy) return;
        Busy = true; OnPropertyChanged(nameof(Busy));
        try { await work(); } catch (Exception ex) { log(ex); Message = Text["IntOverlayFailed"]; }
        finally { Busy = false; OnPropertyChanged(nameof(Busy)); OnPropertyChanged(nameof(Message)); Refresh(); }
    }
    public void RefreshLanguage() => Refresh();
}
