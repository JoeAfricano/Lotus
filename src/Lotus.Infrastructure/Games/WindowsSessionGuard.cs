using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace Lotus.Infrastructure.Games;

// "Guardar jogo" and Windows shutting down or waking up, seen from Lotus's own window:
// - while a game is kept, a shutdown or restart is held with a reason Windows shows ("<Jogo> está guardado..."); the
//   player can still pick "Desligar mesmo assim" there. Nothing is blocked when no game is kept.
// - the PC waking from hibernation or sleep is reported, so the big screen can open on the kept game.
// - "Desligar guardando" hibernates (SetSuspendState): Windows saves everything open to the disk, no admin needed.
[SupportedOSPlatform("windows")]
public sealed class WindowsSessionGuard : IDisposable
{
    private const uint WmQueryEndSession = 0x0011, WmPowerBroadcast = 0x0218;
    private const nint PbtResumeSuspend = 0x7, PbtResumeAutomatic = 0x12;
    private readonly IntPtr hwnd;
    private readonly SubclassProc proc; // kept alive for as long as the window is subclassed
    private readonly Func<string?> reason;
    private bool blocking, disposed;
    private DateTime lastWake;
    public event EventHandler? Woke;

    public WindowsSessionGuard(IntPtr window, Func<string?> reason)
    {
        hwnd = window; this.reason = reason;
        proc = WndProc;
        if (!SetWindowSubclass(hwnd, proc, 0x4C4F54, IntPtr.Zero)) throw new InvalidOperationException("Window subclass failed");
    }

    public static bool HibernateAvailable
    {
        get { try { return IsPwrHibernateAllowed(); } catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { return false; } }
    }

    // True when Windows accepted the request; the PC then hibernates and this returns after it wakes.
    public static bool Hibernate() => HibernateAvailable && SetSuspendState(true, false, false);

    // Called when the kept game changes: the reason is set or cleared right away (not only at shutdown time).
    public void Update()
    {
        if (disposed) return;
        var text = reason();
        try
        {
            if (text is { Length: > 0 }) { ShutdownBlockReasonCreate(hwnd, text); blocking = true; }
            else if (blocking) { ShutdownBlockReasonDestroy(hwnd); blocking = false; }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
    }

    private IntPtr WndProc(IntPtr h, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data)
    {
        if (message == WmQueryEndSession && reason() is { Length: > 0 } text)
        {
            ShutdownBlockReasonCreate(hwnd, text); blocking = true;
            return IntPtr.Zero; // FALSE: Windows lists Lotus with the reason and lets the player decide
        }
        if (message == WmPowerBroadcast && wParam is PbtResumeSuspend or PbtResumeAutomatic && DateTime.UtcNow - lastWake > TimeSpan.FromSeconds(5))
        {
            lastWake = DateTime.UtcNow; // both resume messages arrive after one wake
            Woke?.Invoke(this, EventArgs.Empty);
        }
        return DefSubclassProc(h, message, wParam, lParam);
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { if (blocking) ShutdownBlockReasonDestroy(hwnd); RemoveWindowSubclass(hwnd, proc, 0x4C4F54); }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException) { }
    }

    private delegate IntPtr SubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam, IntPtr id, IntPtr data);
    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(IntPtr hwnd, SubclassProc proc, nint id, IntPtr data);
    [DllImport("comctl32.dll")] private static extern bool RemoveWindowSubclass(IntPtr hwnd, SubclassProc proc, nint id);
    [DllImport("comctl32.dll")] private static extern IntPtr DefSubclassProc(IntPtr hwnd, uint message, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool ShutdownBlockReasonCreate(IntPtr hwnd, string reason);
    [DllImport("user32.dll")] private static extern bool ShutdownBlockReasonDestroy(IntPtr hwnd);
    [DllImport("powrprof.dll")] private static extern bool IsPwrHibernateAllowed();
    [DllImport("powrprof.dll")] private static extern bool SetSuspendState(bool hibernate, bool force, bool disableWakeEvents);
}
