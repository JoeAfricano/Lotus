using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Lotus.Core.Games;

// Each card carries its own labels and commands, so item templates never depend on the parent DataContext.
public sealed record GameCard(GameEntry Game, string Name, string Store, string Initials, string? CoverPath,
    string PlayLabel, string RemoveLabel, System.Windows.Input.ICommand Launch, System.Windows.Input.ICommand Remove, string OptimizeLabel = "", string MeasureLabel = "",
    string? ShaderLabel = null, bool CanPrecompile = false, string PrecompileLabel = "", string? ShaderId = null, string OpenShaderLabel = "", string PrepareLabel = "", string WhyLabel = "", string OptimizeMenuLabel = "", string DetailsLabel = "")
{
    // "42 h jogadas" for a game (set by the window, which reads the diary and Steam); null when nobody measured it.
    public static Func<GameEntry, string?>? HoursOf { get; set; }
    public string? Hours => HoursOf?.Invoke(Game);
    public string Under => Hours ?? Store;
    public string HoursLine => Hours is { } h ? "  ·  " + h : "";
    public override string ToString() => Name; // what screen readers announce for a card in the game grid
}
public sealed record StoreFilter(string Id, string Label);
// Result of "Otimizar configurações": hardware, the recommendation as readable lines, and whether Lotus can apply it.
public sealed record GameSettingsAnalysis(SettingsRecommendation Recommendation, IReadOnlyList<string> Lines, string Hardware, GameSettingsSupport? Support, bool HasOriginal, int? PendingStep = null);
public sealed record MeasureResult(string Summary, TuningDecision Decision, string DecisionText, bool CanApplyStep);

// "Meus Jogos": scans launchers in the background, filters by text and store, launches on request.
// "Remove from list" only hides a game (launcher or manual); a later scan can bring it back. Nothing is uninstalled.
public sealed partial class GamesViewModel : ObservableObject
{
    private readonly IGameLibrary library;
    private readonly IManualGameStore manualStore;
    private readonly IGameLauncher launcher;
    private readonly Action<Exception> log;
    private readonly ISystemProfileSource? profileSource;
    private readonly IReadOnlyList<IGameSettingsRecipe> recipes;
    private readonly IGameSettingsStore? settingsStore;
    private readonly IGameProcessCheck? processCheck;
    private readonly Benchmark.IFrameCaptureProvider? capture;
    private readonly IGpuLoadSampler? gpuSampler;
    private readonly IShaderPrecompiler? shaders;
    private IReadOnlyList<ShaderStatus> shaderStatuses = [];
    private readonly Dictionary<string, int> pendingSteps = new(StringComparer.OrdinalIgnoreCase);
    private List<GameEntry> all = [];
    private List<GameEntry> manual = [];
    private List<GameEntry> raw = [];                       // as found on this PC, before the player's own names and covers
    private Dictionary<string, GameCustom> custom = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> hidden = new(StringComparer.OrdinalIgnoreCase);
    private string search = "", store = "", status = "";
    private bool busy, loaded;
    public ITextCatalog Text { get; }
    public ObservableCollection<GameCard> Games { get; } = [];
    public ObservableCollection<StoreFilter> Stores { get; } = [];
    public string Status => status;
    public bool IsBusy => busy;
    public bool IsEmpty => !busy && loaded && Games.Count == 0;
    public string EmptyMessage => !Visible.Any() ? Text["GamesNoneFound"] : Text["GamesNoMatch"];
    public string Summary => Text.Format("GamesSummary", Visible.Count(), Visible.Select(g => g.Store).Distinct().Count());
    private IEnumerable<GameEntry> Visible => all.Where(g => !hidden.Contains(g.Key));
    // Games still installed (or still valid manual entries) that the user removed from the list.
    public IReadOnlyList<GameEntry> Removed => all.Where(g => hidden.Contains(g.Key)).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    public string Search { get => search; set { if (SetProperty(ref search, value ?? "")) ApplyFilter(); } }
    public StoreFilter? SelectedStore
    {
        get => Stores.FirstOrDefault(s => s.Id == store);
        set { var id = value?.Id ?? ""; if (store != id) { store = id; OnPropertyChanged(); ApplyFilter(); } }
    }
    public IRelayCommand<GameCard> LaunchCommand { get; }
    public IRelayCommand<GameCard> RemoveCommand { get; }

    public GamesViewModel(IGameLibrary library, IManualGameStore manualStore, IGameLauncher launcher, ITextCatalog text, Action<Exception> log,
        ISystemProfileSource? profileSource = null, IReadOnlyList<IGameSettingsRecipe>? recipes = null, IGameSettingsStore? settingsStore = null, IGameProcessCheck? processCheck = null,
        Benchmark.IFrameCaptureProvider? capture = null, IGpuLoadSampler? gpuSampler = null, IShaderPrecompiler? shaders = null)
    {
        this.library = library; this.manualStore = manualStore; this.launcher = launcher; Text = text; this.log = log;
        this.profileSource = profileSource; this.recipes = recipes ?? []; this.settingsStore = settingsStore; this.processCheck = processCheck; this.capture = capture; this.gpuSampler = gpuSampler; this.shaders = shaders;
        LaunchCommand = new RelayCommand<GameCard>(Launch, c => c is null || c.Game.CanLaunch); // null: the parameter binding has not arrived yet
        RemoveCommand = new RelayCommand<GameCard>(Remove);
    }

    public Task EnsureLoadedAsync() => loaded || busy ? Task.CompletedTask : RefreshAsync();

    public async Task RefreshAsync()
    {
        if (busy) return;
        busy = true; Notify();
        try
        {
            var (loadedManual, result) = await Task.Run(() => { var m = KeepFingerprints(manualStore.Load().ToList()); return (m, library.Scan(m)); });
            // Fields change on the UI thread only; hidden is read after the scan so a removal made meanwhile is kept.
            manual = loadedManual;
            hidden = new(manualStore.LoadHidden(), StringComparer.OrdinalIgnoreCase);
            // Optional SCSKiller status; a failure here never blocks the library.
            try { shaderStatuses = shaders is { IsAvailable: true } ? await shaders.StatusAsync(CancellationToken.None) : []; }
            catch (Exception ex) { log(ex); shaderStatuses = []; }
            try { custom = new(await Task.Run(manualStore.LoadCustom), StringComparer.OrdinalIgnoreCase); } catch (Exception ex) { log(ex); }
            raw = result.Games.ToList();
            all = [.. raw.Select(ApplyCustom)];
            foreach (var e in result.Errors) log(new InvalidOperationException("Game scan: " + e));
            status = "";
        }
        catch (Exception ex) { log(ex); status = Text["GamesScanFailed"]; }
        finally { busy = false; loaded = true; BuildStores(); ApplyFilter(); Notify(); }
    }

    // "Escanear jogos": scans every platform again; the UI then offers to restore anything in Removed.
    public async Task<IReadOnlyList<GameEntry>> RescanAsync()
    {
        await RefreshAsync();
        // The button itself confirms the result (no extra status line).
        return Removed;
    }

