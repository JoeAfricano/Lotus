using System.Runtime.InteropServices;
using Lotus.Core.Games;

namespace Lotus.Infrastructure.Games;

// Is this window the one the player is looking at? Read only, cheap enough for every controller read.
public static class WindowPlacement
{
    public static WindowPlace Of(IntPtr hwnd)
    {
        if (!Mine(GetForegroundWindow(), hwnd)) return WindowPlace.Behind;
        if (!GetWindowRect(hwnd, out var r)) return WindowPlace.Front;
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        // Covered = something else at the middle and at the four quarter points (a windowed game counts, a small notice does not).
        foreach (var (x, y) in new[] { (2, 2), (1, 1), (3, 1), (1, 3), (3, 3) })
        {
            var top = WindowFromPoint(new Point { X = r.Left + w * x / 4, Y = r.Top + h * y / 4 });
            if (top == IntPtr.Zero || Mine(top, hwnd)) return WindowPlace.Front;
        }
        return WindowPlace.Covered;
    }

    // Who is drawn over the middle of this window (0 = nobody known).
    public static int PidOver(IntPtr hwnd)
    {
        if (!GetWindowRect(hwnd, out var r)) return 0;
        GetWindowThreadProcessId(WindowFromPoint(new Point { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 }), out var pid);
        return (int)pid;
    }

    private static bool Mine(IntPtr window, IntPtr hwnd) => window == hwnd || (window != IntPtr.Zero && GetAncestor(window, RootOwner) == hwnd); // its children and pop-ups too

    private const uint RootOwner = 3;
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(Point point);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Rect rect);
}
