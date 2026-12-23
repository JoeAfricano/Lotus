using System.Text.Json;
using Lotus.Core;
using Serilog;

namespace Lotus.Infrastructure;

public sealed class JsonPreferencesStore(string path, ILogger logger) : IPreferencesStore
{
    private const int MaxBytes = 262_144;
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };
    // The last complete copy (.bak) answers when the file is damaged; the damaged file is set aside, so the next save
    // cannot push it over that good copy.
    public PreferencesLoadResult Load()
    {
        var (value, reason, damaged) = Read(path);
        if (value is not null || reason == "Missing" && !File.Exists(path + ".bak")) return new(value ?? new(), reason);
        logger.Warning("Preferences file not usable {ReasonCode}", reason);
        if (Read(path + ".bak").Value is not { } previous) return new(new(), reason);
        if (damaged) SetAside.Damaged(path);
        logger.Information("Preferences recovered from the previous copy");
        return new(previous, "Recovered");
    }

    // Damaged: the content itself is bad. A file that is only locked right now is not, and stays where it is.
    private (InterfacePreferences? Value, string Reason, bool Damaged) Read(string file)
    {
        try
        {
            if (!File.Exists(file)) return (null, "Missing", false);
            using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (stream.Length > MaxBytes) return (null, "Oversized", true);
            var value = JsonSerializer.Deserialize<InterfacePreferences>(stream);
            if (value is null || value.SchemaVersion != 1) return (null, "UnsupportedSchema", true);
            return (value.Normalize(), value == value.Normalize() ? "Loaded" : "Normalized", false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            logger.Warning(ex, "Preferences load failed {ReasonCode}", "InvalidOrUnavailable");
            return (null, "InvalidOrUnavailable", ex is JsonException);
        }
    }
    public bool TrySave(InterfacePreferences preferences)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, preferences.Normalize(), Options);
                if (stream.Length > MaxBytes) throw new IOException("Preferences exceed the supported size; previous file preserved.");
                stream.Flush(flushToDisk: true);
            }
            // A failed replacement never truncates the last complete settings file.
            if (File.Exists(path)) File.Replace(temporary, path, path + ".bak");
            else File.Move(temporary, path);
            logger.Information("Preferences saved {Language} {Theme}", preferences.Language, preferences.Theme);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.Warning(ex, "Preferences save failed");
            return false;
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { logger.Warning(ex, "Preferences temporary cleanup failed"); }
        }
    }
}
