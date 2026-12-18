using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lotus.Core.TvStream;

// "Jogar na TV" (Modo Lotus): the PC streams to the TV with Sunshine (host, GPL-3, LizardByte) and the TV plays with
// Moonlight (free on Google Play). Lotus never ships either: it downloads Sunshine's official installer from GitHub,
// checks its SHA-256, and only after the player confirms. Everything Lotus writes is listed here and can be undone.
public enum TvStage
{
    NotInstalled,   // Sunshine is not on this PC
    NotConfigured,  // installed, but Lotus has no login for it (installed by hand, or before Lotus)
    Stopped,        // configured, but the Sunshine service is not answering
    Ready,          // configured and running: the TV can find this PC
}

public sealed record TvHostState(bool Installed, string? Version, bool Running, bool HasLogin, bool InstalledByLotus, bool Wired, string? WifiBand, long LinkMbps = 0, string? Address = null);

public sealed record TvDevice(string Name, string Id);

public sealed record SunshineInstaller(string Version, string Url, string FileName, long Size, string Sha256);

public static partial class TvStreamPlan
{
    public const string AppName = "Lotus";
    public const string LotusModeArgument = "--modo-lotus";
    public const string StreamEndArgument = "--tv-stream-end"; // Sunshine runs it when the TV stops playing (any app)
    public const string StreamBeginArgument = "--tv-stream-begin"; // Sunshine runs it when the TV starts playing (any app, also "Desktop")
    // Sunshine moved from LizardByte to its own organization on GitHub (the old address redirects). Both are official.
    public const string Repository = "SunshineStream/Sunshine";
    private static readonly string[] OfficialRepositories = [Repository, "LizardByte/Sunshine"];
    public const string ServiceName = "SunshineService";
    public const string MoonlightStore = "https://play.google.com/store/apps/details?id=com.limelight";

    // The settings Lotus writes to sunshine.conf (only these keys; the player's other lines stay as they are):
    // - the PC screen takes the refresh rate the TV asks for while it streams (not its resolution), and goes back after;
    //   a stream at the TV's own 60 Hz is what keeps it smooth (a 75 Hz PC on a 60 Hz TV repeats frames);
    // - HDR follows the TV; the settings page only opens on this PC (not on the home network).
    public static readonly IReadOnlyList<(string Key, string Value)> Settings =
    [
        ("dd_configuration_option", "ensure_active"),
        ("dd_resolution_option", "disabled"), // the PC keeps its resolution (Lotus and the desktop stay laid out); Sunshine scales the picture to the TV
        ("dd_refresh_rate_option", "auto"),
        ("dd_hdr_option", "auto"),
        ("origin_web_ui_allowed", "pc"),
        ("gamepad", "x360"), // Modo Lotus and most games read XInput; an emulated DualShock 4 (Sunshine's auto pick for some TVs) is invisible to it
    ];

    public static TvStage Stage(TvHostState s) =>
        !s.Installed ? TvStage.NotInstalled : !s.HasLogin ? TvStage.NotConfigured : !s.Running ? TvStage.Stopped : TvStage.Ready;

    // Sunshine's POST /api/config writes the whole file from what it receives: the current values (GET /api/config, minus
    // its status fields) go back with Lotus's on top. Empty values are dropped by Sunshine anyway.
    // lotusExe: also Sunshine's "global_prep_cmd", the commands it runs when any stream starts and ends, so Lotus knows the
    // TV is playing whatever app the player picked in Moonlight. The player's own global commands stay; only Lotus's
    // (recognised by its stream arguments) are replaced.
    public static JsonObject MergeSettings(JsonObject current, string? lotusExe = null, string? extra = null)
    {
        var next = Clean(current);
        foreach (var (k, v) in Settings) next[k] = v;
        if (lotusExe is { Length: > 0 }) next["global_prep_cmd"] = GlobalPrep(current["global_prep_cmd"]?.ToString(), lotusExe, extra);
        return next;
    }
    public static bool HasSettings(JsonObject current, string? lotusExe = null, string? extra = null) =>
        Settings.All(kv => current[kv.Key]?.ToString() == kv.Value) &&
        (lotusExe is not { Length: > 0 } || SameJson(current["global_prep_cmd"]?.ToString(), GlobalPrep(current["global_prep_cmd"]?.ToString(), lotusExe, extra)));