    public void Restore(IEnumerable<GameEntry> games)
    {
        var count = games.Count(g => hidden.Remove(g.Key));
        if (count == 0) return;
        try { manualStore.SaveHidden(hidden.ToList()); status = Text.Format("GamesRestored", count); }
        catch (Exception ex) { log(ex); status = Text["GamesSaveFailed"]; }
        BuildStores(); ApplyFilter(); Notify();
    }

    // ---- The player's own name and cover ----
    private GameEntry ApplyCustom(GameEntry g) => custom.TryGetValue(g.Key, out var c)
        ? g with { Name = c.Name is { Length: > 0 } n ? n : g.Name, CoverPath = c.Cover is { Length: > 0 } cover && (cover.StartsWith("http", StringComparison.OrdinalIgnoreCase) || File.Exists(cover)) ? cover : g.CoverPath }
        : g;
    public string OriginalName(GameEntry g) => raw.FirstOrDefault(r => r.Key == g.Key)?.Name ?? g.Name;
    public string? OriginalCover(GameEntry g) => raw.FirstOrDefault(r => r.Key == g.Key)?.CoverPath;

    // name: null/blank = the original; coverFile: an image to use; resetCover: back to the store's art.
    public async Task<bool> CustomizeAsync(GameEntry game, string? name, string? coverFile, bool resetCover)
    {
        var current = custom.GetValueOrDefault(game.Key);
        var newName = string.IsNullOrWhiteSpace(name) || name.Trim() == OriginalName(game) ? null : name.Trim();
        string? cover = resetCover ? null : current?.Cover;
        try
        {
            if (coverFile is { Length: > 0 }) cover = coverFile.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? coverFile : await Task.Run(() => manualStore.ImportCover(game.Key, coverFile)) ?? cover;
            var next = new Dictionary<string, GameCustom>(custom, StringComparer.OrdinalIgnoreCase);
            if (newName is null && cover is null) next.Remove(game.Key); else next[game.Key] = new GameCustom(newName, cover);
            await Task.Run(() => manualStore.SaveCustom(next));
            custom = next;
        }
        catch (Exception ex) { log(ex); status = Text["GamesSaveFailed"]; Notify(); return false; }
        all = [.. raw.Select(ApplyCustom)];
        status = Text.Format("GamesEdited", ApplyCustom(game).Name);
        BuildStores(); ApplyFilter(); Notify();
        return true;
    }

