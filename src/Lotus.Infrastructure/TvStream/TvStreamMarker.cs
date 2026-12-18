using System.Diagnostics;

namespace Lotus.Infrastructure.TvStream;

// "The TV is playing now": written when Sunshine runs Lotus's start command and removed by its end command. A Lotus
// that starts during a stream (or was closed when it began) reads it, so it knows the player has only the controller.
// A file left by a Sunshine that stopped mid-stream counts only while Sunshine runs.
public static class TvStreamMarker
{
    private static string File => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "TvStream", "streaming");

    public static void Set()
    {
        try { Directory.CreateDirectory(Path.GetDirectoryName(File)!); System.IO.File.WriteAllText(File, DateTimeOffset.Now.ToString("O")); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
    public static void Clear()
    {
        try { System.IO.File.Delete(File); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
    }
    public static bool Active
    {
        get
        {
            if (!System.IO.File.Exists(File)) return false;
            var ps = Process.GetProcessesByName("sunshine");
            try { if (ps.Length > 0) return true; } finally { foreach (var p in ps) p.Dispose(); }
            Clear();
            return false;
        }
    }
}