    public static string GlobalPrep(string? existing, string lotusExe, string? extra = null)
    {
        var list = new JsonArray();
        try
        {
            if (existing is { Length: > 0 } && JsonNode.Parse(existing) is JsonArray old)
                foreach (var item in old)
                    if (item is JsonObject o && !Ours(o)) list.Add(o.DeepClone());
        }
        catch (JsonException) { } // an unreadable value is Sunshine's to report; Lotus adds its own entry anyway
        var exe = "\"" + lotusExe.Replace("\"", "") + "\"";
        var dev = extra is "--dev-instance" ? " " + extra : "";
        list.Add(new JsonObject { ["do"] = exe + " " + StreamBeginArgument + dev, ["undo"] = exe + " " + StreamEndArgument + dev, ["elevated"] = false });
        return list.ToJsonString();
    }
    private static bool Ours(JsonObject o) =>
        (o["do"]?.ToString() ?? "").Contains(StreamBeginArgument, StringComparison.Ordinal) || (o["undo"]?.ToString() ?? "").Contains(StreamEndArgument, StringComparison.Ordinal);
    private static bool SameJson(string? a, string b)
    {
        try { return a is { Length: > 0 } && JsonNode.DeepEquals(JsonNode.Parse(a), JsonNode.Parse(b)); }
        catch (JsonException) { return false; }
    }
    public static JsonObject Clean(JsonObject current)
    {
        var next = new JsonObject();
        foreach (var (k, v) in current) if (k is not ("status" or "platform" or "version") && v is not null) next[k] = v.DeepClone();
        return next;
    }

    // The "Lotus" entry in Sunshine's app list (Moonlight shows it on the TV): opens Modo Lotus on the PC.
    // extra: "--dev-instance" when a development build sets it up (it must open itself, not the installed Lotus).
    // When the stream ends, Sunshine runs the "undo" command: Lotus brings the PC monitor back to its brightness.
    // The cover Moonlight shows for it (a PNG next to Lotus; Sunshine reads it and sends it to the TV).
    public static string CoverPath(string lotusExe) => Path.Combine(Path.GetDirectoryName(lotusExe) ?? "", "Assets", "Tv", "lotus-cover.png");
    public static JsonObject LotusApp(string lotusExe, int index, string? extra = null, string? cover = null)
    {
        var exe = "\"" + lotusExe.Replace("\"", "") + "\"";
        var dev = extra is "--dev-instance" ? " " + extra : "";
        return new()
        {
            ["name"] = AppName, ["index"] = index, ["cmd"] = exe + " " + LotusModeArgument + dev,
            ["output"] = "", ["exclude-global-prep-cmd"] = false, ["elevated"] = false, ["auto-detach"] = true, ["wait-all"] = false,
            ["exit-timeout"] = 5, ["prep-cmd"] = new JsonArray(new JsonObject { ["do"] = "", ["undo"] = exe + " " + StreamEndArgument + dev, ["elevated"] = false }),
            ["detached"] = new JsonArray(), ["image-path"] = cover ?? "",
        };
    }
    public static int IndexOfLotusApp(JsonArray apps)
    {
        for (var i = 0; i < apps.Count; i++)
            if (apps[i]?["name"] is JsonValue v && v.TryGetValue<string>(out var n) && n == AppName) return i;
        return -1;
    }

    // The PIN Moonlight shows on the TV: exactly four digits.
    public static bool ValidPin(string? pin) => pin is { Length: 4 } && pin.All(char.IsAsciiDigit);