    // A game added by hand: by name (from the store search or typed), with its cover and, when there is one, the .exe
    // that starts it. Without an .exe, a Steam game starts through Steam; otherwise it is there for saves and the diary.
    public async Task<GameEntry?> AddCustomAsync(string name, string? exePath, string? cover, string? steamAppId)
    {
        if (string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(exePath)) { status = Text["GamesInvalidExe"]; Notify(); return null; }
        if (exePath is { Length: > 0 } && (!exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exePath))) { status = Text["GamesInvalidExe"]; Notify(); return null; }
        if (exePath is not { Length: > 0 } && steamAppId is { Length: > 0 } && raw.FirstOrDefault(g => g.Store == GameStores.Steam && g.Id == steamAppId) is { } owned)
        { hidden.Remove(owned.Key); try { manualStore.SaveHidden(hidden.ToList()); } catch (Exception ex) { log(ex); } status = Text.Format("GamesAlreadyThere", owned.Name); BuildStores(); ApplyFilter(); Notify(); return ApplyCustom(owned); }
        var full = exePath is { Length: > 0 } ? Path.GetFullPath(exePath) : null;
        var title = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(full!) : name.Trim();
        var launch = full is null && steamAppId is { Length: > 0 } ? $"steam://run/{steamAppId}" : null;
        var (known, moved) = full is not null ? await IdentifyAsync(full) : (null, false);
        // A game that came back keeps the name, cover and options it had, unless the player typed something else.
        var typed = full is null || (!string.IsNullOrWhiteSpace(name) && name.Trim() != Path.GetFileNameWithoutExtension(full));
        var entry = known is not null
            ? known with { Name = typed || known.Name.Length == 0 ? title : known.Name }
            : new GameEntry(GameStores.Manual, steamAppId is { Length: > 0 } ? "steam-" + steamAppId : "custom-" + Guid.NewGuid().ToString("N")[..12], title, LaunchUri: launch);
        try
        {
            string? coverPath = cover ?? known?.CoverPath;
            if (cover is { Length: > 0 } && !cover.StartsWith("http", StringComparison.OrdinalIgnoreCase)) coverPath = await Task.Run(() => manualStore.ImportCover(entry.Key, cover));
            entry = entry with { CoverPath = coverPath };
            manual.RemoveAll(g => g.Id == entry.Id); manual.Add(entry); hidden.Remove(entry.Key);
            await Task.Run(() => { manualStore.Save(manual); manualStore.SaveHidden(hidden.ToList()); });
        }
        catch (Exception ex) { log(ex); status = Text["GamesSaveFailed"]; Notify(); return null; }
        await RefreshAsync();
        status = Text.Format(moved ? "GamesRecognized" : "GamesAdded", entry.Name); Notify();
        return entry;
    }

    // Removed for good when it was added by hand without an .exe (nothing else would bring it back); hidden otherwise.
    public async Task RemoveAsync(GameEntry game)
    {
        if (game.Store == GameStores.Manual && game.ExePath is null)
        {
            manual.RemoveAll(g => g.Key == game.Key);
            var cover = custom.GetValueOrDefault(game.Key)?.Cover ?? raw.FirstOrDefault(g => g.Key == game.Key)?.CoverPath;
            custom.Remove(game.Key);
            try
            {
                await Task.Run(() =>
                {
                    manualStore.Save(manual); manualStore.SaveCustom(custom);
                    manualStore.DeleteCover(cover); // only a copy inside Lotus's own Covers folder
                });
            }
            catch (Exception ex) { log(ex); }
            raw.RemoveAll(g => g.Key == game.Key); all.RemoveAll(g => g.Key == game.Key);
            status = Text.Format("GamesHidden", game.Name); BuildStores(); ApplyFilter(); Notify();
            return;
        }
        if (Games.FirstOrDefault(c => c.Game.Key == game.Key) is { } card) Remove(card);
    }

    public async Task<bool> AddManualAsync(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath) || !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(exePath))
        { status = Text["GamesInvalidExe"]; Notify(); return false; }
        var full = Path.GetFullPath(exePath);
        // Adding an existing (even removed or moved) game brings it back, with everything Lotus knows about it.
        var (entry, moved) = await IdentifyAsync(full);
        if (entry.Name.Length == 0) entry = entry with { Name = Path.GetFileNameWithoutExtension(full) };
        manual.RemoveAll(g => g.Id == entry.Id); manual.Add(entry); hidden.Remove(entry.Key);
        try { await Task.Run(() => { manualStore.Save(manual); manualStore.SaveHidden(hidden.ToList()); }); }
        catch (Exception ex) { log(ex); status = Text["GamesSaveFailed"]; Notify(); return false; }
        await RefreshAsync();
        status = Text.Format(moved ? "GamesRecognized" : "GamesAdded", entry.Name); Notify();
        return true;
    }

    private void Remove(GameCard? card)
    {
        if (card is null) return;
        hidden.Add(card.Game.Key);
        try { manualStore.SaveHidden(hidden.ToList()); status = Text.Format("GamesHidden", card.Name); }
        catch (Exception ex) { log(ex); hidden.Remove(card.Game.Key); status = Text["GamesSaveFailed"]; }
        BuildStores(); ApplyFilter(); Notify();
    }

    private void Launch(GameCard? card)
    {
        if (card is null) return;
        _ = LaunchAsync(card);
    }
    private async Task LaunchAsync(GameCard card)
    {
        await EnsureRtssAsync(card.Game); // RivaTuner first, so it hooks the game from its first frame
        if (Preparation is not null && AskBeforePlay is not null) { await PrepareAndLaunchAsync(card); return; } // same launcher, after quick checks
        LaunchNow(card);
    }

    private void LaunchNow(GameCard card)
    {
        try { launcher.Launch(card.Game); status = Text.Format("GamesLaunching", card.Name); ClearLater(status); global::Lotus.Core.Achievements.Activity.Record(global::Lotus.Core.Achievements.Activity.Launch); Launched?.Invoke(this, card.Game); }
        catch (Exception ex)
        {
            log(ex); status = Text.Format("GamesLaunchFailed", card.Name);
            LaunchFailed?.Invoke(this, Text.Format("GamesLaunchFailed", card.Name)); // shown on any screen (Home has no status line)
        }
        Notify();
    }

    private void BuildStores()
    {
        var current = store;
        Stores.Clear(); Stores.Add(new("", Text["GamesAllStores"]));
        foreach (var s in GameStores.All.Where(s => Visible.Any(g => g.Store == s))) Stores.Add(new(s, s));
        if (Stores.All(s => s.Id != current)) store = "";
        OnPropertyChanged(nameof(SelectedStore));
    }

    // Accent- and case-insensitive name search, combined with the store filter.
    private void ApplyFilter()
    {
        var term = Normalize(search);
        Games.Clear();
        foreach (var g in Visible.Where(g => (store.Length == 0 || g.Store == store) && (term.Length == 0 || Normalize(g.Name).Contains(term)))
                                 .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase))
            Games.Add(Card(g));
        // Home shortcuts: up to 7 games, regardless of the search box.
        Featured.Clear();
        foreach (var g in Visible.OrderByDescending(g => IsFavorite?.Invoke(g.Key) == true).ThenByDescending(g => g.LastPlayed ?? DateTimeOffset.MinValue).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).Take(7)) Featured.Add(Card(g));
        OnPropertyChanged(nameof(IsEmpty)); OnPropertyChanged(nameof(EmptyMessage)); OnPropertyChanged(nameof(HasFeatured));
    }
    public ObservableCollection<GameCard> Featured { get; } = [];
    // Set by the app: favorites (player journal) come first on Home, then the most recently played.
    public Func<string, bool>? IsFavorite { get; set; }
    public void RefreshFeatured() => ApplyFilter();
    // Installed games (not hidden), for the Game list "you have it" marks and the game page Play button.
    public IReadOnlyList<GameEntry> InstalledGames() => [.. all.Where(g => !hidden.Contains(g.Key))];
    public void Play(GameEntry game) => Launch(Card(game));
    public GameCard CardFor(GameEntry game) => Card(game); // big-screen mode: the same card the library uses
    public event EventHandler<string>? LaunchFailed;
    public event EventHandler<GameEntry>? Launched; // the launcher accepted the game (it may still take a while to appear)
    // "Continue playing": the most recently played game (Steam keeps the date), else the first one in the library.
    public GameEntry? LastPlayed() => InstalledGames().OrderByDescending(g => g.LastPlayed ?? DateTimeOffset.MinValue).FirstOrDefault();
    public bool HasFeatured => Featured.Count > 0;
    // The library game that is running now (used by the in-game hotkey), or null.
    public GameEntry? RunningGame() => ScanGames().Running;
    // The latest check's game left with only its crash reporter open (see GameProcessRules), or null.
    public GameEntry? CrashedGame { get; private set; }
    public GameScan ScanGames()
    {
        var scan = processCheck?.Scan([.. all.Where(g => !hidden.Contains(g.Key))]) ?? new(null, null);
        CrashedGame = scan.Crashed;
        return scan;
    }
    public RunningGame? GameProcess(GameEntry game) => processCheck?.Find(game);
    private GameCard Card(GameEntry g)
    {
        var shader = ScsKillerOutput.Match(shaderStatuses, g);
        return new(g, g.Name, g.Store, Initials(g.Name), g.CoverPath, Text["GamesPlay"], Text["GamesHide"], LaunchCommand, RemoveCommand, Text["GsMenu"], Text["GsMeasureMenu"],
                shader is null ? null : Text["ScsState" + shader.State], shader?.State is ShaderState.Ready or ShaderState.Stale, Text["ScsPrecompile"], shader?.Id, Text["ScsOpen"], Text["PlayPrepare"], Text["WhyMenu"], Text["GamesOptimizeMenu"], Text["GiDetails"]);
    }

    public static string Normalize(string value)
    {
        var d = value.Normalize(System.Text.NormalizationForm.FormD);
        return new string(d.Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray()).ToLowerInvariant().Trim();
    }
    public static string Initials(string name)
    {
        var words = name.Split([' ', ':', '-', '_'], StringSplitOptions.RemoveEmptyEntries).Where(w => char.IsLetterOrDigit(w[0])).ToArray();
        return words.Length == 0 ? "?" : string.Concat(words.Take(2).Select(w => char.ToUpperInvariant(w[0])));
    }

    // ---- Smart game settings ----
    public bool CanOptimizeSettings => profileSource is not null;

    // The game's FPS curve on this PC (Lotus Score table, Steam requirements, the player's own measurement); set by the window.
    public Func<GameEntry, SystemProfile, Task<GameFpsCurve?>>? Curve { get; set; }
    // Perfil Jogo on and "Liberar memória ao abrir um jogo" on (set by the window).
    public Func<bool>? MemoryReliefOn { get; set; }
    private async Task<SettingsRecommendation> RecommendFor(GameEntry game, SystemProfile p, GameTech? tech = null)
    {
        GameFpsCurve? curve = null;
        if (Curve is not null) try { curve = await Curve(game, p); } catch (Exception ex) when (ex is not OperationCanceledException) { log(ex); }
        return SettingsAdvisor.Recommend(p, Goal?.Invoke() ?? "balanced", AdaptiveSync?.Invoke() == "on", curve, tech, PrefsFor(game).Prefer60);
    }
    // "Cravar em 60 com gráficos melhores" (only offered when it really looks better and the game has no frame generation).
    public bool SetPrefer60(GameEntry game, bool on) => PlayPrefs is { } book && book.Set(game.Key, PrefsFor(game) with { Prefer60 = on });

    public async Task<GameSettingsAnalysis?> AnalyzeSettingsAsync(GameEntry game, GameTech? tech = null)
    {
        if (profileSource is null) return null;
        try
        {
            var p = await Task.Run(profileSource.Read);
            var r = await RecommendFor(game, p, tech);
            return await Task.Run(() =>
            {
                var (recipe, support) = Recipe(game);
                var lines = new List<string>
                {
                    Text.Format("GsLineTarget", r.TargetFps),
                    Text.Format("GsLinePreset", Text["GsTier" + r.Tier]),
                    Text.Format("GsLineTextures", Text["GsTier" + r.TextureTier]),
                    r.Upscaler == Upscaler.None ? Text.Format(SettingsAdvisor.NoUpscaleKey(r), r.TargetFps) : Text.Format("GsLineUpscale", Text["GsUpscaler" + r.Upscaler], Text["GsMode" + r.Mode]),
                    Text.Format("GsLineCap", r.FpsCap)
                };
                // Per game: what these settings should give on this PC, and where the number comes from.
                lines.Add(r.Game is { } g && r.EstimatedFps > 0 ? Text.Format("GsLineGameFps", r.EstimatedFps, Text["GsBasis" + Basis(g)]) : Text["GsLineGeneric"]);
                // Uncertain estimate: Lotus finds out by itself the next time the game is measured on this PC.
                if (r.Game is not { Basis: "measured" }) lines.Add(Text["GsLineMeasureToLearn"]);
                lines.AddRange(r.ReasonKeys.Select(k => Text[k]));
                // 16 GB or less (José, 21/11/2026): how Lotus frees memory for the game, and whether that switch is on.
                if (SettingsAdvisor.LowRam(p))
                    lines.Add(Text.Format("GsLineRamRelief", Text[MemoryReliefOn?.Invoke() == true ? "GsRamReliefOn" : "GsRamReliefOff"]));
                var hardware = Text.Format("GsHardware", string.IsNullOrWhiteSpace(p.GpuName) ? "?" : p.GpuName, p.VramMb / 1024.0, p.Width, p.Height, p.RefreshHz);
                if (!string.IsNullOrWhiteSpace(p.CpuName)) hardware += " · " + p.CpuName.Trim();
                return new GameSettingsAnalysis(r, lines, hardware, support, settingsStore?.LoadOriginal(game.Key) is not null, pendingSteps.TryGetValue(game.Key, out var step) ? step : null);
            });
        }
        catch (Exception ex) { log(ex); status = Text["GsFailed"]; Notify(); return null; }
    }
    // "Measured", "Lab", "LabLow" (table without a lab measurement) or "Requirements": the source line for the estimate.
    public static string Basis(GameFpsCurve g) => g.Basis switch { "measured" => "Measured", "requirements" => "Requirements", _ => g.Confidence == "baixa" ? "LabLow" : "Lab" };

    private (IGameSettingsRecipe? Recipe, GameSettingsSupport? Support) Recipe(GameEntry game)
    {
        foreach (var r in recipes) if (r.Probe(game) is { } s) return (r, s);
        return (null, null);
    }

    // Writes only with the game closed, after saving the original once, and verifies by reading back.
    public Task<string> ApplySettingsAsync(GameEntry game, SettingsRecommendation recommendation) => SettingsOp(game, () =>
        {
            var (recipe, support) = Recipe(game);
            if (recipe is null || support is not { CanApply: true } || settingsStore is null) return "GsNotSupported";
            if (processCheck?.IsRunning(game) == true) return "GsCloseGame";
            var raw = recipe.ReadRaw(game);
            if (raw is null) return "GsNotSupported";
            // RivaTuner already paces this game: a second limit in the game itself makes the two fight (Stellar Blade, 21/11/2026).
            var updated = recipe.Transform(raw, PrefsFor(game).Presentation.Enabled ? recommendation with { ExternalLimiter = true } : recommendation);
            if (updated == raw) return "GsAlready";
            settingsStore.SaveOriginalOnce(game.Key, raw);
            recipe.WriteRaw(game, updated);
            return recipe.ReadRaw(game) == updated ? "GsApplied" : "GsVerifyFailed";
        });

    // Runs a settings write off the UI thread; any IO/registry/JSON failure becomes a status message, never a crash.
    private async Task<string> SettingsOp(GameEntry game, Func<string> work)
    {
        string key;
        try { key = await Task.Run(work); }
        catch (Exception ex) { log(ex); key = "GsWriteFailed"; }
        status = Text.Format(key, game.Name); Notify();
        return key;
    }

    public Task<string> RestoreSettingsAsync(GameEntry game) => SettingsOp(game, () =>
        {
            var (recipe, _) = Recipe(game);
            if (recipe is null || settingsStore?.LoadOriginal(game.Key) is not { } original) return "GsNoOriginal";
            if (processCheck?.IsRunning(game) == true) return "GsCloseGame";
            recipe.WriteRaw(game, original);
            if (recipe.ReadRaw(game) != original) return "GsVerifyFailed";
            settingsStore.ClearOriginal(game.Key);
            return "GsRestored";
        });

    // Measures the running game with PresentMon while sampling GPU load, then decides one quality step.
    public bool CanMeasure => capture is not null && processCheck is not null && profileSource is not null;
    public bool IsGameRunning(GameEntry game) => processCheck?.Find(game) is not null;

    public async Task<MeasureResult?> MeasureAsync(GameEntry game, int seconds = 45, int startDelaySeconds = 10, CancellationToken token = default)
    {
        if (!CanMeasure || processCheck!.Find(game) is not { } run) { status = Text.Format("GsMeasureNotRunning", game.Name); Notify(); return null; }
        try
        {
            for (var left = startDelaySeconds; left > 0; left--) { status = Text.Format("GsMeasureStartsIn", left); Notify(); await Task.Delay(1000, token); }
            status = Text.Format("GsMeasuring", seconds); Notify();
            var gpu = gpuSampler?.AverageAsync(TimeSpan.FromSeconds(seconds), token) ?? Task.FromResult<double?>(null);
            var session = await capture!.CaptureAsync(new(new(run.Pid, run.Executable, run.StartedUtc), seconds, Elevated: true, "Lotus: " + game.Name, "{}"), token);
            var gpuBusy = session.Extras?.GpuBusyPercent ?? await gpu; // the game's own GPU share (RivaTuner/Reflex) beats the whole-GPU load
            // With frame generation the Reflex markers cover only the real frames: the generator's delay is missing, so
            // the number would look better than it feels. Not shown then.
            var latencyMs = PrefsFor(game).UseFrameGen ? null : session.Extras?.PcLatencyMs;
            if (session.Data?.Statistics is not { } s) { status = Text[session.Status == "NoFrames" ? "GsMeasureNoFrames" : "GsMeasureFailed"]; Notify(); return null; }
            var (recipe, support) = Recipe(game);
            var raw = support is { CanApply: true } ? recipe!.ReadRaw(game) : null;
            var canRaise = raw is not null && recipe!.StepQuality(raw, +1) is not null;
            var canLower = raw is not null && recipe!.StepQuality(raw, -1) is not null;
            var pc = profileSource!.Read();
            var target = (await RecommendFor(game, pc)).TargetFps;
            var decision = QualityTuner.Decide(s.AverageFps, s.Low1Fps, target, gpuBusy, canRaise, canLower);
            if (decision.Step != 0) pendingSteps[game.Key] = decision.Step; else pendingSteps.Remove(game.Key);
            var summary = Text.Format("GsMeasureSummary", s.AverageFps, s.Low1Fps, gpuBusy is { } g ? $"{g:0}%" : "?", target) + LatencyText(latencyMs, session.Extras?.PcLatencyP95Ms);
            // Kept as this game's last measurement (findings of an earlier analysis stay): it calibrates the per-game estimate.
            var fgSeen = FrameGenCheck.Seen(s.AverageFps, session.Extras?.RealFps, session.Data?.FrameTypes);
            if (FrameGenNote(game, fgSeen) is { } fgNote) summary += " · " + fgNote;
            SaveReport(game.Key, new StutterReport(summary, LastReport(game)?.Findings ?? [], s.AverageFps, s.Low1Fps, s.SpikeCount, DateTimeOffset.Now, gpuBusy, latencyMs, fgSeen));
            status = summary; Notify();
            return new(summary, decision, Text[decision.ReasonKey], decision.Step != 0);
        }
        catch (OperationCanceledException) { status = ""; Notify(); return null; }
        catch (Exception ex) { log(ex); status = Text["GsMeasureFailed"]; Notify(); return null; }
    }

    // Applies the step decided by the last measurement (game closed, original saved once, verified).
    public Task<string> ApplyStepAsync(GameEntry game) => SettingsOp(game, () =>
        {
            if (!pendingSteps.TryGetValue(game.Key, out var step)) return "GsNoPendingStep";
            var (recipe, support) = Recipe(game);
            if (recipe is null || support is not { CanApply: true } || settingsStore is null) return "GsNotSupported";
            if (processCheck?.IsRunning(game) == true) return "GsCloseGame";
            if (recipe.ReadRaw(game) is not { } raw || recipe.StepQuality(raw, step) is not { } updated) return "GsAlready";
            settingsStore.SaveOriginalOnce(game.Key, raw);
            recipe.WriteRaw(game, updated);
            if (recipe.ReadRaw(game) != updated) return "GsVerifyFailed";
            pendingSteps.Remove(game.Key);
            return step > 0 ? "GsStepRaised" : "GsStepLowered";
        });


    // ---- Game panel ("Otimizar este jogo"): what the game supports, settings for this PC, in-game tips, last check ----
    public IGameTechScanner? TechScanner { get; set; }
    public IOverlayScanner? Overlays { get; set; }
    // Expected FPS line from the Lotus Score (set by the window); null when there is no full test or the game is unknown.
    public Func<GameEntry, SettingsRecommendation, SystemProfile, string?>? ScoreLine { get; set; }
    public Func<string>? ScoreHint { get; set; } // shown when there is no estimate (no full test yet, or a game the Score does not know)
    private Dictionary<string, StutterReport>? lastReports;
    // Kept on disk (one small JSON, last analysis per game) so "Última análise" and the automatic limiter choice survive
    // a restart of Lotus; before, they were lost and the page asked for a first analysis again.
    public string? ReportsPath { get; set; }
    private Dictionary<string, StutterReport> Reports
    {
        get
        {
            if (lastReports is not null) return lastReports;
            lastReports = new(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (ReportsPath is { } path && File.Exists(path) && System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, StutterReport>>(File.ReadAllText(path)) is { } saved)
                    foreach (var (key, report) in saved) lastReports[key] = report;
            }
            catch (Exception ex) { log(ex); }
            return lastReports;
        }
    }
    private void SaveReport(string key, StutterReport report)
    {
        Reports[key] = report;
        if (ReportsPath is not { } path) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var temp = path + ".tmp";
            File.WriteAllText(temp, System.Text.Json.JsonSerializer.Serialize(Reports));
            File.Move(temp, path, overwrite: true);
        }
        catch (Exception ex) { log(ex); }
    }
    public StutterReport? LastReport(GameEntry game) => Reports.GetValueOrDefault(game.Key);
    public sealed record GameTune(GameSettingsAnalysis Settings, GameTech Tech, IReadOnlyList<string> TechChips, IReadOnlyList<(string Title, string Body)> Tips, StutterReport? Last, bool Running, string? ScoreLine = null, string? ScoreHint = null, LowLatencyInfo? LowLatency = null);
    // Low latency through RivaTuner: State = "ok" | "noRtss" | "notNvidia" | "noExe"; On = current state of that game's profile.
    // FrameGen: the game ships frame generation (DLSS FG does not get along with other limiters: Reflex is the one to use).
    // Api: the game's 3D API while it runs with RivaTuner (Reflex needs Direct3D 11/12). GlobalCap: RivaTuner's limit for
    // every game without its own profile. Running: RivaTuner open now (null = unknown).
    public sealed record LowLatencyInfo(string State, string? Exe, string? Mode, bool Nvidia, double? Cap = null, bool FrameGen = false,
        string? Api = null, double? GlobalCap = null, bool? Running = null, string? Recommended = null, string Why = "", bool UsesFrameGen = false)
    {
        public bool On => Mode is not null;
        public bool ReflexFits => Api is null or "Direct3D 11" or "Direct3D 12"; // unknown API: RivaTuner falls back by itself
        public bool PreferResponsive => FrameGen && Nvidia && ReflexFits;
    }
    public Lotus.Core.Integrations.IRtssIntegration? Rtss { get; set; }

    public async Task<GameTune?> TuneAsync(GameEntry game)
    {
        GameTech tech;
        try { tech = await Task.Run(() => TechScanner?.Scan(game) ?? GameTech.Unknown); }
        catch (Exception ex) { log(ex); tech = GameTech.Unknown; }
        if (await AnalyzeSettingsAsync(game, tech) is not { } settings) return null;
        try
        {
            return await Task.Run(() =>
            {
                var chips = new List<string>();
                if (tech.Engine is { } engine) chips.Add(engine);
                if (tech.Dlss) chips.Add("DLSS"); if (tech.FrameGen) chips.Add(Text["IgChipFrameGen"]); if (tech.Fsr) chips.Add("FSR"); if (tech.Xess) chips.Add("XeSS");
                var last = LastReport(game);
                var monitor = MonitorSync();
                var useFrameGen = tech.FrameGen && PrefsFor(game).UseFrameGen;
                var advice = InGameAdvisor.Advise(tech, settings.Recommendation, profileSource!.Read(), last?.Findings, Goal?.Invoke() ?? "balanced", MemoryReliefOn?.Invoke() == true).ToList();
                if (useFrameGen) advice.RemoveAll(t => t.Key == "IgFrameGenOff"); // the player chose it: no nagging
                // The last measurement held the target with the GPU partly idle: there is room for a prettier image.
                // (Wukong on an RTX 5060 at 75 Hz: High + DLSS Balanced held 75 with the GPU at 82%.)
                if (last is { GpuBusy: <= QualityHeadroomGpu and > 0 } h && h.AverageFps >= settings.Recommendation.TargetFps * 0.97 && h.Low1Fps >= settings.Recommendation.TargetFps * 0.8)
                    advice.Add(new("IgRaiseQuality", [Math.Round(h.GpuBusy!.Value).ToString(System.Globalization.CultureInfo.InvariantCulture), settings.Recommendation.TargetFps.ToString(System.Globalization.CultureInfo.InvariantCulture)], 70));
                // Monitor supports FreeSync/G-Sync but the player runs without it: turning it on comes first.
                if (!settings.Recommendation.AdaptiveSync && monitor.VrrPossible == true) advice.Insert(0, new("IgEnableVrr", [], 120));
                var tips = advice
                    .Select(t => { object[] a = [.. t.Args.Select(Localize)]; return (Text.Format(t.Key + "Title", a), Text.Format(t.Key + "Body", a)); }).ToList();
                var pc = profileSource.Read();
                return new GameTune(settings, tech, chips, tips, last, processCheck?.FirstRunning([game]) is not null, ScoreLine?.Invoke(game, settings.Recommendation, pc), ScoreHint?.Invoke(), LowLatencyFor(tech, pc, settings.Recommendation, last, useFrameGen));
            });
        }
        catch (Exception ex) { log(ex); return null; }
        // Advisor arguments are enum names (modes, tiers) or numbers; show them in the player's language.
        string Localize(string a) => Enum.TryParse<UpscaleMode>(a, out var m) && !int.TryParse(a, out _) ? Text["GsMode" + m]
            : Enum.TryParse<QualityTier>(a, out var q) && !int.TryParse(a, out _) ? Text["GsTier" + q] : a;
    }

    public const double QualityHeadroomGpu = 85;

    // Frame limiter per game: "fluid" works on any GPU; "responsive" (Reflex) only on NVIDIA.
    private LowLatencyInfo LowLatencyFor(GameTech tech, SystemProfile pc, SettingsRecommendation? r = null, StutterReport? last = null, bool useFrameGen = false)
    {
        var nvidia = System.Text.RegularExpressions.Regex.IsMatch(pc.GpuName, "NVIDIA|GeForce|RTX|GTX", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if (Rtss?.State().Installed != true) return new("noRtss", tech.MainExe, null, nvidia, FrameGen: tech.FrameGen);
        if (tech.MainExe is not { } exe) return new("noExe", null, null, nvidia, FrameGen: tech.FrameGen, GlobalCap: Rtss.GlobalCap(), Running: Rtss.Running());
        var info = new LowLatencyInfo("ok", exe, Rtss.LimiterMode(exe), nvidia, Rtss.LimiterCap(exe), tech.FrameGen, Rtss.GameApi(exe), Rtss.GlobalCap(), Rtss.Running(), UsesFrameGen: useFrameGen);
        var (mode, why) = LimiterChoice.Pick(info, r?.AdaptiveSync == true, pc.RefreshHz, last?.AverageFps, last?.GpuBusy);
        return info with { Recommended = mode, Why = why };
    }

    // "Uso o gerador de quadros" checked against the measurement (FrameGenCheck): said in the result when they disagree.
    // " · latência 46 ms (p95 52 ms)" when the game gave Reflex markers, plus a note above the player's ceiling; "" otherwise.
    public string LatencyText(double? median, double? p95)
    {
        if (median is not { } m) return "";
        var line = " · " + Text.Format("GsLatencyP95", Math.Round(m), Math.Round(p95 ?? m));
        return CeilingMs > 0 && m > CeilingMs ? line + " · " + Text.Format("GsLatencyOverCeiling", CeilingMs) : line;
    }
    private string? FrameGenNote(GameEntry game, bool? seen) =>
        FrameGenCheck.Mismatch(PrefsFor(game).UseFrameGen, seen) is { } key ? Text[key] : null;
    // The latest measurement of this game, when it could tell (null = not measured or unknown).
    public bool? FrameGenMeasured(GameEntry game) => LastReport(game)?.FrameGenSeen;
    // mode: "fluid" | "responsive" turns the limiter on (cap = exact paced cap), null restores that game's profile.
    // Frame generation is the player's call ("Uso o gerador de quadros"): Lotus only advises. When on, the limiter
    // recommendation follows it (Reflex on NVIDIA, the game's own limit elsewhere).
    public bool SetUseFrameGen(GameEntry game, bool on) => PlayPrefs is { } book && book.Set(game.Key, PrefsFor(game) with { UseFrameGen = on });

    // A passing notice ("Abrindo…", "Fluidez ligada") leaves by itself; it stayed on screen after the game had closed.
    // Continues on the caller's (UI) context; a newer status is never cleared.
    private async void ClearLater(string shown, int seconds = 8)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(seconds)); } catch (Exception ex) { log(ex); return; }
        if (status == shown) { status = ""; Notify(); }
    }

    public async Task<bool> SetLimiterAsync(string exe, string? mode, double fpsCap)
    {
        if (Rtss is null) return false;
        try
        {
            var ok = mode is null ? await Rtss.DisableLowLatencyAsync(exe) : await Rtss.EnableLimiterAsync(exe, fpsCap, mode);
            status = Text[ok ? mode switch { "fluid" => "LlFluidOn", "responsive" => "LlOn", "scanline" => "LlScanlineOn", "fgvsync" => "LlFgVsyncOn", _ => "LlOff" } : "LlFailed"]; Notify();
            if (ok) ClearLater(status);
            return ok;
        }
        catch (Exception ex) { log(ex); status = Text["LlFailed"]; Notify(); return false; }
    }

    // ---- Optional shader pre-compilation (SCSKiller) ----
    public const string ScsKillerReleases = "https://github.com/BlueHeisenberg/SCSKiller/releases/latest";
    public bool ShaderToolInstalled => shaders?.IsAvailable == true;
    // Settings › "Mostrar o SCSKiller nas otimizações": off hides every SCSKiller offer (install, pre-compile, turn off).
    public Func<bool>? ScsKillerVisible { get; set; }
    public bool ShowScsKiller => ScsKillerVisible?.Invoke() ?? true;
    public bool ShowShaderToolOffer => ShowScsKiller && shaders is not null && !ShaderToolInstalled && loaded && all.Count > 0;
    public void RefreshScsKillerVisibility() => OnPropertyChanged(nameof(ShowShaderToolOffer));

    // ---- Por que está travando? ----
    public IMemoryPressure? Memory { get; set; }
    public IHitchContextSampler? HitchContext { get; set; } // per-second page-file reads, game reads and GPU load (cause of each hitch)
    public ICpuHeatSampler? Heat { get; set; } // processor held back by heat or power during the measurement
    // GpuBusy (%) and LatencyMs come from RivaTuner's Reflex timings when the game gives them; null = not measured.
    public sealed record StutterReport(string Summary, IReadOnlyList<StutterFinding> Findings, double AverageFps = 0, double Low1Fps = 0, int Spikes = 0, DateTimeOffset? When = null,
        double? GpuBusy = null, double? LatencyMs = null, bool? FrameGenSeen = null);

    // Measures the running game, then ranks likely causes. Changes nothing; fixes are offered separately.
    public async Task<StutterReport?> DiagnoseAsync(GameEntry game, int seconds = 30, int startDelaySeconds = 5, CancellationToken token = default)
    {
        if (!CanMeasure || processCheck!.Find(game) is not { } run) { status = Text.Format("GsMeasureNotRunning", game.Name); Notify(); return null; }
        try
        {
            for (var left = startDelaySeconds; left > 0; left--) { status = Text.Format("GsMeasureStartsIn", left); Notify(); await Task.Delay(1000, token); }
            status = Text.Format("WhyMeasuring", seconds); Notify();
            var gpu = gpuSampler?.AverageAsync(TimeSpan.FromSeconds(seconds), token) ?? Task.FromResult<double?>(null);
            var heat = Heat?.MeasureAsync(TimeSpan.FromSeconds(seconds), token) ?? Task.FromResult<CpuHeat?>(null);
            var context = HitchContext?.SampleAsync(run.Pid, TimeSpan.FromSeconds(seconds), token) ?? Task.FromResult<IReadOnlyList<HitchSecond>>([]);
            var session = await capture!.CaptureAsync(new(new(run.Pid, run.Executable, run.StartedUtc), seconds, Elevated: true, "Lotus: " + game.Name, "{}"), token);
            var gpuBusy = session.Extras?.GpuBusyPercent ?? await gpu; // the game's own GPU share (RivaTuner/Reflex) beats the whole-GPU load
            // With frame generation the Reflex markers cover only the real frames: the generator's delay is missing, so
            // the number would look better than it feels. Not shown then.
            var latencyMs = PrefsFor(game).UseFrameGen ? null : session.Extras?.PcLatencyMs;
            CpuHeat? cpuHeat = null; try { cpuHeat = await heat; } catch (Exception ex) when (ex is not OperationCanceledException) { log(ex); }
            IReadOnlyList<HitchSecond> perSecond = []; try { perSecond = await context; } catch (Exception ex) when (ex is not OperationCanceledException) { log(ex); }
            if (session.Data?.Statistics is not { } s) { status = Text[session.Status == "NoFrames" ? "GsMeasureNoFrames" : "GsMeasureFailed"]; Notify(); return null; }
            var (recipe, support) = Recipe(game);
            var raw = support is { CanApply: true } ? recipe!.ReadRaw(game) : null;
            var canLower = raw is not null && recipe!.StepQuality(raw, -1) is not null;
            var pc = profileSource!.Read();
            var vrr = AdaptiveSync?.Invoke() == "on";
            var target = (await RecommendFor(game, pc)).TargetFps;
            var pending = GameProfile is null ? 0 : (await GameProfile.PreviewAsync()).Count(p => !p.AlreadyApplied);
            var (load, apps) = Memory is null ? (0d, (IReadOnlyList<string>)[]) : await Task.Run(() => Memory.Read(game), token);
            IReadOnlyList<string> overlays = Overlays is null ? [] : await Task.Run(() => (IReadOnlyList<string>)[.. Overlays.Scan().Where(o => o.Heavy).Select(o => o.Name)], token);
            var hitches = session.Data?.Frames is { Count: > 0 } frames ? HitchCauses.Classify(frames, perSecond, session.Data?.Busy) : null;
            var findings = StutterDiagnosis.Analyze(new(s.AverageFps, s.Low1Fps, s.SpikeCount, s.DurationSeconds, gpuBusy, target,
                ScsKillerOutput.Match(shaderStatuses, game)?.State, pending, load, apps, canLower, overlays, cpuHeat, await Task.Run(() => RtssCapFor(run.Executable), token),
                FramePacing.RealRefresh(pc.RefreshHz, pc.ExactRefreshHz), vrr, hitches,
                gpuBusy is { } gb && s.AverageFps > 0 ? gb / 100 * 1000 / s.AverageFps : null, PrefsFor(game).Presentation.Enabled));
            findings = [.. findings.Select(f => f.Key.StartsWith("WhyHitch", StringComparison.Ordinal) && hitches is { } h ? f with { Detail = HitchSplit(h, f.Fix == StutterFix.CloseApps ? apps : []) } : f)];
            if (findings.Any(f => f.Fix == StutterFix.LowerQuality)) pendingSteps[game.Key] = -1; // ready for "Otimizar configurações" after closing
            var summary = Text.Format("WhySummary", s.AverageFps, s.Low1Fps, s.SpikeCount, s.DurationSeconds)
                + LatencyText(latencyMs, session.Extras?.PcLatencyP95Ms);
            var fgSeen = FrameGenCheck.Seen(s.AverageFps, session.Extras?.RealFps, session.Data?.FrameTypes);
            if (FrameGenNote(game, fgSeen) is { } fgNote) summary += " · " + fgNote;
            var report = new StutterReport(summary, findings, s.AverageFps, s.Low1Fps, s.SpikeCount, DateTimeOffset.Now, gpuBusy, latencyMs, fgSeen);
            SaveReport(game.Key, report);
            status = summary; Notify();
            return report;
        }
        catch (OperationCanceledException) { status = ""; Notify(); return null; }
        catch (Exception ex) { log(ex); status = Text["GsMeasureFailed"]; Notify(); return null; }
    }

    // "12 travadas: processador 9 · memória 3" (only the causes that appeared, biggest first), plus who uses the RAM.
    private string HitchSplit(HitchBreakdown h, IReadOnlyList<string> apps)
    {
        var parts = new[] { HitchCause.Cpu, HitchCause.Memory, HitchCause.Disk, HitchCause.Gpu }.Where(c => h.Count(c) > 0).OrderByDescending(h.Count)
            .Select(c => Text.Format("WhyHitchPart", Text["WhyHitchName" + c], h.Count(c)));
        var line = Text.Format("WhyHitchSplit", h.Total, string.Join(" · ", parts));
        return apps.Count > 0 ? line + " " + Text.Format("WhyHitchApps", string.Join(", ", apps.Take(3))) : line;
    }

    // The only fix applied while the game runs: the Game profile (journaled, reversible).
    public async Task<bool> ApplyGameProfileNowAsync()
    {
        if (GameProfile is null) return false;
        try { await GameProfile.PreviewAsync(); var ok = await GameProfile.ApplyAsync(); status = Text[ok ? "WhyProfileApplied" : "PlayApplyPartial"]; Notify(); return ok; }
        catch (Exception ex) { log(ex); status = Text["PlayFailed"]; Notify(); return false; }
    }

    // ---- Preparar e jogar ----
    public Func<string>? Goal { get; set; } // player profile goal: fps | competitive | balanced
    // FreeSync/G-Sync answer ("on" | "off" | null = not asked) and the monitor probe used to recommend turning it on.
    public Func<string?>? AdaptiveSync { get; set; }
    public IDisplaySyncProbe? Display { get; set; }
    private DisplaySync? display;
    public DisplaySync MonitorSync() => display ??= SafeDisplay();
    private DisplaySync SafeDisplay() { try { return Display?.Read() ?? DisplaySync.Unknown; } catch (Exception ex) { log(ex); return DisplaySync.Unknown; } }
    public IGameProfile? GameProfile { get; set; }
    public IGameWatch? Watch { get; set; }
    public event EventHandler<PlaySessionEnded>? SessionEnded;
    public bool CanPrepare => GameProfile is not null;

    // What would change before playing; nothing is applied here.
    public async Task<PlayPlan?> PlanPlayAsync(GameCard card)
    {
        if (GameProfile is null) return null;
        try
        {
            status = Text.Format("PlayAnalyzing", card.Name); Notify();
            var steps = await GameProfile.PreviewAsync();
            var shader = ScsKillerOutput.Match(shaderStatuses, card.Game);
            status = ""; Notify();
            return new(card, steps, ShowScsKiller && card.CanPrecompile && ShaderToolInstalled, shader?.State == ShaderState.Stale);
        }
        catch (Exception ex) { log(ex); status = Text["PlayFailed"]; Notify(); return null; }
    }

    // Applies the confirmed plan, optionally pre-loads shaders, launches and follows the game until it closes.
    public async Task PlayAsync(PlayPlan plan, bool applyProfile, bool precompile, CancellationToken token = default)
    {
        var card = plan.Card; var applied = false;
        try
        {
            if (applyProfile && plan.Pending > 0 && GameProfile is not null)
            {
                status = Text.Format("PlayApplying", card.Name); Notify();
                applied = await GameProfile.ApplyAsync();
                if (!applied) { status = Text["PlayApplyPartial"]; Notify(); }
            }
            if (precompile && plan.OfferShaders) await PrecompileAsync(card, token);
            LaunchNow(card); // everything was confirmed in this flow's own dialog
            if (Watch is null) return;
            status = Text.Format("PlayWatching", card.Name); Notify();
            var played = await Watch.WaitForSessionAsync(card.Game, TimeSpan.FromMinutes(3), token);
            status = played is null ? Text.Format("PlayNotStarted", card.Name) : Text.Format("PlayEnded", card.Name, (int)played.Value.TotalMinutes); Notify();
            SessionEnded?.Invoke(this, new(card.Game, applied || (applyProfile && plan.Pending == 0), played ?? TimeSpan.Zero));
        }
        catch (OperationCanceledException) { status = ""; Notify(); }
        catch (Exception ex) { log(ex); status = Text["PlayFailed"]; Notify(); }
    }

    public async Task<bool> UndoProfileAsync()
    {
        if (GameProfile is null) return false;
        try { var ok = await GameProfile.UndoAsync(); status = Text[ok ? "PlayUndone" : "PlayUndoConflict"]; Notify(); return ok; }
        catch (Exception ex) { log(ex); status = Text["PlayUndoConflict"]; Notify(); return false; }
    }

    // Live job card: game, stage, bar (done/total) and time left from SCSKiller's own rate.
    private CancellationTokenSource? shaderCts;
    public bool ShaderJobActive { get; private set; }
    public string ShaderJobTitle { get; private set; } = "";
    public string ShaderJobDetail { get; private set; } = "";
    public string ShaderJobEta { get; private set; } = "";
    public double ShaderJobPercent { get; private set; }
    public bool ShaderJobIndeterminate { get; private set; } = true;
    public TaskState ShaderTask { get; } = new();
    public bool ShaderCardVisible => ShaderJobActive || ShaderTask.Done;
    public void DismissShaderCard() { ShaderTask.Reset(); NotifyShaderJob(); }

    public async Task<bool> PrecompileAsync(GameCard card, CancellationToken token = default)
    {
        if (shaders is not { IsAvailable: true } || card.ShaderId is not { } id || ShaderJobActive) return false;
        shaderCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        var started = DateTime.UtcNow;
        ShaderJobActive = true; ShaderJobTitle = Text.Format("ScsJobTitle", card.Name); ShaderJobDetail = Text["ScsStageWaiting"]; ShaderJobEta = ""; ShaderJobPercent = 0; ShaderJobIndeterminate = true;
        ShaderTask.Start();
        status = ""; NotifyShaderJob();
        try
        {
            var progress = new Progress<string>(line => OnShaderLine(line, started));
            var code = await shaders.CompileAsync(id, progress, shaderCts.Token);
            shaderStatuses = await shaders.StatusAsync(shaderCts.Token);
            ApplyFilter();
            status = Text.Format(code == 0 ? "ScsDone" : "ScsFailed", card.Name);
            if (code == 0) ShaderTask.Finish(Text.Format("ScsDone", card.Name)); else ShaderTask.Fail();
            return code == 0;
        }
        catch (OperationCanceledException) { status = Text.Format("ScsCancelled", card.Name); ShaderTask.Fail(); return false; }
        catch (Exception ex) { log(ex); status = Text.Format("ScsFailed", card.Name); ShaderTask.Fail(); return false; }
        finally { ShaderJobActive = false; shaderCts?.Dispose(); shaderCts = null; NotifyShaderJob(); Notify(); }
    }
    public void CancelPrecompile() => shaderCts?.Cancel();
    public bool OpenShaderTool() { try { return shaders?.OpenApp() == true; } catch (Exception ex) { log(ex); return false; } }

    private void OnShaderLine(string line, DateTime started)
    {
        if (ScsKillerOutput.ParseProgress(line) is not { } p) return; // other lines (messages) stay in SCSKiller's own log
        var stage = p.Stage is "Waiting" or "Indexing" or "Planning" or "Materializing" or "Warming" or "Paused" or "Done" or "Failed" or "Stopped" ? Text["ScsStage" + p.Stage] : p.Stage;
        ShaderJobIndeterminate = p.Fraction is null;
        if (p.Fraction is { } f) ShaderJobPercent = f * 100;
        if (p.Fraction is { } fr) ShaderTask.Report(fr * 100);
        ShaderJobDetail = p.Total > 0
            ? Text.Format(p.Stage == "Indexing" ? "ScsJobPackages" : "ScsJobCount", stage, p.Done.ToString("N0", Culture), p.Total.ToString("N0", Culture), p.PerSecond.ToString("N0", Culture))
            : stage;
        ShaderJobEta = p.Remaining is { } left ? Text.Format("ScsJobEta", Duration(left), Duration(DateTime.UtcNow - started)) : "";
        NotifyShaderJob();
    }
    private System.Globalization.CultureInfo Culture => System.Globalization.CultureInfo.GetCultureInfo(Text.Language);
    private string Duration(TimeSpan t) => t.TotalHours >= 1 ? Text.Format("DurHours", (int)t.TotalHours, t.Minutes)
        : t.TotalMinutes >= 1 ? Text.Format("DurMinutes", (int)t.TotalMinutes, t.Seconds) : Text.Format("DurSeconds", Math.Max(1, (int)t.TotalSeconds));
    private void NotifyShaderJob()
    {
        foreach (var p in new[] { nameof(ShaderJobActive), nameof(ShaderJobTitle), nameof(ShaderJobDetail), nameof(ShaderJobEta), nameof(ShaderJobPercent), nameof(ShaderJobIndeterminate), nameof(ShaderCardVisible) }) OnPropertyChanged(p);
    }

    public void RefreshLanguage() { BuildStores(); ApplyFilter(); Notify(); }
    private void Notify()
    {
        foreach (var p in new[] { nameof(Status), nameof(IsBusy), nameof(IsEmpty), nameof(EmptyMessage), nameof(Summary), nameof(ShowShaderToolOffer) }) OnPropertyChanged(p);
    }
}
