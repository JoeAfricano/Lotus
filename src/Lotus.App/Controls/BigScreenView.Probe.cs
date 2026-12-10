using System.Diagnostics;
using System.Globalization;
using Microsoft.UI.Xaml.Media;

namespace Lotus.App.Controls;

// A frame-timing probe for development only: off unless the LOTUS_FRAME_PROBE environment variable names a file. F9 starts
// and stops it; each stop appends one line (page, frames, frames over 33 ms, worst frame, 95th percentile) to that file.
// It counts the UI thread's frames (CompositionTarget.Rendering), which is where a hitch while navigating comes from.
public sealed partial class BigScreenView
{
    private static readonly string? ProbeFile = Environment.GetEnvironmentVariable("LOTUS_FRAME_PROBE");
    private readonly List<double> probeFrames = [];
    private readonly Stopwatch probeClock = new();
    private bool probing;

    private bool ToggleProbe()
    {
        if (ProbeFile is not { Length: > 0 }) return false;
        if (!probing)
        {
            probeFrames.Clear(); probeLast = 0; probeClock.Restart(); probing = true;
            CompositionTarget.Rendering += ProbeFrame;
            return true;
        }
        CompositionTarget.Rendering -= ProbeFrame;
        probing = false;
        var total = probeClock.Elapsed.TotalSeconds;
        var sorted = probeFrames.OrderBy(x => x).ToList();
        var p95 = sorted.Count > 0 ? sorted[(int)Math.Min(sorted.Count - 1, sorted.Count * 0.95)] : 0;
        var line = string.Format(CultureInfo.InvariantCulture, "{0:yyyy-MM-dd HH:mm:ss} page={1} seconds={2:0.0} frames={3} over33={4} over50={5} worst={6:0.0} p95={7:0.0} workingMB={8}",
            DateTime.Now, page, total, sorted.Count, sorted.Count(x => x > 33.4), sorted.Count(x => x > 50), sorted.LastOrDefault(), p95, Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024));
        try { File.AppendAllText(ProbeFile, line + Environment.NewLine); } catch (IOException) { }
        return true;
    }

    // One line per action run (a click, a tab), so a scripted mouse test can count which clicks worked.
    private static void ProbeNote(string what)
    {
        if (ProbeFile is not { Length: > 0 }) return;
        try { File.AppendAllText(ProbeFile, string.Format(CultureInfo.InvariantCulture, "{0:HH:mm:ss.fff} action {1}{2}", DateTime.Now, what, Environment.NewLine)); } catch (IOException) { }
    }

    private double probeLast;
    private void ProbeFrame(object? sender, object e)
    {
        var now = probeClock.Elapsed.TotalMilliseconds;
        if (probeFrames.Count > 0 || probeLast > 0) probeFrames.Add(now - probeLast);
        probeLast = now;
    }
}
