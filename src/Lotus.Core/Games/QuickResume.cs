namespace Lotus.Core.Games;

// "Pausa rápida" (continue where you left off): Lotus freezes every process of a running game and lets it run again
// later, exactly where it stopped. Unlike Xbox Quick Resume nothing is written to disk: the game stays in memory, so it
// only survives while the PC stays on (no restart, no shutdown, no power cut). Rules:
// - never freezes a game with anti-cheat or a known online-only game (freezing can disconnect or look like cheating);
// - one paused game at a time (a frozen game keeps its RAM and video memory);
// - the memory shown is measured from the processes, never estimated;
// - each game remembers whether it came back well, so the player is warned before trying again.
public enum PauseBlock { None, NotRunning, AntiCheat, OnlineOnly, AnotherPaused, NeedsAdmin }
public sealed record PauseCheck(PauseBlock Block, string? AntiCheat = null, bool CameBackBadly = false)
{
    public bool CanPause => Block == PauseBlock.None;
}
public enum FreezeResult { Ok, NotRunning, AccessDenied, Failed }

// A process is identified by id and start time, so a recycled id is never resumed or closed by mistake.
public sealed record FrozenProcess(int Pid, long StartTime);
// MainPid: the game itself (the process with the most memory when it was paused). A launcher or helper left alone does not
// keep the pause alive: RDR2, 08/12/2026, RDR2.exe ended while paused and the frozen PlayRDR2.exe kept the game "running".
// Windows: the game windows hidden while it is kept ("Guardar jogo"); FreedBytes: RAM handed to the page file, measured.
public sealed record PausedGame(string GameKey, string Name, DateTimeOffset Since, IReadOnlyList<FrozenProcess> Processes, long? MemoryBytes, int MainPid = 0,
    IReadOnlyList<long>? Windows = null, long? FreedBytes = null);

