using CommunityToolkit.Mvvm.ComponentModel;

namespace Lotus.Core;

public sealed record InterfacePreferences
{
    public int SchemaVersion { get; init; } = 1;
    public string Language { get; init; } = "pt-BR";
    public string Theme { get; init; } = "Midnight";
    public bool SidebarExpanded { get; init; } = true;
    public bool ReduceMotion { get; init; }
    // Animated backgrounds normally stop when Windows "Animation effects" is off; the player can let Lotus animate anyway.
    public bool AnimateDespiteWindows { get; init; }
    public bool StartWithWindows { get; init; }   // opens minimized to the tray at sign-in
    public bool CloseToTray { get; init; } = true; // closing the window keeps Lotus in the background (hotkey keeps working)
    public bool UiSounds { get; init; } = true;    // soft interface sounds
    public bool PlayIntro { get; init; } = true;   // opening intro: full on first run and after updates, short otherwise
    public string? IntroSeenVersion { get; init; } // the Lotus version whose full intro was already shown
    public string? WelcomeSeenVersion { get; init; } // the Lotus version whose welcome tour / Novidades page was already shown
    public int UiSoundVolume { get; init; } = 60; // 0–100    // First-run guided setup on Home (analyse, ask, apply what was accepted). Shown once; Settings can run it again.
    public bool GuidedDone { get; init; }
    public DateTimeOffset? GuidedAt { get; init; }
    public int GuidedChanges { get; init; }
    // Player profile (first-run welcome): from Steam or the player's own name and picture, PC goal and accent color.
    public bool Onboarded { get; init; }
    public string ProfileSource { get; init; } = "none"; // steam | custom | none
    public string DisplayName { get; init; } = "";
    public string? AvatarPath { get; init; }
    public string Goal { get; init; } = "balanced"; // fps | competitive | balanced
    public string DiaryView { get; init; } = "grid"; // diary layout: grid | list | table
    public bool DiaryHeaderCompact { get; init; } = true; // diary profile header: compact band or the full layout
    public bool AutoSessions { get; init; } = true; // record play sessions (time, dates) in the diary while a library game is open
    public bool MinimizeForGames { get; init; } = true; // a game opened: Lotus minimizes; it closed: Lotus comes back
    public bool QuickResume { get; init; } = true; // big screen: "Pausa rápida" (freeze the game and continue where you left off)
    // The highest PC latency (ms, Reflex) the player accepts; 0 = no ceiling. Lotus never suggests a limiter or preset above it.
    public int LatencyCeilingMs { get; init; }
    // Neon overlay: the "LAT" line with RivaTuner's Reflex latency (off = the layout exactly as shipped).
    public bool OverlayLatency { get; init; }
    public bool GamePriority { get; init; } // while a game is open: game above normal, known launchers/browsers below normal (restored after)
    // Perfil Jogo (game sessions only): tweaks applied while a game is open and undone when it closes (see GameBoost).
    // On when the player applies the Game profile, off with the Daily one. Each step can be turned off.
    public bool GameBoost { get; init; }
    public bool BoostPower { get; init; } = true;          // High performance plan during the game
    public bool BoostNotifications { get; init; }          // off by default: on Windows 11 22H2 ToastEnabled only applies after signing out (tested 13/11/2026)
    public bool BoostRecording { get; init; } = true;      // Xbox background recording off during the game
    // "Liberar memória ao abrir um jogo" (José, 21/11/2026): only the programs the player listed in "Fechar antes de
    // jogar" are asked to close (never forced) and reopen after; idle programs give memory back; Wallpaper Engine pauses.
    public bool BoostMemory { get; init; } = true;
    public bool BoostCloseHeavy { get; init; } = true; // José 06/12: on by default; with "Liberar memória": also close heavy programs not needed while playing (reopened after)
    public bool BoostCloseBrowsers { get; init; } = true; // José 06/12: browsers may be in use next to the game; off keeps them open even when heavy
    [System.Text.Json.Serialization.JsonIgnore]
    public Lotus.Core.Games.BoostOptions BoostOptions => new(BoostPower, BoostNotifications, BoostRecording, BoostMemory);
    public bool ResumePrompts { get; init; } = true; // after a game closes normally, offer to write "Onde eu parei?" (discreet in-app notice)
    public string DriveSchedule { get; init; } = "manual"; // Google Drive copy: manual (only on click), weekly or monthly
    public bool AutoUpdate { get; init; } // download and install new Lotus versions from GitHub without asking
    public bool FpsDataUpdates { get; init; } = true; // weekly check for a newer FPS reference table in the official repository
    public string GameListChart { get; init; } = "trending"; // the Game list opens on the last list used
    // "Ajuste da placa" without administrator: the tune the player kept, applied by Lotus (Afterburner's control memory)
    // while a game is open and undone when it closes. On by default, but it acts only after the player kept a tune.
    public bool GpuTuneOnGames { get; init; } = true;
    public Lotus.Core.Telemetry.GpuSetting? GpuTuneKept { get; init; }
    public Lotus.Core.Telemetry.GpuTuneCalibration? GpuTuneCalibration { get; init; }
    // "Janela Lotus" overlay (experimental): three profiles and the one in use (null = the ready-made ones).
    public IReadOnlyList<Lotus.Core.Benchmark.OverlayWindowSettings>? OverlayProfiles { get; init; }
    public int OverlayProfile { get; init; }
    [System.Text.Json.Serialization.JsonIgnore]
    public Lotus.Core.Benchmark.OverlayWindowSettings OverlayWindow =>
        ((OverlayProfiles is { Count: 3 } p ? p : Lotus.Core.Benchmark.OverlayWindowSettings.DefaultProfiles)[Math.Clamp(OverlayProfile, 0, 2)]).Normalized();
    public bool ShowScsKiller { get; init; } = true; // SCSKiller (shader pre-compiler) in the game optimizations; off hides it for players who do not use it
    public bool DriverNotices { get; init; } = true; // a quiet weekly check for a newer graphics driver (Lotus never installs it)
    public DateTimeOffset? DriverCheckedAt { get; init; }
    public string? DriverNoticeKey { get; init; } // the last driver notice shown ("nvidia:581.57"), so each one is told once
    public bool PreparePlay { get; init; } = true; // quick read-only checks behind every Jogar button (a question only for real problems)
    public bool MeasurePortsSessions { get; init; } // measure FPS of games opened by Lotus Ports (PresentMon as administrator: Windows asks each time)
    public string? AdaptiveSync { get; init; } // FreeSync/G-Sync on: "on" | "off" | null (not asked yet; asked before the first game analysis)
    public string Accent { get; init; } = "rose"; // rose | violet | blue | green (design) and the older crimson | gold | dark
    public string? CustomTheme { get; init; }                 // the active custom theme (its share code), used when Theme is "Custom"
    // Themes the player saved (share codes, newest first), kept as one text with a code per line so preferences keep
    // comparing by value (a list would only equal itself).
    public string SavedThemes { get; init; } = "";
    [System.Text.Json.Serialization.JsonIgnore]
    public IReadOnlyList<string> MyThemes => SplitThemes(SavedThemes);
    public static string JoinThemes(IEnumerable<string> codes) => string.Join('\n', codes);
    private static string[] SplitThemes(string? text) => (text ?? "").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    public const int MyThemesLimit = 24;
    public Lotus.Core.Themes.ThemeSpec? ActiveCustom() => Theme == "Custom" && Lotus.Core.Themes.ThemeEngine.TryFromCode(CustomTheme, out var s) ? s : null;
    public static readonly string[] Goals = ["fps", "competitive", "balanced"];
    public static readonly string[] Accents = ["rose", "violet", "blue", "green", "crimson", "gold", "dark"];
    // Midnight = dark (stored name kept for older files), Light, System (follows Windows), Graphite = dark on neutral surfaces.
    public static readonly string[] Themes = ["Midnight", "Light", "System", "Graphite"];
    public InterfacePreferences Normalize() => this with
    {
        SchemaVersion = 1,
        Language = Language == "en-US" ? "en-US" : "pt-BR",
        Theme = Themes.Contains(Theme) || (Theme == "Custom" && Lotus.Core.Themes.ThemeEngine.TryFromCode(CustomTheme, out _)) ? Theme : "Midnight",
        SavedThemes = JoinThemes(SplitThemes(SavedThemes).Where(c => Lotus.Core.Themes.ThemeEngine.TryFromCode(c, out _)).Distinct().Take(MyThemesLimit)),
        ProfileSource = ProfileSource is "steam" or "custom" ? ProfileSource : "none",
        DisplayName = (DisplayName ?? "").Trim() is var n && n.Length > 32 ? n[..32] : (DisplayName ?? "").Trim(),
        Goal = Goals.Contains(Goal) ? Goal : "balanced",
        AdaptiveSync = AdaptiveSync is "on" or "off" ? AdaptiveSync : null,
        DiaryView = DiaryView is "grid" or "list" or "table" ? DiaryView : "grid",
        Accent = Accents.Contains(Accent) ? Accent : "rose",
        UiSoundVolume = Math.Clamp(UiSoundVolume, 0, 100),
        LatencyCeilingMs = LatencyCeilingMs is >= 20 and <= 200 ? LatencyCeilingMs : 0
    };
}