    // Login Lotus creates for Sunshine's own settings page (kept in Windows' credential vault).
    public static string NewUser() => "lotus";
    public static string NewPassword()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz23456789";
        var bytes = System.Security.Cryptography.RandomNumberGenerator.GetBytes(24);
        return new string(bytes.Select(b => alphabet[b % alphabet.Length]).ToArray());
    }
    public static bool SafeCredential(string? s) => s is { Length: >= 4 and <= 64 } && SafeChars().IsMatch(s);
    [GeneratedRegex("^[A-Za-z0-9]+$")] private static partial Regex SafeChars();

    // The x64 Windows installer of the latest Sunshine release, with GitHub's own SHA-256 of the file ("digest").
    public static SunshineInstaller? PickInstaller(string releaseJson)
    {
        using var doc = JsonDocument.Parse(releaseJson);
        var r = doc.RootElement;
        if (r.TryGetProperty("draft", out var d) && d.GetBoolean()) return null;
        var tag = r.TryGetProperty("tag_name", out var t) ? t.GetString() ?? "" : "";
        foreach (var a in r.GetProperty("assets").EnumerateArray())
        {
            var name = a.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
            if (!name.Equals("Sunshine-Windows-AMD64-installer.msi", StringComparison.OrdinalIgnoreCase)) continue;
            var url = a.TryGetProperty("browser_download_url", out var u) ? u.GetString() : null;
            var digest = a.TryGetProperty("digest", out var dg) && dg.ValueKind == JsonValueKind.String ? dg.GetString() : null;
            if (url is null || !OfficialRepositories.Any(r => url.StartsWith("https://github.com/" + r + "/releases/download/", StringComparison.Ordinal))) return null;
            if (digest is null || !digest.StartsWith("sha256:", StringComparison.Ordinal) || digest.Length != 7 + 64) return null; // no hash, no download
            return new(tag.TrimStart('v'), url, name, a.TryGetProperty("size", out var s) ? s.GetInt64() : 0, digest[7..].ToUpperInvariant());
        }
        return null;
    }

    // GET /api/clients/list → { "named_certs": [ { "name", "uuid" } ] }
    public static IReadOnlyList<TvDevice> ParseDevices(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("named_certs", out var list) || list.ValueKind != JsonValueKind.Array) return [];
        return [.. list.EnumerateArray().Select(c => new TvDevice(
            c.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
            c.TryGetProperty("uuid", out var u) ? u.GetString() ?? "" : ""))];
    }

    // Network advice for the TV page: cable on the PC is best; on Wi-Fi, 5 GHz (or 6 GHz) is required for a clean picture.
    // Moonlight bitrate to suggest. Lotus can't see the TV's network, so the page shows one value for a TV on cable and
    // one for a TV on Wi-Fi. Many Android TVs have a 100 Mbps port, and the PC's own link may be 100 Mbps too, so a
    // cabled TV gets about 40 % of that (50 when the PC is on a faster link). A TV on Wi-Fi gets 20 (15 when even the
    // PC is on 2.4 GHz), since Wi-Fi drops show up as stutter long before the bitrate limit.
    public static int SuggestedBitrate(bool wired, long linkMbps, string? band, bool tvWired) => tvWired
        ? (!wired || linkMbps is > 0 and <= 100 ? 40 : 50)
        : !wired && band is { } b && b.StartsWith("2.4", StringComparison.Ordinal) ? 15 : 20;

    public enum NetAdvice { Wired, Wifi5, Wifi24, WifiUnknown }
    public static NetAdvice Network(bool wired, string? band) => wired ? NetAdvice.Wired
        : band is null ? NetAdvice.WifiUnknown
        : band.StartsWith("2.4", StringComparison.Ordinal) ? NetAdvice.Wifi24 : NetAdvice.Wifi5;
}
