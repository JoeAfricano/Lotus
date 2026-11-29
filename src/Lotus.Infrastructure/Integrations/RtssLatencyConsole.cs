using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Lotus.Infrastructure.Benchmark;

namespace Lotus.Infrastructure.Integrations;

// PC Latency on the Neon card. RivaTuner's PresentMon 2.3.1 has no PC latency, so its provider is pointed (ConsolePath, the one line
// changed) at a small Lotus console that runs the official PresentMon 2.6.0. Only the elevated helper writes here, after the player's
// UAC "yes"; the original line comes back when the latency line is turned off.
[SupportedOSPlatform("windows")]
public static partial class RtssLatencyConsole
{
    // The provider reads the version from the file name: "PresentMon-<major>.<minor>.<patch>".
    public const string ConsoleName = "PresentMon-2.6.0-Lotus.exe", CoreName = "PresentMon-2.6.0-LotusCore.exe", BackupName = "PresentMonDataProvider.cfg.original";
    private const string Config = "PresentMonDataProvider.cfg", Resource = "LotusLatencyConsole.exe";
    public static string DefaultPluginDir => Path.Combine(RtssInstall.Dir, "Plugins", "Client", "PresentMonDataProvider");
    [GeneratedRegex(@"(?m)^(?<key>[ \t]*ConsolePath[ \t]*=[ \t]*)(?<value>[^\r\n]*)")] private static partial Regex ConsoleLine();

    public static string? ActiveConsole(string pluginDir)
    {
        try { return ConsoleLine().Match(Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(pluginDir, Config)))) is { Success: true } m ? m.Groups["value"].Value.Trim() : null; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
    public static bool Installed(string pluginDir) => string.Equals(ActiveConsole(pluginDir), ConsoleName, StringComparison.OrdinalIgnoreCase)
        && File.Exists(Path.Combine(pluginDir, ConsoleName)) && File.Exists(Path.Combine(pluginDir, CoreName));

    public static byte[] ConsoleBytes()
    {
        using var stream = typeof(RtssLatencyConsole).Assembly.GetManifestResourceStream(Resource) ?? throw new InvalidOperationException("Embedded console missing.");
        using var copy = new MemoryStream(); stream.CopyTo(copy); return copy.ToArray();
    }

    // The bytes that were checked are the bytes written: the player's folder is never trusted by the elevated helper.
    public static void Install(string pluginDir, string backups, byte[] presentMon, string digest = PresentMonCaptureProvider.Digest)
    {
        if (!Convert.ToHexString(SHA256.HashData(presentMon)).Equals(digest, StringComparison.Ordinal)) throw new InvalidDataException("PresentMon integrity check failed.");
        var path = Path.Combine(pluginDir, Config);
        var text = Encoding.Latin1.GetString(File.ReadAllBytes(path));
        var line = ConsoleLine().Match(text);
        if (!line.Success) throw new InvalidDataException("ConsolePath not found."); // an unknown RivaTuner: nothing is touched
        WriteIfDifferent(Path.Combine(pluginDir, CoreName), presentMon);
        WriteIfDifferent(Path.Combine(pluginDir, ConsoleName), ConsoleBytes());
        if (line.Groups["value"].Value.Trim().Equals(ConsoleName, StringComparison.OrdinalIgnoreCase)) return;
        Directory.CreateDirectory(backups);
        File.Copy(path, Path.Combine(backups, BackupName), true); // what is in use now, not ours
        WriteAtomic(path, Encoding.Latin1.GetBytes(SetConsole(text, ConsoleName)));
    }

    // Puts back only the ConsolePath the player had; any other line changed since (by the player or RivaTuner) stays.
    public static bool Remove(string pluginDir, string backups)
    {
        var path = Path.Combine(pluginDir, Config); var backup = Path.Combine(backups, BackupName);
        if (string.Equals(ActiveConsole(pluginDir), ConsoleName, StringComparison.OrdinalIgnoreCase))
        {
            if (ConsoleLine().Match(File.Exists(backup) ? Encoding.Latin1.GetString(File.ReadAllBytes(backup)) : "") is not { Success: true } original) return false;
            WriteAtomic(path, Encoding.Latin1.GetBytes(SetConsole(Encoding.Latin1.GetString(File.ReadAllBytes(path)), original.Groups["value"].Value)));
        }
        DeleteFiles(pluginDir); // RivaTuner may still be starting one of them again: the helper calls this once more after reopening it
        try { File.Delete(backup); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        return true;
    }

    // Lotus's two files, when RivaTuner no longer uses them. A console that was just stopped takes a moment to let its file go
    // (seen on 28/11/2026: both were left behind when the game had just closed). False = something is still there.
    public static bool DeleteFiles(string pluginDir, int tries = 10)
    {
        if (string.Equals(ActiveConsole(pluginDir), ConsoleName, StringComparison.OrdinalIgnoreCase)) return false;
        var files = new[] { Path.Combine(pluginDir, ConsoleName), Path.Combine(pluginDir, CoreName) };
        for (var i = 0; ; i++)
        {
            foreach (var file in files) try { File.Delete(file); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            if (!files.Any(File.Exists)) return true;
            if (i + 1 >= tries) return false;
            Thread.Sleep(300);
        }
    }

    public static string SetConsole(string text, string value) => ConsoleLine().Replace(text, m => m.Groups["key"].Value + value, 1);
    private static void WriteIfDifferent(string path, byte[] bytes)
    {
        if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes)) return;
        WriteAtomic(path, bytes);
    }
    private static void WriteAtomic(string path, byte[] bytes) { var temp = path + ".lotus"; File.WriteAllBytes(temp, bytes); File.Move(temp, path, true); }

    // PresentMon 2.6.0 from its official GitHub release (MIT), once, checked by SHA-256. False = not available.
    public static async Task<bool> EnsurePresentMonAsync(string? path = null, Func<Task<byte[]>>? download = null, string digest = PresentMonCaptureProvider.Digest)
    {
        path ??= PresentMonCaptureProvider.ToolPath;
        try
        {
            if (File.Exists(path) && Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(path))).Equals(digest, StringComparison.Ordinal)) return true;
            byte[] bytes;
            if (download is not null) bytes = await download();
            else
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 8 << 20 };
                bytes = await http.GetByteArrayAsync($"https://github.com/GameTechDev/PresentMon/releases/download/v{PresentMonCaptureProvider.Version}/PresentMon-{PresentMonCaptureProvider.Version}-x64.exe");
            }
            if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(digest, StringComparison.Ordinal)) return false;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            WriteAtomic(path, bytes);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or UnauthorizedAccessException) { return false; }
    }
}