public sealed record PreferencesLoadResult(InterfacePreferences Value, string Status);
public interface IPreferencesStore
{
    PreferencesLoadResult Load();
    bool TrySave(InterfacePreferences preferences);
}

public sealed class PreferencesService : ObservableObject
{
    private readonly IPreferencesStore store;
    private InterfacePreferences current;
    private string? errorKey;
    public InterfacePreferences Current => current;
    public string LoadStatus { get; }
    public string? ErrorKey { get => errorKey; private set => SetProperty(ref errorKey, value); }
    public PreferencesService(IPreferencesStore store)
    {
        this.store = store;
        var loaded = store.Load();
        current = loaded.Value.Normalize();
        LoadStatus = loaded.Status;
    }
    public bool Update(InterfacePreferences value)
    {
        value = value.Normalize();
        if (value == current) { ErrorKey = null; return true; }
        if (!store.TrySave(value)) { ErrorKey = "SaveFailed"; return false; }
        current = value;
        ErrorKey = null;
        OnPropertyChanged(nameof(Current));
        return true;
    }
}

public sealed class PreferencesViewModel : ObservableObject
{
    private readonly PreferencesService service;
    private readonly ITextCatalog text;
    private bool synchronizing;
    private int languageIndex;
    private int themeIndex;
    private bool reduceMotion;
    private string message = "";
    public IReadOnlyList<string> LanguageOptions { get; } = new[] { "Português (Brasil)", "English (United States)" };
    public IReadOnlyList<string> ThemeOptions => [.. InterfacePreferences.Themes.Select(t => text[t])];
    public int LanguageIndex { get => languageIndex; set { if (value is >= 0 and <= 1 && SetProperty(ref languageIndex, value) && !synchronizing) Save(); } }
    public int ThemeIndex { get => themeIndex; set { if (value >= 0 && value < InterfacePreferences.Themes.Length && SetProperty(ref themeIndex, value) && !synchronizing) Save(); } }
    // Accent color (Settings › Appearance and the welcome): applied live, kept when switching light/dark.
    public string Accent { get => service.Current.Accent; set { if (value is not null && value != service.Current.Accent) { if (!service.Update(service.Current with { Accent = value })) Message = text["SaveFailed"]; OnPropertyChanged(); } } }
    public bool ReduceMotion { get => reduceMotion; set { if (SetProperty(ref reduceMotion, value) && !synchronizing) Save(); } }
    public bool StartWithWindows { get => service.Current.StartWithWindows; set { if (value != service.Current.StartWithWindows) { service.Update(service.Current with { StartWithWindows = value }); OnPropertyChanged(); } } }
    public bool CloseToTray { get => service.Current.CloseToTray; set { if (value != service.Current.CloseToTray) { service.Update(service.Current with { CloseToTray = value }); OnPropertyChanged(); } } }
    public bool UiSounds { get => service.Current.UiSounds; set { if (value != service.Current.UiSounds) { service.Update(service.Current with { UiSounds = value }); OnPropertyChanged(); } } }
    public bool AnimateDespiteWindows { get => service.Current.AnimateDespiteWindows; set { if (value != service.Current.AnimateDespiteWindows) { if (!service.Update(service.Current with { AnimateDespiteWindows = value })) Message = text["SaveFailed"]; OnPropertyChanged(); } } }
    public bool PlayIntro { get => service.Current.PlayIntro; set { if (value != service.Current.PlayIntro) { service.Update(service.Current with { PlayIntro = value }); OnPropertyChanged(); } } }
    public bool AutoSessions { get => service.Current.AutoSessions; set { if (value != service.Current.AutoSessions) { service.Update(service.Current with { AutoSessions = value }); OnPropertyChanged(); } } }
    public bool MinimizeForGames { get => service.Current.MinimizeForGames; set { if (value != service.Current.MinimizeForGames) { service.Update(service.Current with { MinimizeForGames = value }); OnPropertyChanged(); } } }
    public bool OverlayLatency { get => service.Current.OverlayLatency; set { if (value != service.Current.OverlayLatency) { service.Update(service.Current with { OverlayLatency = value }); OnPropertyChanged(); } } }
    public int LatencyCeilingMs { get => service.Current.LatencyCeilingMs; set { var v = value is >= 20 and <= 200 ? value : 0; if (v != service.Current.LatencyCeilingMs) { service.Update(service.Current with { LatencyCeilingMs = v }); OnPropertyChanged(); } } }
    public bool GamePriority { get => service.Current.GamePriority; set { if (value != service.Current.GamePriority) { service.Update(service.Current with { GamePriority = value }); OnPropertyChanged(); } } }
    public bool GameBoost { get => service.Current.GameBoost; set { if (value != service.Current.GameBoost) { service.Update(service.Current with { GameBoost = value }); OnPropertyChanged(); } } }
    public bool BoostPower { get => service.Current.BoostPower; set { if (value != service.Current.BoostPower) { service.Update(service.Current with { BoostPower = value }); OnPropertyChanged(); } } }
    public bool BoostNotifications { get => service.Current.BoostNotifications; set { if (value != service.Current.BoostNotifications) { service.Update(service.Current with { BoostNotifications = value }); OnPropertyChanged(); } } }
    public bool BoostRecording { get => service.Current.BoostRecording; set { if (value != service.Current.BoostRecording) { service.Update(service.Current with { BoostRecording = value }); OnPropertyChanged(); } } }
    public bool BoostCloseHeavy { get => service.Current.BoostCloseHeavy; set { if (value != service.Current.BoostCloseHeavy) { service.Update(service.Current with { BoostCloseHeavy = value }); OnPropertyChanged(); } } }
    public bool BoostCloseBrowsers { get => service.Current.BoostCloseBrowsers; set { if (value != service.Current.BoostCloseBrowsers) { service.Update(service.Current with { BoostCloseBrowsers = value }); OnPropertyChanged(); } } }
    public bool BoostMemory { get => service.Current.BoostMemory; set { if (value != service.Current.BoostMemory) { service.Update(service.Current with { BoostMemory = value }); OnPropertyChanged(); } } }
    public bool ShowScsKiller { get => service.Current.ShowScsKiller; set { if (value != service.Current.ShowScsKiller) { service.Update(service.Current with { ShowScsKiller = value }); OnPropertyChanged(); } } }
    public bool DriverNotices { get => service.Current.DriverNotices; set { if (value != service.Current.DriverNotices) { service.Update(service.Current with { DriverNotices = value }); OnPropertyChanged(); } } }
    public bool FpsDataUpdates { get => service.Current.FpsDataUpdates; set { if (value != service.Current.FpsDataUpdates) { service.Update(service.Current with { FpsDataUpdates = value }); OnPropertyChanged(); } } }
    public bool ResumePrompts { get => service.Current.ResumePrompts; set { if (value != service.Current.ResumePrompts) { service.Update(service.Current with { ResumePrompts = value }); OnPropertyChanged(); } } }
    public bool PreparePlay { get => service.Current.PreparePlay; set { if (value != service.Current.PreparePlay) { service.Update(service.Current with { PreparePlay = value }); OnPropertyChanged(); } } }
    public bool MeasurePortsSessions { get => service.Current.MeasurePortsSessions; set { if (value != service.Current.MeasurePortsSessions) { service.Update(service.Current with { MeasurePortsSessions = value }); OnPropertyChanged(); } } }
    public double UiSoundVolume { get => service.Current.UiSoundVolume; set { var v = (int)Math.Round(value); if (v != service.Current.UiSoundVolume) { service.Update(service.Current with { UiSoundVolume = v }); OnPropertyChanged(); } } }
    public string Message { get => message; private set => SetProperty(ref message, value); }

