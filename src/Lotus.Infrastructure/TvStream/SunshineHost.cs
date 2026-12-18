using System.Diagnostics;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lotus.Core.TvStream;
using Lotus.Infrastructure.Backup;
using Microsoft.Win32;

namespace Lotus.Infrastructure.TvStream;

// Sunshine on this PC, for "Jogar na TV" (Modo Lotus). Lotus talks to Sunshine only through its own local settings page
// (https://localhost:47990, the same API its web page uses), with a login Lotus creates and keeps in Windows' vault.
// Installing is the only step that needs administrator (Windows Installer asks once). Downloads come only from
// Sunshine's official GitHub releases and must match GitHub's SHA-256 of the file.
[SupportedOSPlatform("windows")]
public sealed class SunshineHost : IDisposable
{
    public static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Sunshine");
    public static string Exe => Path.Combine(Dir, "sunshine.exe");
    private const string Api = "https://localhost:47990";

    private readonly ITokenVault vault;
    private readonly string data;               // %LOCALAPPDATA%\Lotus\TvStream
    private readonly HttpClient github;
    private readonly HttpClient local;
    private readonly Serilog.ILogger log;

    public SunshineHost(ITokenVault vault, Serilog.ILogger log, string? dataDir = null)
    {
        this.vault = vault; this.log = log;
        data = dataDir ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lotus", "TvStream");
        github = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        github.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("Lotus", "1.0"));
        github.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        // Sunshine signs its page with its own certificate. Only this PC's Sunshine is accepted: the address is fixed to
        // localhost, and when Sunshine's certificate file is readable the server must present exactly that certificate.
        var handler = new HttpClientHandler { ServerCertificateCustomValidationCallback = (request, cert, _, _) => request.RequestUri?.IsLoopback == true && cert is not null && MatchesSunshineCert(cert) };
        local = new HttpClient(handler) { BaseAddress = new Uri(Api), Timeout = TimeSpan.FromSeconds(8) };
    }

    // ---------------- State ----------------
    public TvHostState State()
    {
        var installed = File.Exists(Exe);
        string? version = null;
        if (installed) try { version = FileVersionInfo.GetVersionInfo(Exe).ProductVersion; } catch (Exception) { }
        var (wired, band, mbps, address) = NetworkNow();
        return new(installed, version, installed && Running(), Login() is not null, File.Exists(Marker), wired, band, mbps, address);
    }
    private string Marker => Path.Combine(data, "installed-by-lotus");
    private static bool Running()
    {
        try { var p = Process.GetProcessesByName("sunshine"); foreach (var x in p) x.Dispose(); return p.Length > 0; }
        catch (Exception) { return false; }
    }

    // The PC's link to the router: cable or Wi-Fi (and the Wi-Fi band, from "netsh wlan show interfaces").
    public static (bool Wired, string? Band, long Mbps, string? Address) NetworkNow()
    {
        try
        {
            var up = NetworkInterface.GetAllNetworkInterfaces()
                .Where(n => n.OperationalStatus == OperationalStatus.Up && n.GetIPProperties().GatewayAddresses.Any(g => !g.Address.Equals(System.Net.IPAddress.Any)))
                .ToList();
            static string? Ip(NetworkInterface n) => n.GetIPProperties().UnicastAddresses.FirstOrDefault(a => a.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork)?.Address.ToString();
            if (up.FirstOrDefault(n => n.NetworkInterfaceType is NetworkInterfaceType.Ethernet or NetworkInterfaceType.GigabitEthernet) is { } cable) return (true, null, cable.Speed / 1_000_000, Ip(cable));
            return (false, WifiBand(), 0, up.Select(Ip).FirstOrDefault(a => a is not null));
        }
        catch (Exception) { return (false, null, 0, null); }
    }
    private static string? WifiBand()
    {
        try
        {
            using var p = Process.Start(new ProcessStartInfo("netsh.exe", "wlan show interfaces") { RedirectStandardOutput = true, UseShellExecute = false, CreateNoWindow = true, StandardOutputEncoding = Encoding.UTF8 });
            if (p is null) return null;
            var text = p.StandardOutput.ReadToEnd(); p.WaitForExit(3000);
            // "Banda : 5 GHz" / "Band : 2.4 GHz" (Windows 11); older builds only show "Channel"/"Canal".
            foreach (var line in text.Split('\n'))
            {
                var t = line.Trim();
                var colon = t.IndexOf(':');
                if (colon < 0) continue;
                var key = t[..colon].Trim(); var value = t[(colon + 1)..].Trim();
                if (key is "Band" or "Banda") return value.Replace(',', '.').Split(' ')[0];
                if ((key is "Channel" or "Canal") && int.TryParse(value, out var ch)) return ch <= 14 ? "2.4" : "5";
            }
        }
        catch (Exception) { }
        return null;
    }

    // ---------------- Install (one UAC, Windows Installer) ----------------
    public async Task<SunshineInstaller?> LatestAsync(CancellationToken token)
    {
        var json = await github.GetStringAsync($"https://api.github.com/repos/{TvStreamPlan.Repository}/releases/latest", token);
        return TvStreamPlan.PickInstaller(json);
    }

    // Download → SHA-256 check → msiexec (UAC). True when Sunshine is on the PC afterwards.
    public async Task<bool> InstallAsync(SunshineInstaller installer, IProgress<double> progress, CancellationToken token)
    {
        Directory.CreateDirectory(data);
        var file = Path.Combine(data, installer.FileName);
        using (var response = await github.GetAsync(installer.Url, HttpCompletionOption.ResponseHeadersRead, token))
        {
            response.EnsureSuccessStatusCode();
            if (response.RequestMessage?.RequestUri is { } final && !Trusted(final)) throw new InvalidOperationException("Untrusted download address");
            var total = response.Content.Headers.ContentLength ?? installer.Size;
            await using var input = await response.Content.ReadAsStreamAsync(token);
            await using var output = File.Create(file);
            var buffer = new byte[81920]; long done = 0; int read;
            while ((read = await input.ReadAsync(buffer, token)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), token);
                done += read;
                if (total > 0) progress.Report(Math.Min(1, done / (double)total));
            }
        }
        string actual;
        await using (var check = File.OpenRead(file)) actual = Convert.ToHexString(await SHA256.HashDataAsync(check, token));
        if (!actual.Equals(installer.Sha256, StringComparison.OrdinalIgnoreCase))
        {
            File.Delete(file);
            log.Warning("Sunshine installer SHA-256 mismatch ({Actual} vs {Expected})", actual, installer.Sha256);
            return false;
        }
        var code = await RunMsiAsync(["/i", file, "/quiet", "/norestart"]);
        try { File.Delete(file); } catch (IOException) { }
        log.Information("Sunshine {Version} install finished with {Code}", installer.Version, code);
        if (code is not (0 or 3010) || !File.Exists(Exe)) return false;
        File.WriteAllText(Marker, installer.Version);
        return true;
    }

    // Removes Sunshine with Windows Installer (UAC). Only offered when Lotus installed it.
    public async Task<bool> UninstallAsync()
    {
        if (ProductCode() is not { } code) return false;
        var exit = await RunMsiAsync(["/x", code, "/quiet", "/norestart"]);
        if (exit is not (0 or 3010)) return false;
        vault.Clear();
        try { File.Delete(Marker); } catch (IOException) { }
        return !File.Exists(Exe);
    }

    private static Task<int> RunMsiAsync(string[] args) => Task.Run(() =>
    {
        var info = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "msiexec.exe")) { UseShellExecute = true, Verb = "runas" };
        foreach (var a in args) info.ArgumentList.Add(a);
        try { using var p = Process.Start(info)!; p.WaitForExit(); return p.ExitCode; }
        catch (System.ComponentModel.Win32Exception) { return 1223; } // UAC declined
    });

    private static string? ProductCode()
    {
        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            using var root = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view).OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall");
            if (root is null) continue;
            foreach (var name in root.GetSubKeyNames())
            {
                using var k = root.OpenSubKey(name);
                if (k?.GetValue("DisplayName") is string d && d.StartsWith("Sunshine", StringComparison.OrdinalIgnoreCase) && name.StartsWith('{') && name.EndsWith('}')) return name;
            }
        }
        return null;
    }

    private static bool Trusted(Uri u) => u.Scheme == Uri.UriSchemeHttps && (u.Host.Equals("github.com", StringComparison.OrdinalIgnoreCase)
        || u.Host.EndsWith(".githubusercontent.com", StringComparison.OrdinalIgnoreCase));

    // ---------------- Setup through Sunshine's own API (no administrator) ----------------
    private (string User, string Password)? Login()
    {
        var v = vault.Read();
        if (v is null) return null;
        var parts = v.Split('\n', 2);
        return parts.Length == 2 ? (parts[0], parts[1]) : null;
    }

    // Creates Lotus's login (only when Sunshine has none yet), then writes Lotus's settings and the "Lotus" app.
    // Returns null when done, or the reason: "login" (Sunshine already has a login Lotus doesn't know), "offline", "failed".
    public async Task<string?> ConfigureAsync(string lotusExe, CancellationToken token, string? extraArgument = null)
    {
        if (!await WaitOnlineAsync(token)) return "offline";
        if (Login() is null)
        {
            var user = TvStreamPlan.NewUser(); var password = TvStreamPlan.NewPassword();
            var body = new JsonObject { ["newUsername"] = user, ["newPassword"] = password, ["confirmNewPassword"] = password };
            using var r = await Send(HttpMethod.Post, "/api/password", body, token);
            if (!r.IsSuccessStatusCode || !await StatusOk(r)) return "login"; // someone already set one (by hand)
            vault.Write(user + "\n" + password);
        }
        try
        {
            // Settings: the whole file is written back by Sunshine, so the current values go with Lotus's.
            var current = JsonNode.Parse(await Get("/api/config", token)) as JsonObject ?? [];
            Directory.CreateDirectory(data);
            var backup = Path.Combine(data, "sunshine-config.original.json");
            if (!File.Exists(backup)) await File.WriteAllTextAsync(backup, current.ToJsonString(), token);
            using (var r = await Send(HttpMethod.Post, "/api/config", TvStreamPlan.MergeSettings(current, lotusExe, extraArgument), token)) if (!r.IsSuccessStatusCode) return "failed";
            // The "Lotus" app: opens Modo Lotus, so the TV shows it right away.
            var apps = JsonNode.Parse(await Get("/api/apps", token))?["apps"] as JsonArray ?? [];
            var app = TvStreamPlan.LotusApp(lotusExe, TvStreamPlan.IndexOfLotusApp(apps), extraArgument, Cover(lotusExe));
            using (var r = await Send(HttpMethod.Post, "/api/apps", app, token)) if (!r.IsSuccessStatusCode) return "failed";
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or IOException)
        {
            log.Warning(ex, "Sunshine setup");
            return "failed";
        }
        await RestartAsync(token); // settings apply when Sunshine starts again
        return null;
    }

    private async Task RestartAsync(CancellationToken token)
    {
        try { using (await Send(HttpMethod.Post, "/api/restart", new JsonObject(), token)) { } }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { } // the answer may never come: it is restarting
        await Task.Delay(1500, token);
        await WaitOnlineAsync(token);
    }

    // Keeps the "Lotus" app up to date (path after an update, the end-of-stream command). Apps need no restart, so a
    // stream in progress is never cut.
    // allowRestart: no TV is playing now, so Sunshine may restart to take newer Lotus settings (after a Lotus update).
    public async Task<bool> EnsureAppAsync(string lotusExe, string? extraArgument, CancellationToken token, bool allowRestart = false)
    {
        try
        {
            if (allowRestart && JsonNode.Parse(await Get("/api/config", token)) is JsonObject current && !TvStreamPlan.HasSettings(current, lotusExe, extraArgument))
            {
                using (var c = await Send(HttpMethod.Post, "/api/config", TvStreamPlan.MergeSettings(current, lotusExe, extraArgument), token))
                    log.Information("Sunshine settings updated ({Status})", (int)c.StatusCode);
                await RestartAsync(token);
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException) { log.Debug(ex, "Sunshine settings check"); return false; }
        // Right after a restart Sunshine can answer one call and drop the next: the app step is tried a few times.
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                var apps = JsonNode.Parse(await Get("/api/apps", token))?["apps"] as JsonArray ?? [];
                var index = TvStreamPlan.IndexOfLotusApp(apps);
                var wanted = TvStreamPlan.LotusApp(lotusExe, index, extraArgument, Cover(lotusExe));
                if (index >= 0 && apps[index] is JsonObject have && have["cmd"]?.ToString() == wanted["cmd"]!.ToString()
                    && have["prep-cmd"]?.ToJsonString() == wanted["prep-cmd"]!.ToJsonString() && (have["image-path"]?.ToString() ?? "") == wanted["image-path"]!.ToString()) return true;
                using var r = await Send(HttpMethod.Post, "/api/apps", wanted, token);
                log.Information("Sunshine Lotus app updated ({Status})", (int)r.StatusCode);
                return r.IsSuccessStatusCode;
            }
            catch (Exception ex) when (attempt < 3 && ex is HttpRequestException or TaskCanceledException && !token.IsCancellationRequested)
            {
                await Task.Delay(2000, token);
                await WaitOnlineAsync(token, 10);
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or InvalidOperationException) { log.Warning(ex, "Sunshine app check"); return false; }
        }
    }

    // Undo: Sunshine's settings as they were before Lotus, and no "Lotus" app. Sunshine itself stays (uninstall is separate).
    public async Task<bool> UndoAsync(CancellationToken token)
    {
        try
        {
            var backup = Path.Combine(data, "sunshine-config.original.json");
            if (File.Exists(backup) && JsonNode.Parse(await File.ReadAllTextAsync(backup, token)) is JsonObject original)
            {
                using var r = await Send(HttpMethod.Post, "/api/config", TvStreamPlan.Clean(original), token);
                if (!r.IsSuccessStatusCode) return false;
            }
            var apps = JsonNode.Parse(await Get("/api/apps", token))?["apps"] as JsonArray ?? [];
            if (TvStreamPlan.IndexOfLotusApp(apps) is var i and >= 0)
                using (await Send(HttpMethod.Delete, $"/api/apps/{i}", null, token)) { }
            File.Delete(backup);
            await RestartAsync(token);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or IOException) { log.Warning(ex, "Sunshine undo"); return false; }
    }

    private static string? Cover(string lotusExe) => TvStreamPlan.CoverPath(lotusExe) is var p && File.Exists(p) ? p : null;

    public async Task<bool> WaitOnlineAsync(CancellationToken token, int seconds = 25)
    {
        for (var i = 0; i < seconds; i++)
        {
            try { using var r = await local.GetAsync("/api/configLocale", token); if (r.IsSuccessStatusCode) return true; }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { }
            await Task.Delay(1000, token);
        }
        return false;
    }

    // ---------------- Pairing ----------------
    // TVs waiting for their PIN (Moonlight shows a 4-digit PIN after the player picks this PC).
    public async Task<IReadOnlyList<(string Id, string Name)>> PendingAsync(CancellationToken token)
    {
        try
        {
            using var doc = JsonDocument.Parse(await Get("/api/pin", token));
            if (!doc.RootElement.TryGetProperty("pairings", out var list)) return [];
            return [.. list.EnumerateArray().Select(p => (p.GetProperty("id").GetString() ?? "", p.TryGetProperty("name", out var n) ? n.GetString() ?? "" : ""))];
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException or KeyNotFoundException or InvalidOperationException) { return []; }
    }

    public async Task<bool> PairAsync(string pairingId, string pin, string name, CancellationToken token)
    {
        if (!TvStreamPlan.ValidPin(pin)) return false;
        var body = new JsonObject { ["pairing_id"] = pairingId, ["pin"] = pin, ["name"] = name };
        try
        {
            using var r = await Send(HttpMethod.Post, "/api/pin", body, token);
            return r.IsSuccessStatusCode && await StatusOk(r);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { log.Warning(ex, "Sunshine pairing"); return false; }
    }

    public async Task<IReadOnlyList<TvDevice>> DevicesAsync(CancellationToken token)
    {
        try { return TvStreamPlan.ParseDevices(await Get("/api/clients/list", token)); }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException) { return []; }
    }

    public async Task<bool> ForgetAsync(string uuid, CancellationToken token)
    {
        try { using var r = await Send(HttpMethod.Post, "/api/clients/unpair", new JsonObject { ["uuid"] = uuid }, token); return r.IsSuccessStatusCode; }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException) { return false; }
    }

    // Controller from the TV: Sunshine needs a virtual controller driver on the PC (ViGEmBus or its own virtualhid).
    public async Task<bool?> ControllerReadyAsync(CancellationToken token)
    {
        try
        {
            using var doc = JsonDocument.Parse(await Get("/api/virtual-input/status", token));
            bool Installed(string key) => doc.RootElement.TryGetProperty(key, out var d) && d.TryGetProperty("installed", out var i) && i.ValueKind == JsonValueKind.True;
            return Installed("vigembus") || Installed("virtualhid");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException) { return null; }
    }

    // ---------------- HTTP ----------------
    private async Task<string> Get(string path, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        Authorize(request);
        using var r = await local.SendAsync(request, token);
        r.EnsureSuccessStatusCode();
        return await r.Content.ReadAsStringAsync(token);
    }
    // Every call carries the login (Sunshine checks it on each one). No Origin header: Sunshine treats it as a local tool, not a web page.
    private Task<HttpResponseMessage> Send(HttpMethod method, string path, JsonNode? body, CancellationToken token)
    {
        var request = new HttpRequestMessage(method, path) { Content = body is null ? null : Json(body) };
        Authorize(request);
        return local.SendAsync(request, token);
    }
    private void Authorize(HttpRequestMessage request)
    {
        if (Login() is { } l) request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(l.User + ":" + l.Password)));
    }
    private static StringContent Json(JsonNode body)
    {
        var c = new StringContent(body.ToJsonString(), Encoding.UTF8);
        c.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        return c;
    }
    private static async Task<bool> StatusOk(HttpResponseMessage r)
    {
        try { using var doc = JsonDocument.Parse(await r.Content.ReadAsStringAsync()); return doc.RootElement.TryGetProperty("status", out var s) && s.ValueKind == JsonValueKind.True; }
        catch (JsonException) { return false; }
    }

    private static bool MatchesSunshineCert(System.Security.Cryptography.X509Certificates.X509Certificate2 cert)
    {
        var file = Path.Combine(Dir, "config", "credentials", "cacert.pem");
        try
        {
            if (!File.Exists(file)) return true; // not readable by this account: localhost only is still enforced
            using var expected = System.Security.Cryptography.X509Certificates.X509Certificate2.CreateFromPem(File.ReadAllText(file));
            return expected.RawData.AsSpan().SequenceEqual(cert.RawData);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return true; }
        catch (CryptographicException) { return false; }
    }

    public void Dispose() { github.Dispose(); local.Dispose(); }
}
