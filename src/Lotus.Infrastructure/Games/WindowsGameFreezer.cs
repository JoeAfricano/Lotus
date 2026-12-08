using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Lotus.Core.Games;

namespace Lotus.Infrastructure.Games;

// "Pausa rápida" on Windows: freezes every process running from the game's folder (NtSuspendProcess, the same thing
// Resource Monitor's "Suspend process" does) and lets them run again (NtResumeProcess). Runs as the player (asInvoker):
// a game started as administrator cannot be frozen and reports AccessDenied. Nothing is written to disk.
[SupportedOSPlatform("windows")]
public sealed class WindowsGameFreezer : IGameFreezer
{
    private const int MaxFiles = 25000, MaxDepth = 5;

    public IReadOnlyList<FrozenProcess> GameProcesses(GameEntry game)
    {
        var dir = GameDir(game);
        if (dir is null) return [];
        var list = new List<FrozenProcess>();
        var buffer = new StringBuilder(1024);
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                if (p.Id <= 4 || p.Id == Environment.ProcessId) continue;
                var handle = OpenProcess(QueryLimited, false, p.Id);
                if (handle == IntPtr.Zero) continue;
                try
                {
                    buffer.Clear(); var size = buffer.Capacity;
                    if (!QueryFullProcessImageName(handle, 0, buffer, ref size)) continue;
                    var path = buffer.ToString();
                    if (!path.StartsWith(dir, StringComparison.OrdinalIgnoreCase) || GameProcessRules.AlwaysOn(path)) continue;
                    if (GameProcessRules.Role(path) == ProcessRole.CrashReporter) continue;
                    if (StartTime(handle) is { } start) list.Add(new(p.Id, start));
                }
                finally { CloseHandle(handle); }
            }
        }
        return list;
    }

    public IReadOnlyList<string> GameFiles(GameEntry game)
    {
        var dir = GameDir(game);
        if (dir is null || !Directory.Exists(dir)) return [];
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = MaxDepth, AttributesToSkip = FileAttributes.ReparsePoint };
        try { return [.. Directory.EnumerateFileSystemEntries(dir, "*", options).Take(MaxFiles).Select(f => f[dir.Length..])]; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return []; }
    }

    public bool Alive(FrozenProcess process)
    {
        var handle = OpenProcess(QueryLimited, false, process.Pid);
        if (handle == IntPtr.Zero) return false;
        try { return StartTime(handle) == process.StartTime && GetExitCodeProcess(handle, out var code) && code == StillActive; }
        finally { CloseHandle(handle); }
    }

    public FreezeResult Suspend(IReadOnlyList<FrozenProcess> processes)
    {
        var done = new List<FrozenProcess>();
        foreach (var p in processes)
        {
            var r = Act(p, suspend: true);
            if (r == FreezeResult.Ok) { done.Add(p); continue; }
            if (r == FreezeResult.NotRunning) continue; // closed meanwhile (helper)
            foreach (var d in done) Act(d, suspend: false); // all or nothing
            return r;
        }
        return done.Count > 0 ? FreezeResult.Ok : FreezeResult.NotRunning;
    }

    public bool Resume(IReadOnlyList<FrozenProcess> processes)
    {
        var ok = true;
        foreach (var p in processes) ok &= Act(p, suspend: false) is FreezeResult.Ok or FreezeResult.NotRunning;
        return ok;
    }

    private FreezeResult Act(FrozenProcess p, bool suspend)
    {
        var handle = OpenProcess(SuspendResume | QueryLimited, false, p.Pid);
        if (handle == IntPtr.Zero) return Marshal.GetLastWin32Error() == AccessDeniedError ? FreezeResult.AccessDenied : FreezeResult.NotRunning;
        try
        {
            if (StartTime(handle) != p.StartTime) return FreezeResult.NotRunning; // id recycled
            var status = suspend ? NtSuspendProcess(handle) : NtResumeProcess(handle);
            return status == 0 ? FreezeResult.Ok : FreezeResult.Failed;
        }
        finally { CloseHandle(handle); }
    }

    public long? MemoryBytes(IReadOnlyList<FrozenProcess> processes)
    {
        long total = 0; var any = false;
        foreach (var p in processes)
        {
            var handle = OpenProcess(QueryLimited, false, p.Pid);
            if (handle == IntPtr.Zero) continue;
            try
            {
                var counters = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
                if (GetProcessMemoryInfo(handle, ref counters, counters.Size)) { total += (long)counters.PrivateUsage; any = true; }
            }
            finally { CloseHandle(handle); }
        }
        return any ? total : null;
    }

    public bool Focus(IReadOnlyList<FrozenProcess> processes) => FocusWindowOf([.. processes.Select(p => p.Pid)]);

    public void Terminate(IReadOnlyList<FrozenProcess> processes)
    {
        foreach (var p in processes)
        {
            var handle = OpenProcess(Terminate_ | QueryLimited, false, p.Pid);
            if (handle == IntPtr.Zero) continue;
            try { if (StartTime(handle) == p.StartTime) TerminateProcess(handle, 1); }
            finally { CloseHandle(handle); }
        }
    }

    // The game's own top-level windows (shown or hidden) get WM_CLOSE, as Alt+F4 sends: the game closes the way it normally does.
    public void RequestClose(IReadOnlyList<FrozenProcess> processes)
    {
        var pids = processes.Select(p => p.Pid).ToHashSet();
        var list = new List<IntPtr>();
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pids.Contains((int)pid) && GetWindow(hwnd, GwOwner) == IntPtr.Zero) list.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        foreach (var w in list) PostMessage(w, WmClose, IntPtr.Zero, IntPtr.Zero);
    }
    // "Guardar jogo": the game's visible top-level windows are hidden (taskbar too) before it freezes. A window answers
    // on its own thread, so the hide is asked without waiting and checked for up to ~0.6 s.
    public IReadOnlyList<long> HideWindows(IReadOnlyList<FrozenProcess> processes)
    {
        var pids = processes.Select(p => p.Pid).ToHashSet();
        var list = new List<IntPtr>();
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pids.Contains((int)pid) && IsWindowVisible(hwnd) && GetWindow(hwnd, GwOwner) == IntPtr.Zero) list.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        foreach (var w in list) ShowWindowAsync(w, SwHide);
        for (var i = 0; i < 12 && list.Any(IsWindowVisible); i++) Thread.Sleep(50);
        return [.. list.Select(w => (long)w)];
    }

    public void ShowWindows(IReadOnlyList<long> windows)
    {
        foreach (var w in windows.Select(w => (IntPtr)w).Where(IsWindow)) ShowWindowAsync(w, SwShow);
        for (var i = 0; i < 12 && windows.Select(w => (IntPtr)w).Where(IsWindow).Any(w => !IsWindowVisible(w)); i++) Thread.Sleep(50);
    }

    // Each process's working set goes to the page file (EmptyWorkingSet), measured before and after.
    public long? TrimMemory(IReadOnlyList<FrozenProcess> processes)
    {
        long freed = 0; var any = false;
        foreach (var p in processes)
        {
            var handle = OpenProcess(QueryInformation | QueryLimited | SetQuota, false, p.Pid);
            if (handle == IntPtr.Zero) continue;
            try
            {
                if (StartTime(handle) != p.StartTime) continue;
                var before = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
                if (!GetProcessMemoryInfo(handle, ref before, before.Size) || !EmptyWorkingSet(handle)) continue;
                var after = new MemoryCounters { Size = (uint)Marshal.SizeOf<MemoryCounters>() };
                if (!GetProcessMemoryInfo(handle, ref after, after.Size)) continue;
                freed += Math.Max(0, (long)before.WorkingSetSize - (long)after.WorkingSetSize); any = true;
            }
            finally { CloseHandle(handle); }
        }
        return any ? freed : null;
    }

    // Largest visible top-level window of the processes, restored and brought to the front.
    public static bool FocusWindowOf(IReadOnlyCollection<int> pids)
    {
        IntPtr best = IntPtr.Zero; long bestArea = -1;
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var pid);
            if (!pids.Contains((int)pid) || !IsWindowVisible(hwnd) || GetWindow(hwnd, GwOwner) != IntPtr.Zero) return true;
            GetWindowRect(hwnd, out var r);
            long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
            if (area > bestArea) { bestArea = area; best = hwnd; }
            return true;
        }, IntPtr.Zero);
        return best != IntPtr.Zero && Bring(best);
    }

    // Windows only lets the foreground process hand the focus over; attaching to the current foreground thread for a
    // moment makes the hand-over work when Lotus is not (or no longer) the active window.
    public static bool Bring(IntPtr hwnd)
    {
        if (IsIconic(hwnd)) ShowWindow(hwnd, SwRestore);
        var foreground = GetForegroundWindow();
        var current = GetCurrentThreadId();
        var other = foreground == IntPtr.Zero ? 0 : GetWindowThreadProcessId(foreground, out _);
        var attached = other != 0 && other != current && AttachThreadInput(current, other, true);
        try { BringWindowToTop(hwnd); return SetForegroundWindow(hwnd); }
        finally { if (attached) AttachThreadInput(current, other, false); }
    }

    private static string? GameDir(GameEntry game)
    {
        if (game.InstallDir is not { Length: > 3 } d) return null;
        var dir = Path.GetFullPath(d).TrimEnd('\\') + "\\";
        return GameProcessRules.TooBroad(dir) ? null : dir;
    }

    private static long? StartTime(IntPtr handle) => GetProcessTimes(handle, out var created, out _, out _, out _) ? created : null;

    private const uint QueryLimited = 0x1000, QueryInformation = 0x0400, SetQuota = 0x0100, SuspendResume = 0x0800, Terminate_ = 0x0001, StillActive = 259;
    private const int AccessDeniedError = 5, SwRestore = 9, SwHide = 0, SwShow = 5;
    [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr hwnd, int command);
    [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hwnd, uint message, IntPtr w, IntPtr l);
    private const uint WmClose = 0x0010;
    [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("kernel32.dll", EntryPoint = "K32EmptyWorkingSet")] private static extern bool EmptyWorkingSet(IntPtr process);
    private const uint GwOwner = 4;
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryCounters
    {
        public uint Size, PageFaultCount;
        public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage, QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage, PrivateUsage;
    }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr param);

    [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr process);
    [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr process);
    [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder name, ref int size);
    [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
    [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr process, out uint code);
    [DllImport("kernel32.dll")] private static extern bool TerminateProcess(IntPtr process, uint code);
    [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll", EntryPoint = "K32GetProcessMemoryInfo")] private static extern bool GetProcessMemoryInfo(IntPtr process, ref MemoryCounters counters, uint size);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr param);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int command);
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool BringWindowToTop(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint attach, uint to, bool on);
}

// %LOCALAPPDATA%\Lotus\quick-resume.json — the paused game (so a Lotus restart can still continue it) and how each game
// came back. Written atomically like the other stores.
public sealed class JsonQuickResumeStore(string? path = null) : IQuickResumeStore
{
    private readonly string file = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "quick-resume.json");

    public QuickResumeData Load()
    {
        foreach (var candidate in new[] { file, file + ".bak" })
        {
            if (!File.Exists(candidate)) continue;
            try
            {
                if (JsonSerializer.Deserialize(File.ReadAllText(candidate), QuickResumeJson.Default.QuickResumeData) is { } d)
                {
                    d.Verdicts = new(d.Verdicts ?? [], StringComparer.OrdinalIgnoreCase);
                    return d;
                }
            }
            catch (JsonException) { }
        }
        return new QuickResumeData();
    }

    public void Save(QuickResumeData data)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var tmp = file + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(data, QuickResumeJson.Default.QuickResumeData));
        if (File.Exists(file)) File.Replace(tmp, file, file + ".bak");
        else File.Move(tmp, file);
    }
}