    // ---- Custom themes (Theme Studio, gallery, shared codes) ----
    public bool IsCustom => service.Current.Theme == "Custom";
    public string? CustomCode => IsCustom ? service.Current.CustomTheme : null;
    public Themes.ThemeSpec? ActiveCustom => CustomCode is { } c && Themes.ThemeEngine.TryFromCode(c, out var s) ? s : null;
    public IReadOnlyList<string> MyThemes => service.Current.MyThemes;
    // Uses a custom theme now (gallery, studio, pasted code). The built-in mode cards show nothing selected meanwhile.
    public bool UseTheme(Themes.ThemeSpec spec)
    {
        var code = Themes.ThemeEngine.ToCode(spec);
        if (!service.Update(service.Current with { Theme = "Custom", CustomTheme = code })) { Message = text["SaveFailed"]; return false; }
        themeIndex = -1;
        foreach (var n in new[] { nameof(ThemeIndex), nameof(IsCustom), nameof(CustomCode), nameof(ActiveCustom) }) OnPropertyChanged(n);
        return true;
    }
    // Saves to "Meus temas" (a theme with the same name is replaced) and puts it first.
    public bool SaveMyTheme(Themes.ThemeSpec spec)
    {
        var clean = Themes.ThemeEngine.Normalize(spec);
        var code = Themes.ThemeEngine.ToCode(clean);
        var others = service.Current.MyThemes.Where(c => !(Themes.ThemeEngine.TryFromCode(c, out var s) && string.Equals(s.Name, clean.Name, StringComparison.CurrentCultureIgnoreCase)));
        if (!service.Update(service.Current with { SavedThemes = InterfacePreferences.JoinThemes([code, .. others.Take(InterfacePreferences.MyThemesLimit - 1)]) })) { Message = text["SaveFailed"]; return false; }
        OnPropertyChanged(nameof(MyThemes));
        return true;
    }
    // A pasted theme never replaces one of the player's: same name with other colors gets "(2)", "(3)"…
    public Themes.ThemeSpec FreeName(Themes.ThemeSpec spec)
    {
        var code = Themes.ThemeEngine.ToCode(Themes.ThemeEngine.Normalize(spec));
        var names = service.Current.MyThemes.Select(c => Themes.ThemeEngine.TryFromCode(c, out var s) ? (s.Name, Code: c) : (Name: "", Code: c)).ToList();
        if (names.Any(n => n.Code == code) || !names.Any(n => string.Equals(n.Name, spec.Name, StringComparison.CurrentCultureIgnoreCase))) return spec;
        for (var i = 2; ; i++)
        {
            var suffix = $" ({i})";
            var name = (spec.Name.Length + suffix.Length > Themes.ThemeSpec.NameLimit ? spec.Name[..(Themes.ThemeSpec.NameLimit - suffix.Length)] : spec.Name) + suffix;
            if (!names.Any(n => string.Equals(n.Name, name, StringComparison.CurrentCultureIgnoreCase))) return spec with { Name = name };
        }
    }
    public void DeleteMyTheme(string code)
    {
        if (service.Update(service.Current with { SavedThemes = InterfacePreferences.JoinThemes(service.Current.MyThemes.Where(c => c != code)) })) OnPropertyChanged(nameof(MyThemes));
    }
    public ITextCatalog Text => text;
    public string PlayerName => service.Current.DisplayName;
    public PreferencesViewModel(PreferencesService service, ITextCatalog text)
    {
        this.service = service;
        this.text = text;
        languageIndex = service.Current.Language == "en-US" ? 1 : 0;
        themeIndex = Array.IndexOf(InterfacePreferences.Themes, service.Current.Theme); // -1 while a custom theme is in use
        reduceMotion = service.Current.ReduceMotion;
    }
    private void Save()
    {
        var updated = service.Current with
        {
            Language = LanguageIndex == 1 ? "en-US" : "pt-BR",
            Theme = ThemeIndex >= 0 ? InterfacePreferences.Themes[ThemeIndex] : service.Current.Theme,
            ReduceMotion = ReduceMotion
        };
        if (!service.Update(updated))
        {
            synchronizing = true;
            LanguageIndex = service.Current.Language == "en-US" ? 1 : 0;
            themeIndex = Array.IndexOf(InterfacePreferences.Themes, service.Current.Theme); OnPropertyChanged(nameof(ThemeIndex));
            ReduceMotion = service.Current.ReduceMotion;
            synchronizing = false;
            Message = text["SaveFailed"];
            return;
        }
        Message = text["Saved"];
        OnPropertyChanged(nameof(ThemeOptions));
        OnPropertyChanged(nameof(ThemeIndex)); OnPropertyChanged(nameof(IsCustom)); OnPropertyChanged(nameof(ActiveCustom));
    }
}
