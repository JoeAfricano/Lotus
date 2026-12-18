using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.Json;
using Lotus.Core.Display;

namespace Lotus.Infrastructure.TvStream;

// While a game plays on the TV, the PC's own monitor goes dark without touching the picture the TV receives: Sunshine
// captures the desktop before the graphics card applies its color curve (gamma ramp), so Lotus lowers that curve.
// Only the card's curve is used, never the monitor's own brightness: DDC/CI answers late or not at all on many monitors
// (José's Samsung stopped answering after the first dim of a session, 18/12/2026), the curve is immediate and local.
// Windows refuses curves that are too dark, so the darkest one it accepts is used. Games in fullscreen can reset the
// curve: Keep() puts it back. The curve before is kept on disk, so a Lotus that closes mid-stream restores it next time.
[SupportedOSPlatform("windows")]
public sealed class TvDimmer(IDisplayCalibration displays, string? backupFile = null)
{
    private readonly string folder = Path.GetDirectoryName(backupFile ?? DefaultFile)!;
    private readonly string file = backupFile ?? DefaultFile;
    private static string DefaultFile => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "TvStream", "gamma-before-tv.json");
    private string Legacy => Path.Combine(folder, "monitor-before-tv.json"); // DDC/CI backup of the first version
    private static readonly double[] Shares = [0.2, 0.3, 0.4, 0.5];
    private ushort[]? applied;

    public bool Dimmed => File.Exists(file);

    public bool Dim()
    {
        if (Dimmed) return Keep();
        var before = Read();
        if (before is null) return false;
        Directory.CreateDirectory(folder);
        File.WriteAllText(file, JsonSerializer.Serialize(before));
        foreach (var share in Shares)
        {
            var ramp = Scaled(before, share);
            if (Write(ramp) && Read() is { } now && Close(now, ramp)) { applied = ramp; Serilog.Log.Information("TV stream: PC monitor curve at {Share:P0}", share); return true; }
        }
        Write(before);
        File.Delete(file);
        return false;
    }

    // A game or the driver put the normal curve back while the TV still plays: dark again (cheap: one read).
    public bool Keep()
    {
        if (!Dimmed) return false;
        if (applied is null)
        {
            if (Saved() is not { } before) return false;
            foreach (var share in Shares) { var ramp = Scaled(before, share); if (Write(ramp) && Read() is { } now && Close(now, ramp)) { applied = ramp; return true; } }
            return false;
        }
        if (Read() is { } current && Close(current, applied)) return true;
        var ok = Write(applied);
        Serilog.Log.Information("TV stream: PC monitor curve was replaced; dark again {Ok}", ok);
        return ok;
    }

    public bool Restore()
    {
        var ok = true;
        if (File.Exists(Legacy)) ok &= RestoreLegacy();
        if (!Dimmed) return ok;
        if (Saved() is not { } before) { File.Delete(file); return false; }
        if (!Write(before)) return false;
        File.Delete(file); applied = null;
        return ok;
    }

    private ushort[]? Saved()
    {
        try { return JsonSerializer.Deserialize<ushort[]>(File.ReadAllText(file)) is { Length: 768 } r ? r : null; }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { Serilog.Log.Warning(ex, "TV dimmer backup"); return null; }
    }

    private bool RestoreLegacy()
    {
        try
        {
            var json = new JsonSerializerOptions { IncludeFields = true };
            var before = JsonSerializer.Deserialize<CalibrationState>(File.ReadAllText(Legacy), json);
            if (before is null || !before.Valid) { File.Delete(Legacy); return false; }
            if (displays.Read(before.Identity) is not { } now) return false;
            if (now.Same(before, 256) || displays.TryApply(now, before)) { File.Delete(Legacy); return true; }
            return false;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { Serilog.Log.Warning(ex, "TV dimmer restore"); return false; }
    }

    // The same curve, lower: every step times share (the shape stays valid for Windows).
    internal static ushort[] Scaled(ushort[] ramp, double share) => [.. ramp.Select(v => (ushort)Math.Round(v * share))];
    private static bool Close(ushort[] a, ushort[] b)
    {
        for (var i = 0; i < a.Length; i++) if (Math.Abs(a[i] - b[i]) > 512) return false;
        return true;
    }

    // The primary screen's curve (the screen Sunshine streams and the player sees).
    private static ushort[]? Read()
    {
        var dc = GetDC(IntPtr.Zero); if (dc == IntPtr.Zero) return null;
        try { var ramp = new ushort[768]; return GetDeviceGammaRamp(dc, ramp) ? ramp : null; }
        finally { ReleaseDC(IntPtr.Zero, dc); }
    }
    private static bool Write(ushort[] ramp)
    {
        var dc = GetDC(IntPtr.Zero); if (dc == IntPtr.Zero) return false;
        try { return SetDeviceGammaRamp(dc, ramp); }
        finally { ReleaseDC(IntPtr.Zero, dc); }
    }
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);
    [DllImport("gdi32.dll")] private static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] ramp);
}