[JsonSourceGenerationOptions(WriteIndented = true)]
[JsonSerializable(typeof(QuickResumeData))]
internal sealed partial class QuickResumeJson : JsonSerializerContext { }

// The first connected Xbox-style controller (XInput: Xbox pads, and most others through Steam Input or the dongle).
// Empty slots are probed at most every 2 s: XInput can stall on a missing pad.
[SupportedOSPlatform("windows")]
public sealed class XInputPad
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Gamepad { public ushort Buttons; public byte LeftTrigger, RightTrigger; public short ThumbLX, ThumbLY, ThumbRX, ThumbRY; }
    [StructLayout(LayoutKind.Sequential)]
    private struct State { public uint Packet; public Gamepad Pad; }
    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] private static extern int GetState(int index, out State state);

    private int slot = -1;
    private long nextProbe;
    private bool unavailable;

    public PadState Read()
    {
        if (unavailable) return PadState.None;
        try
        {
            if (slot >= 0 && GetState(slot, out var s) == 0) return new(true, (PadButtons)s.Pad.Buttons, s.Pad.ThumbLX, s.Pad.ThumbLY);
            slot = -1;
            var now = Environment.TickCount64;
            if (now < nextProbe) return PadState.None;
            nextProbe = now + 2000;
            for (var i = 0; i < 4; i++)
                if (GetState(i, out var t) == 0) { slot = i; return new(true, (PadButtons)t.Pad.Buttons, t.Pad.ThumbLX, t.Pad.ThumbLY); }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { unavailable = true; }
        return PadState.None;
    }
}