public sealed class QuickResumeData
{
    public PausedGame? Paused { get; set; }
    // Game key → "good" / "bad": how the game came back the last time it was paused.
    public Dictionary<string, string> Verdicts { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
public interface IQuickResumeStore { QuickResumeData Load(); void Save(QuickResumeData data); }

public interface IGameFreezer
{
    IReadOnlyList<FrozenProcess> GameProcesses(GameEntry game); // every process running from the game's folder
    IReadOnlyList<string> GameFiles(GameEntry game);            // file and folder paths inside the game's folder (relative, bounded)
    bool Alive(FrozenProcess process);
    FreezeResult Suspend(IReadOnlyList<FrozenProcess> processes); // all or nothing: a partial freeze is undone
    bool Resume(IReadOnlyList<FrozenProcess> processes);
    long? MemoryBytes(IReadOnlyList<FrozenProcess> processes);    // private memory of the processes, measured
    bool Focus(IReadOnlyList<FrozenProcess> processes);           // brings the game's window to the front
    void Terminate(IReadOnlyList<FrozenProcess> processes);
    void RequestClose(IReadOnlyList<FrozenProcess> processes) { } // asks the game's windows to close (WM_CLOSE), without waiting
    IReadOnlyList<long> HideWindows(IReadOnlyList<FrozenProcess> processes); // the game's visible windows, hidden (handles kept to show them again)
    void ShowWindows(IReadOnlyList<long> windows);
    long? TrimMemory(IReadOnlyList<FrozenProcess> processes);     // RAM handed to the page file, measured (working set before − after)
}

public static class AntiCheatScan
{
    // Folder or file name prefixes (lower case) of anti-cheat systems → name shown to the player. Matched against each
    // path segment, never anywhere in the path, so a texture called "vanguard_tank.png" does not count.
    private static readonly (string Prefix, string Name)[] Prefixes =
    [
        ("easyanticheat", "Easy Anti-Cheat"), ("battleye", "BattlEye"), ("eaanticheat", "EA Javelin"), ("punkbuster", "PunkBuster"),
        ("gameguard", "nProtect GameGuard"), ("xigncode", "XIGNCODE3"), ("wellbia", "XIGNCODE3"), ("anticheatexpert", "Anti-Cheat Expert"),
        ("equ8", "EQU8"), ("denuvo anti-cheat", "Denuvo Anti-Cheat"), ("denuvo-anticheat", "Denuvo Anti-Cheat"), ("hackshield", "AhnLab HackShield"),
        ("nexonguard", "Nexon Game Security"),
    ];
    private static readonly (string File, string Name)[] Files =
    [
        ("start_protected_game.exe", "Easy Anti-Cheat"), ("beclient_x64.dll", "BattlEye"), ("beclient.dll", "BattlEye"), ("beservice.exe", "BattlEye"),
        ("beservice_x64.exe", "BattlEye"), ("vgk.sys", "Riot Vanguard"), ("x3.xem", "XIGNCODE3"), ("npggnt.des", "nProtect GameGuard"),
        ("pnkbstra.exe", "PunkBuster"), ("pnkbstrb.exe", "PunkBuster"), ("mhyprot2.sys", "HoYoverse"), ("mhyprot3.sys", "HoYoverse"),
        ("sguard64.exe", "Anti-Cheat Expert"), ("ace-base64.sys", "Anti-Cheat Expert"), ("randgrid.sys", "Ricochet"), ("faceit.exe", "FACEIT"),
    ];
    // Steam games that are online only and protected on the server side (no anti-cheat files in their folder).
    private static readonly string[] OnlineSteamIds = ["730", "570", "440", "1422450", "578080", "1172470", "359550", "252490", "2357570", "1599340"];

    public static string? Detect(IEnumerable<string> relativePaths)
    {
        foreach (var path in relativePaths)
        {
            foreach (var raw in path.Replace('/', '\\').Split('\\', StringSplitOptions.RemoveEmptyEntries))
            {
                var segment = raw.ToLowerInvariant();
                foreach (var (prefix, name) in Prefixes)
                    if (segment.StartsWith(prefix, StringComparison.Ordinal)) return name;
                foreach (var (file, name) in Files)
                    if (segment == file) return name;
            }
        }
        return null;
    }

    public static bool IsOnlineOnly(GameEntry game) => game.Store == GameStores.Steam && OnlineSteamIds.Contains(game.Id);
}

public sealed class QuickResume
{
    private readonly IGameFreezer freezer;
    private readonly IQuickResumeStore store;
    private readonly Action<Exception>? log;
    private readonly Dictionary<string, string?> antiCheat = new(StringComparer.OrdinalIgnoreCase);
    private QuickResumeData? data;

    public QuickResume(IGameFreezer freezer, IQuickResumeStore store, Action<Exception>? log = null)
    {
        this.freezer = freezer; this.store = store; this.log = log;
    }

    public event EventHandler? Changed;
    private QuickResumeData Data => data ??= LoadSafe();
    public PausedGame? Paused => Data.Paused;
    public bool IsPaused(GameEntry game) => Paused is { } p && string.Equals(p.GameKey, game.Key, StringComparison.OrdinalIgnoreCase);

    // The anti-cheat answer is kept per game: the folder walk runs once.
    public string? AntiCheatOf(GameEntry game)
    {
        lock (antiCheat)
            if (antiCheat.TryGetValue(game.Key, out var known)) return known;
        string? found = null;
        try { found = AntiCheatScan.Detect(freezer.GameFiles(game)); }
        catch (Exception ex) { log?.Invoke(ex); }
        lock (antiCheat) antiCheat[game.Key] = found;
        return found;
    }

    public PauseCheck Check(GameEntry game)
    {
        var bad = Verdict(game) == false;
        if (AntiCheatOf(game) is { } ac) return new(PauseBlock.AntiCheat, ac, bad);
        if (AntiCheatScan.IsOnlineOnly(game)) return new(PauseBlock.OnlineOnly, null, bad);
        if (Paused is { } p && !string.Equals(p.GameKey, game.Key, StringComparison.OrdinalIgnoreCase)) return new(PauseBlock.AnotherPaused, null, bad);
        return new(PauseBlock.None, null, bad);
    }

    public FreezeResult Pause(GameEntry game, DateTimeOffset now)
    {
        if (!Check(game).CanPause) return FreezeResult.Failed;
        if (IsPaused(game)) return FreezeResult.Ok;
        IReadOnlyList<FrozenProcess> processes = [.. freezer.GameProcesses(game)]; // a copy: the record keeps what was frozen
        if (processes.Count == 0) return FreezeResult.NotRunning;
        // "Guardar jogo": the windows go away first (a frozen window cannot hide itself), then the game freezes.
        IReadOnlyList<long> windows = [];
        try { windows = freezer.HideWindows(processes); } catch (Exception ex) { log?.Invoke(ex); }
        var result = freezer.Suspend(processes);
        if (result != FreezeResult.Ok)
        {
            try { freezer.ShowWindows(windows); } catch (Exception ex) { log?.Invoke(ex); }
            return result;
        }
        long? freed = null;
        try { freed = freezer.TrimMemory(processes); } catch (Exception ex) { log?.Invoke(ex); }
        long? memory = null; var main = 0;
        try
        {
            memory = freezer.MemoryBytes(processes);
            long most = -1;
            foreach (var p in processes)
                if (freezer.MemoryBytes([p]) is { } bytes && bytes > most) { most = bytes; main = p.Pid; }
        }
        catch (Exception ex) { log?.Invoke(ex); }
        Data.Paused = new(game.Key, game.Name, now, processes, memory, main, windows, freed);
        Save();
        return FreezeResult.Ok;
    }

    // Lets the paused game run again, shows its windows and brings it to the front. False when it is gone (PC restarted,
    // closed outside) or Windows refused to let it run: then nothing is lost, the game stays kept and the screen says so.
    public bool Continue(bool focus = true)
    {
        if (Paused is not { } p) return false;
        var alive = p.Processes.Where(freezer.Alive).ToList();
        if (alive.Count == 0 || !GameAlive(p)) { Data.Paused = null; Save(); if (alive.Count > 0) freezer.Resume(alive); return false; }
        if (!freezer.Resume(alive)) return false;
        Data.Paused = null;
        Save();
        try { freezer.ShowWindows(p.Windows ?? []); } catch (Exception ex) { log?.Invoke(ex); }
        if (focus) freezer.Focus(alive);
        return true;
    }

    // Closes the kept game. Anything not saved in the game is lost (the screen says so before). A frozen game killed
    // outright looks like a crash (its crash reporter opens), so it runs again, still hidden, and is asked to close the
    // way Alt+F4 does; only when it does not close in time is it ended.
    public void Close() => _ = CloseAsync();

    public async Task CloseAsync(TimeSpan? wait = null)
    {
        if (Paused is not { } p) return;
        var alive = p.Processes.Where(freezer.Alive).ToList();
        Data.Paused = null;
        Save();
        if (alive.Count == 0) return;
        freezer.Resume(alive);
        var main = alive.Where(x => x.Pid == p.MainPid).ToList();
        if (main.Count == 0) main = alive;
        freezer.RequestClose(main);
        var until = DateTime.UtcNow + (wait ?? TimeSpan.FromSeconds(10));
        while (DateTime.UtcNow < until && main.Any(freezer.Alive)) await Task.Delay(250).ConfigureAwait(false);
        var left = alive.Where(freezer.Alive).ToList();
        if (left.Count > 0) freezer.Terminate(left);
    }

    // While a kept game is alive, a shutdown or restart would lose its scene: Lotus asks Windows to wait and says why.
    public bool BlocksShutdown => Paused is { } p && GameAlive(p);

    // Is the game itself still there? A frozen process cannot close on its own, so without a known main process (older
    // data) any one of them gone means the game was closed from outside.
    public bool GameAlive(PausedGame p) => p.MainPid > 0 && p.Processes.Any(x => x.Pid == p.MainPid)
        ? p.Processes.Where(x => x.Pid == p.MainPid).Any(freezer.Alive)
        : p.Processes.All(freezer.Alive);

    // Checked at start and with each game check: keep the pause only while the game itself is still there. When it is
    // gone, the helpers left frozen (launcher, crash handler) run again so they can close on their own.
    public PausedGame? Recover()
    {
        if (Paused is { } p && !GameAlive(p))
        {
            var left = p.Processes.Where(freezer.Alive).ToList();
            Data.Paused = null; Save();
            if (left.Count > 0)
                try { freezer.Resume(left); } catch (Exception ex) { log?.Invoke(ex); }
        }
        return Paused;
    }

    public bool? Verdict(GameEntry game) => Data.Verdicts.TryGetValue(game.Key, out var v) ? v == "good" : null;
    public void SetVerdict(GameEntry game, bool cameBackWell)
    {
        Data.Verdicts[game.Key] = cameBackWell ? "good" : "bad";
        Save();
    }

    private QuickResumeData LoadSafe()
    {
        try { return store.Load(); }
        catch (Exception ex) { log?.Invoke(ex); return new QuickResumeData(); }
    }
    private void Save()
    {
        try { store.Save(Data); }
        catch (Exception ex) { log?.Invoke(ex); }
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public static string Gigabytes(long bytes, System.Globalization.CultureInfo culture) => (bytes / 1073741824.0).ToString("0.0", culture);
}
