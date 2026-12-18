using System.Runtime.Versioning;
using System.Text.Json;
using Lotus.Core.Display;
using Lotus.Infrastructure.Display;

namespace Lotus.Infrastructure.TvStream;

// While the TV plays, the PC's own monitor goes dark without touching the picture the TV receives. Sunshine captures
// the desktop before the monitor's brightness and the graphics card's color curve are applied, so Lotus lowers
// those two (monitor brightness through DDC/CI when the monitor allows it, otherwise the card's gamma ramp at 25 %).
// The state before is kept on disk: if Lotus closes during the stream, the next start puts the monitor back.
[SupportedOSPlatform("windows")]
public sealed class TvDimmer(IDisplayCalibration displays, string? backupFile = null)
{
    private readonly string file = backupFile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "TvStream", "monitor-before-tv.json");
    private static readonly JsonSerializerOptions Json = new() { IncludeFields = true };

    public bool Dimmed => File.Exists(file);

    public bool Dim()
    {
        if (Dimmed) return true;
        var screen = displays.Displays().FirstOrDefault(d => d.CanAdjust);
        if (screen is null) return false;
        var target = screen.Brightness is { } b
            ? screen with { Brightness = b.At(0) }
            : screen.Ramp is { } ramp ? screen with { Ramp = Scaled(ramp, 0.25) } : null;
        if (target is null) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, JsonSerializer.Serialize(screen, Json));
        if (displays.TryApply(screen, target)) return true;
        File.Delete(file);
        return false;
    }

    public bool Restore()
    {
        if (!Dimmed) return true;
        try
        {
            var before = JsonSerializer.Deserialize<CalibrationState>(File.ReadAllText(file), Json);
            if (before is null || !before.Valid) { File.Delete(file); return false; }
            if (displays.Read(before.Identity) is not { } now) return false;
            if (now.Same(before, 256) || displays.TryApply(now, before)) { File.Delete(file); return true; }
            return false;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            Serilog.Log.Warning(ex, "TV dimmer restore");
            return false;
        }
    }

    // The same curve, lower: every step times share (Windows keeps the ramp's shape valid).
    internal static ushort[] Scaled(ushort[] ramp, double share) => [.. ramp.Select(v => (ushort)Math.Round(v * share))];
}
