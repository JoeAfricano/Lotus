using Lotus.Core.Games;

namespace Lotus.Core.Saves;

// ---------- Where saves live ----------
// Windows folders the rules use, resolved by the app (Saved Games and LocalLow have no .NET shortcut).
public interface IKnownFolders
{
    string? Get(string token);   // APPDATA, LOCALAPPDATA, LOCALLOW, USERPROFILE, DOCUMENTS, SAVEDGAMES, PUBLIC, PROGRAMDATA
    string? SteamPath();
}

// A known save location, matched by the store's own id (never by a game's name or its executable).
public sealed record SaveRule(string Store, string Id, string Template);

// Versioned catalog of save folders checked one by one. Short on purpose: only locations known to be right. Anything
// else uses the Steam Cloud folder of that game or a folder the player picks.
public static class SaveCatalog
{
    public const int Version = 1;
    public static readonly IReadOnlyList<SaveRule> Rules =
    [
        new(GameStores.Steam, "413150", @"{APPDATA}\StardewValley\Saves"),
        new(GameStores.Steam, "367520", @"{LOCALLOW}\Team Cherry\Hollow Knight"),
        new(GameStores.Steam, "105600", @"{DOCUMENTS}\My Games\Terraria"),
        new(GameStores.Steam, "292030", @"{DOCUMENTS}\The Witcher 3\gamesaves"),
        new(GameStores.Steam, "1091500", @"{SAVEDGAMES}\CD Projekt Red\Cyberpunk 2077"),
        new(GameStores.Steam, "1245620", @"{APPDATA}\EldenRing"),
        new(GameStores.Steam, "374320", @"{APPDATA}\DarkSoulsIII"),
        new(GameStores.Steam, "814380", @"{APPDATA}\Sekiro"),
        new(GameStores.Steam, "489830", @"{DOCUMENTS}\My Games\Skyrim Special Edition\Saves"),
        new(GameStores.Steam, "377160", @"{DOCUMENTS}\My Games\Fallout4\Saves"),
        new(GameStores.Steam, "1086940", @"{LOCALAPPDATA}\Larian Studios\Baldur's Gate 3\PlayerProfiles"),
        new(GameStores.Steam, "1174180", @"{DOCUMENTS}\Rockstar Games\Red Dead Redemption 2\Profiles"),
        new(GameStores.Steam, "271590", @"{DOCUMENTS}\Rockstar Games\GTA V\Profiles"),
        new(GameStores.Steam, "1593500", @"{SAVEDGAMES}\God of War"),
        new(GameStores.Steam, "1145360", @"{DOCUMENTS}\Saved Games\Hades"),
        new(GameStores.Steam, "504230", @"{INSTALL}\Saves"),
        new(GameStores.Steam, "990080", @"{LOCALAPPDATA}\Hogwarts Legacy\Saved\SaveGames"),
        new(GameStores.Steam, "1687950", @"{APPDATA}\SEGA\P5R\Steam"),
    ];
}

public enum SaveFindStatus { Found, NotFound, Unsupported }
public sealed record SaveCandidate(string Root, string Source, bool CloudSynced, long Bytes, int Files, DateTime? LastWriteUtc);
public sealed record SaveFind(SaveFindStatus Status, IReadOnlyList<SaveCandidate> Candidates, string? Reason = null);

public sealed class SaveDiscovery(IKnownFolders folders)
{
    public SaveFind Find(GameEntry game)
    {
        // Xbox / Game Pass: the connected-storage folder of the account that played last (see XboxSaves). Backed up as it is;
        // restored as a new generation of the saves, the way the game itself writes them.
        if (game.Store == GameStores.Xbox)
            return XboxSaveFolders.Find(folders.Get("LOCALAPPDATA"), game.Id) is { } wgs && Describe(wgs, Xbox, true) is { } x
                ? new(SaveFindStatus.Found, [x]) : new(SaveFindStatus.NotFound, []);
        var list = new List<SaveCandidate>();
        var steamCloud = game.Store == GameStores.Steam && SteamCloudFolders(game.Id).Any();
        foreach (var rule in SaveCatalog.Rules.Where(r => r.Store == game.Store && r.Id == game.Id))
            if (Resolve(rule.Template, game) is { } path && Describe(path, "catalog", steamCloud) is { } c) list.Add(c);
        // Then the Ludusavi manifest (thousands of games): same checks, plus the folder must be the game's own (never a
        // shared known folder) and of a save's size.
        if (list.Count == 0 && Manifest?.Find(game) is { } match)
            foreach (var template in match.Templates)
                if (ResolveManifest(template, game) is { } path && Describe(path, match.ByName ? SaveManifest.NameSource : SaveManifest.Source, steamCloud) is { } c
                    && c.Bytes <= ManifestMaxBytes && c.Files <= ManifestMaxFiles && list.All(x => !SamePath(x.Root, c.Root))) list.Add(c);
        if (game.Store == GameStores.Steam)
            foreach (var auto in SteamAutoCloudFolders(game))
                if (Describe(auto, "steamauto", true) is { } c && list.All(x => !SamePath(x.Root, c.Root))) list.Add(c);
        if (game.Store == GameStores.Steam)
            foreach (var remote in SteamCloudFolders(game.Id))
                if (Describe(remote, "steamcloud", true) is { } c && list.All(x => !SamePath(x.Root, c.Root))) list.Add(c);
        return list.Count > 0 ? new(SaveFindStatus.Found, list) : new(SaveFindStatus.NotFound, []);
    }

    // A folder the player picked: same checks (it must exist and hold files; links are not followed).
    public SaveCandidate? Manual(string folder) => Describe(folder, "manual", false);
    public const string Xbox = "xbox";
    public IKnownFolders Folders => folders;

    // Optional: the Ludusavi manifest, loaded by the app (null = only the short catalog above, Steam Cloud and the player's pick).
    public SaveManifest? Manifest { get; set; }
    public const long ManifestMaxBytes = 4L << 30; // a "save folder" bigger than this is the game or a shared folder, not saves
    public const int ManifestMaxFiles = 20000;

    // A manifest template: a file in it means its folder; the result must stay inside the base folder, below it.
    private string? ResolveManifest(string template, GameEntry game)
    {
        if (Resolve(template, game) is not { } path) return null;
        var token = template[..(template.IndexOf('}') + 1)].Trim('{', '}');
        var baseDir = token == "INSTALL" ? game.InstallDir : folders.Get(token);
        if (string.IsNullOrEmpty(baseDir)) return null;
        try
        {
            if (!Directory.Exists(path) && File.Exists(path)) path = Path.GetDirectoryName(path) ?? path;
            var full = Path.GetFullPath(path).TrimEnd('\\', '/');
            var root = Path.GetFullPath(baseDir).TrimEnd('\\', '/');
            if (!full.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) && !full.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            foreach (var known in new[] { "APPDATA", "LOCALAPPDATA", "LOCALLOW", "USERPROFILE", "DOCUMENTS", "SAVEDGAMES" })
                if (folders.Get(known) is { Length: > 0 } k && SamePath(k, full)) return null; // never a whole known folder
            return full;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { return null; }
    }

    private string? Resolve(string template, GameEntry game)
    {
        var path = template;
        foreach (var token in new[] { "APPDATA", "LOCALAPPDATA", "LOCALLOW", "USERPROFILE", "DOCUMENTS", "SAVEDGAMES", "PUBLIC", "PROGRAMDATA", "INSTALL" })
        {
            var marker = "{" + token + "}";
            if (!path.Contains(marker)) continue;
            var value = token == "INSTALL" ? game.InstallDir : folders.Get(token);
            if (string.IsNullOrEmpty(value)) return null;
            path = path.Replace(marker, value.TrimEnd('\\'));
        }
        return path;
    }

    // Steam Auto-Cloud: games that keep saves outside Steam (like Palworld in %LOCALAPPDATA%\Pal\Saved\SaveGames) are listed
    // in <Steam>\userdata\<account>\<appid>\remotecache.vdf, file by file, with the Windows folder each path starts from.
    // The save folder is the deepest folder all those files share. Only the player's folders are used, never a bare
    // known folder (Documents itself, AppData itself…), and the folder must exist and hold files.
    private static readonly Dictionary<string, string> SteamRoots = new()
    {
        ["1"] = "INSTALL", ["2"] = "DOCUMENTS", ["3"] = "LOCALAPPDATA", ["4"] = "APPDATA", ["9"] = "SAVEDGAMES", ["12"] = "LOCALLOW",
    };
    private IEnumerable<string> SteamAutoCloudFolders(GameEntry game)
    {
        if (!game.Id.All(char.IsAsciiDigit) || folders.SteamPath() is not { } steam) return [];
        var userdata = Path.Combine(steam, "userdata");
        var found = new List<string>();
        try
        {
            if (!Directory.Exists(userdata)) return [];
            foreach (var account in Directory.EnumerateDirectories(userdata).Where(d => Path.GetFileName(d).All(char.IsAsciiDigit)))
            {
                var cache = Path.Combine(account, game.Id, "remotecache.vdf");
                if (!File.Exists(cache)) continue;
                foreach (var (root, files) in ParseRemoteCache(File.ReadAllLines(cache)))
                {
                    if (!SteamRoots.TryGetValue(root, out var token)) continue;
                    var baseDir = token == "INSTALL" ? game.InstallDir : folders.Get(token);
                    if (string.IsNullOrEmpty(baseDir) || CommonFolder(files) is not { Length: > 0 } common) continue;
                    var full = Path.GetFullPath(Path.Combine(baseDir, common.Replace('/', '\\')));
                    var basePath = Path.GetFullPath(baseDir).TrimEnd('\\');
                    if (!full.StartsWith(basePath + "\\", StringComparison.OrdinalIgnoreCase)) continue; // never outside, never the base itself
                    if (found.All(f => !SamePath(f, full))) found.Add(full);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException) { }
        return found;
    }

    // remotecache.vdf: "path" { "root" "3" ... } blocks → file paths grouped by root.
    public static IReadOnlyDictionary<string, List<string>> ParseRemoteCache(IEnumerable<string> lines)
    {
        var result = new Dictionary<string, List<string>>();
        string? file = null; var depth = 0;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line == "{") { depth++; continue; }
            if (line == "}") { depth--; if (depth <= 1) file = null; continue; }
            var parts = line.Split('"', StringSplitOptions.RemoveEmptyEntries).Where(p => p.Trim().Length > 0).ToArray();
            if (depth == 1 && parts.Length == 1) file = parts[0];
            else if (depth == 2 && file is not null && parts.Length == 2 && parts[0] == "root")
            {
                if (!result.TryGetValue(parts[1], out var list)) result[parts[1]] = list = [];
                list.Add(file);
            }
        }
        return result;
    }

    // Deepest folder shared by every file ("Pal/Saved/SaveGames/7656…/A/Level.sav" + ".../B/Level.sav" → "Pal/Saved/SaveGames/7656…").
    public static string? CommonFolder(IReadOnlyList<string> files)
    {
        if (files.Count == 0) return null;
        var split = files.Select(f => f.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries)).ToList();
        if (split.Any(s => s.Contains("..") || s.Length < 2)) return null; // a file right in the base folder: too broad to back up
        var common = new List<string>();
        for (var i = 0; i < split.Min(s => s.Length - 1); i++)
        {
            var part = split[0][i];
            if (split.All(s => string.Equals(s[i], part, StringComparison.OrdinalIgnoreCase))) common.Add(part); else break;
        }
        return common.Count > 0 ? string.Join('/', common) : null;
    }

    // <Steam>\userdata\<account>\<appid>\remote, newest first (one per Steam account on this PC).
    private IEnumerable<string> SteamCloudFolders(string appId)
    {
        if (!appId.All(char.IsAsciiDigit) || folders.SteamPath() is not { } steam) yield break;
        var userdata = Path.Combine(steam, "userdata");
        if (!Directory.Exists(userdata)) yield break;
        IEnumerable<string> accounts;
        try { accounts = Directory.EnumerateDirectories(userdata).Where(d => Path.GetFileName(d).All(char.IsAsciiDigit)).ToList(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { yield break; }
        foreach (var remote in accounts.Select(a => Path.Combine(a, appId, "remote")).Where(Directory.Exists).OrderByDescending(Directory.GetLastWriteTimeUtc))
            yield return remote;
    }

    private static SaveCandidate? Describe(string path, string source, bool cloud)
    {
        try
        {
            var dir = new DirectoryInfo(path);
            if (!dir.Exists) return null;
            var scan = SaveVault.Scan(path);
            if (scan.Files.Count == 0) return null; // an empty folder is not "the save"
            var last = scan.Files.Max(f => f.File.LastWriteTimeUtc);
            return new(dir.FullName, source, cloud, scan.TotalBytes, scan.Files.Count, last);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException) { return null; }
    }
    private static bool SamePath(string a, string b) => string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);
}

// ---------- Choices per game ----------
public sealed record GameSaveSettings
{
    public bool Enabled { get; set; }
    public bool Auto { get; set; } = true;
    public string Root { get; set; } = "";
    public string Source { get; set; } = "";
    public bool CloudSynced { get; set; }
    public int Keep { get; set; } = 5;
    public string GameName { get; set; } = "";
    public string? Cover { get; set; } // the game's art, so it still shows after the game is uninstalled
    public DateTimeOffset? LastAttempt { get; set; }
    public string? LastFailure { get; set; } // null = last attempt worked
}
public sealed class SaveProtectionData
{
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public Dictionary<string, GameSaveSettings> Games { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}
public interface ISaveSettingsStore { SaveProtectionData Load(); void Save(SaveProtectionData data); }

public enum ProtectionState { Available, Active, Off, NotFound, Unsupported, Attention, Unavailable }

// Ties discovery, settings and the vault together. Every file operation runs off the UI thread; failures are recorded,
// never reported as success, and never stop anything else (diary, launch).
public sealed class SaveProtection
{
    private readonly ISaveSettingsStore store;
    private readonly Action<Exception> log;
    private SaveProtectionData data;
    private readonly HashSet<string> busy = new(StringComparer.OrdinalIgnoreCase);
    public SaveVault Vault { get; }
    public SaveDiscovery Discovery { get; }
    public event EventHandler<string>? Changed;
    public static readonly int[] KeepChoices = [3, 5, 10];

    public SaveProtection(ISaveSettingsStore store, SaveVault vault, SaveDiscovery discovery, Action<Exception> log)
    {
        this.store = store; this.log = log; Vault = vault; Discovery = discovery;
        try { data = store.Load(); data.Games = new(data.Games ?? [], StringComparer.OrdinalIgnoreCase); } catch (Exception ex) { log(ex); data = new(); }
    }

    public GameSaveSettings Get(string key) => data.Games.GetValueOrDefault(key) ?? new();
    public IReadOnlyList<string> Keys => [.. data.Games.Keys];
    public bool IsBusy(string key) => busy.Contains(key);
    private bool Put(string key, GameSaveSettings s)
    {
        var copy = new SaveProtectionData { Games = new(data.Games, StringComparer.OrdinalIgnoreCase) };
        copy.Games[key] = s;
        try { store.Save(copy); } catch (Exception ex) { log(ex); return false; }
        data = copy; Changed?.Invoke(this, key); return true;
    }

    public ProtectionState State(GameEntry game, SaveFind? find = null)
    {
        var s = Get(game.Key);
        if (Vault.RestoreInterrupted(game.Key)) return ProtectionState.Attention;
        if (s.Enabled)
        {
            if (!Directory.Exists(s.Root)) return ProtectionState.Unavailable;   // drive missing, folder moved…
            return s.LastFailure is null ? ProtectionState.Active : ProtectionState.Attention;
        }
        find ??= Discovery.Find(game);
        return find.Status switch
        {
            SaveFindStatus.Unsupported => ProtectionState.Unsupported,
            SaveFindStatus.NotFound => s.Root.Length > 0 ? ProtectionState.Off : ProtectionState.NotFound,
            _ => s.Root.Length > 0 ? ProtectionState.Off : ProtectionState.Available,
        };
    }

    // The player authorized this folder: a first snapshot is made and checked before protection counts as on.
    public async Task<SnapshotResult> EnableAsync(GameEntry game, SaveCandidate place, bool auto, int keep, CancellationToken token = default)
    {
        if (!busy.Add(game.Key)) return new(SnapshotStatus.Failed, null, SaveFailure.Cancelled, "busy");
        try
        {
            var result = await Vault.CreateAsync(game.Key, game.Name, place.Root, SnapshotManifest.Manual, keep, token);
            var ok = result.Status != SnapshotStatus.Failed && result.Manifest is { IsValid: true } m && Vault.Verify(game.Key, m.Id);
            Put(game.Key, new GameSaveSettings
            {
                Enabled = ok, Auto = auto, Root = place.Root, Source = place.Source, CloudSynced = place.CloudSynced, Keep = keep, GameName = game.Name, Cover = game.CoverPath ?? Get(game.Key).Cover,
                LastAttempt = DateTimeOffset.Now, LastFailure = ok ? null : result.Failure.ToString(),
            });
            return ok ? result : result with { Status = SnapshotStatus.Failed, Failure = result.Failure == SaveFailure.None ? SaveFailure.VerifyFailed : result.Failure };
        }
        finally { busy.Remove(game.Key); }
    }

    public void Disable(GameEntry game) => Put(game.Key, Get(game.Key) with { Enabled = false }); // backups stay; nothing is deleted
    public void SetAuto(GameEntry game, bool auto) => Put(game.Key, Get(game.Key) with { Auto = auto });
    public void SetKeep(GameEntry game, int keep) => Put(game.Key, Get(game.Key) with { Keep = KeepChoices.Contains(keep) ? keep : 5 });

    public async Task<SnapshotResult> BackupAsync(GameEntry game, string origin, CancellationToken token = default)
    {
        var s = Get(game.Key);
        if (!s.Enabled) return new(SnapshotStatus.Failed, null, SaveFailure.SourceMissing, "off");
        if (!busy.Add(game.Key)) return new(SnapshotStatus.Failed, null, SaveFailure.Cancelled, "busy"); // never two at once
        try
        {
            // Xbox: the folder follows the account that plays now (another Xbox account has another folder).
            if (s.Source == SaveDiscovery.Xbox && game.Store == GameStores.Xbox && XboxSaveFolders.Find(Discovery.Folders.Get("LOCALAPPDATA"), game.Id) is { } now
                && !string.Equals(now, s.Root, StringComparison.OrdinalIgnoreCase) && Put(game.Key, s with { Root = now })) s = Get(game.Key);
            SnapshotResult result;
            try { result = await Vault.CreateAsync(game.Key, game.Name, s.Root, origin, s.Keep, token); }
            catch (Exception ex) when (ex is not OperationCanceledException) { log(ex); result = new(SnapshotStatus.Failed, null, SaveFailure.Unreadable); }
            Put(game.Key, Get(game.Key) with { LastAttempt = DateTimeOffset.Now, LastFailure = result.Status == SnapshotStatus.Failed ? result.Failure.ToString() : null });
            return result;
        }
        finally { busy.Remove(game.Key); }
    }

    // After a session: wait for the files to settle, make sure the game is really closed, then back up (unchanged
    // saves make no new version). Null when nothing was attempted.
    public async Task<SnapshotResult?> AfterSessionAsync(GameEntry game, Func<bool> stillRunning, TimeSpan settle, CancellationToken token = default)
    {
        var s = Get(game.Key);
        var newXbox = IsUndecidedXbox(game);
        if (!newXbox && (!s.Enabled || !s.Auto)) return null;
        await Task.Delay(settle, token);
        if (stillRunning()) return null; // reopened, or a helper process is still writing: next session will do it
        return newXbox ? await AutoProtectXboxAsync(game, token) : await BackupAsync(game, SnapshotManifest.Auto, token);
    }

    // Xbox / Game Pass games are protected on their own, so the saves can go to Steam (or back to the Xbox) later even
    // after the game leaves the Game Pass. It only copies into Lotus's folder: nothing in the game or in Windows changes.
    // A game the player turned off (or pointed elsewhere) is never turned back on: only one Lotus never decided about.
    private bool IsUndecidedXbox(GameEntry game) => game.Store == GameStores.Xbox && Get(game.Key).Root.Length == 0;
    public async Task<SnapshotResult?> AutoProtectXboxAsync(GameEntry game, CancellationToken token = default)
    {
        if (!IsUndecidedXbox(game) || Discovery.Find(game) is not { Status: SaveFindStatus.Found } found) return null;
        return await EnableAsync(game, found.Candidates[0], auto: true, keep: 5, token);
    }
    // At start: the installed Xbox games that have saves and were never decided about, one at a time, never an open one.
    public async Task<int> AutoProtectXboxAsync(IEnumerable<GameEntry> installed, Func<GameEntry, bool> running, CancellationToken token = default)
    {
        var done = 0;
        foreach (var game in installed.Where(IsUndecidedXbox).ToList())
        {
            if (running(game)) continue;
            try { if (await AutoProtectXboxAsync(game, token) is { Status: not SnapshotStatus.Failed }) done++; }
            catch (Exception ex) when (ex is not OperationCanceledException) { log(ex); }
        }
        return done;
    }

    // The copy before this one, when the saves became much smaller since then (save lost, new game). Null = all normal.
    public SnapshotManifest? Shrunk(string key, SnapshotManifest now) =>
        Vault.List(key).FirstOrDefault(m => m.IsValid && m.Id != now.Id && m.Origin != SnapshotManifest.BeforeRestore && m.Created <= now.Created) is { } before
        && SaveRetention.LooksRestarted(now, before) ? before : null;

    public RestorePlan? PlanRestore(GameEntry game, string snapshotId, SaveIdMove? move = null) =>
        Get(game.Key) is { Root.Length: > 0 } s ? Vault.Plan(game.Key, snapshotId, move?.NewRoot ?? s.Root, move) : null;
    // The game now saves under another Steam id than the one in this backup (null = nothing to offer).
    public SaveIdMove? FindMove(GameEntry game, RestorePlan plan) => Get(game.Key) is { Root.Length: > 0 } s ? SaveIdMove.Find(plan.Snapshot, s.Root) : null;

    public async Task<RestoreResult> RestoreAsync(GameEntry game, string snapshotId, Func<bool> gameRunning, CancellationToken token = default, SaveIdMove? move = null, IReadOnlyCollection<string>? remove = null)
    {
        var s = Get(game.Key);
        if (s.Root.Length == 0) return new(false, SaveFailure.SourceMissing);
        if (!busy.Add(game.Key)) return new(false, SaveFailure.Cancelled, null, "busy");
        try
        {
            var result = await Vault.RestoreAsync(game.Key, game.Name, snapshotId, move?.NewRoot ?? s.Root, gameRunning, keepSafety: 3, token, move, remove);
            if (result.Restored && move?.NewRoot is { } now) Put(game.Key, Get(game.Key) with { Root = now }); // the next backups follow the game
            return result;
        }
        catch (OperationCanceledException) { return new(false, SaveFailure.Cancelled); }
        catch (Exception ex) { log(ex); return new(false, SaveFailure.Unreadable); }
        finally { busy.Remove(game.Key); Changed?.Invoke(this, game.Key); }
    }

    // ---------- Restoring into another store, or into the Xbox account in use ----------
    public const string Converted = "converted"; // a backup made only to be restored right away; deleted after

    // Where this game's backups can go. Empty = only the usual restore into its own folder. An Xbox game always restores
    // through a conversion (into the account that plays now); a game in CrossSaves can also go to the other store.
    public IReadOnlyList<SaveTarget> Targets(GameEntry game)
    {
        var cross = CrossSaves.Find(game);
        var list = new List<SaveTarget>();
        if (game.Store == GameStores.Xbox || cross is not null)
        {
            var id = cross?.XboxId ?? game.Id;
            var key = GameStores.Xbox + ":" + id;
            list.Add(XboxSaveFolders.Find(Discovery.Folders.Get("LOCALAPPDATA"), id) is { } wgs ? new(GameStores.Xbox, key, wgs) : new(GameStores.Xbox, key, null, Reason: "SpTargetNoXbox"));
        }
        if (cross is not null)
        {
            var key = CrossSaves.SteamKey(cross);
            var root = Discovery.Folders.Get("LOCALAPPDATA") is { Length: > 0 } local ? cross.SteamTemplate.Replace("{LOCALAPPDATA}", local.TrimEnd('\\')) : null;
            var user = root is null ? null : CrossSaves.SteamTarget(root, Discovery.Folders.SteamPath());
            list.Add(user is not null ? new(GameStores.Steam, key, root, user) : new(GameStores.Steam, key, null, Reason: "SpTargetNoSteam"));
        }
        return list;
    }
    // The usual restore (with its Steam id check) is enough only for a game's own Steam/other folder.
    public static bool NeedsConversion(GameEntry game, SaveTarget target) => target.Store == GameStores.Xbox || target.Store != game.Store;

    // Converts a backup for `target` and checks it, without touching the game's folder. Null when there is nothing to put
    // there (no save Lotus knows how to convert, or the backup no longer checks out).
    public async Task<CrossPlan?> PlanCrossAsync(GameEntry game, string snapshotId, SaveTarget target, CancellationToken token = default)
    {
        if (target.Root is not { } destination || !Vault.Verify(game.Key, snapshotId) || Vault.FilesOf(game.Key, snapshotId) is not { } files) return null;
        var cross = CrossSaves.Find(game);
        var staging = Path.Combine(Vault.Root, "_convert", Guid.NewGuid().ToString("N"));
        try
        {
            IReadOnlyList<SaveSlot> slots = game.Store == GameStores.Xbox ? XboxSaveWriter.ReadSlots(files)
                : cross is not null ? CrossSaves.SteamSlots(cross, files) : [];
            string? baseIndex = null;
            List<string> names;
            if (target.Store == GameStores.Xbox)
            {
                if (slots.Count == 0) return null;
                XboxSaveWriter.Write(slots, destination, staging, DateTime.UtcNow);
                baseIndex = XboxSaveWriter.IndexHash(destination);
                names = [.. slots.Select(s => s.Name)];
            }
            else
            {
                if (cross is null || target.UserId is not { } user) return null;
                var steam = CrossSaves.ToSteam(cross, slots, user);
                if (steam.Count == 0) return null;
                foreach (var (rel, source) in steam)
                {
                    var to = SaveVault.Inside(staging, rel) ?? throw new InvalidDataException("unsafe");
                    Directory.CreateDirectory(Path.GetDirectoryName(to)!);
                    File.Copy(source, to);
                }
                names = [.. steam.Select(s => s.Rel)];
            }
            if (!Vault.RestoreInterrupted(target.Key)) // an unfinished restore still needs its converted copy
                foreach (var old in Vault.List(target.Key).Where(m => m.Origin == Converted)) Vault.Delete(target.Key, old.Id);
            var made = await Vault.CreateAsync(target.Key, game.Name, staging, Converted, 1, token);
            if (made.Manifest is not { IsValid: true } m || !Vault.Verify(target.Key, m.Id)) return null;
            return Vault.Plan(target.Key, m.Id, destination) is { } plan ? new(target, m.Id, plan, names, baseIndex) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException) { log(ex); return null; }
        finally { try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { } }
    }

    // The player did not go ahead: the converted copy goes (never a real backup that happened to have the same files).
    public void DiscardCross(CrossPlan plan)
    {
        if (plan.Plan.Snapshot.Origin == Converted && !Vault.RestoreInterrupted(plan.Target.Key)) Vault.Delete(plan.Target.Key, plan.ConvertedId);
    }

    public async Task<RestoreResult> RestoreCrossAsync(GameEntry game, CrossPlan plan, Func<bool> gameRunning, CancellationToken token = default)
    {
        var target = plan.Target;
        if (target.Root is not { } destination) return new(false, SaveFailure.SourceMissing);
        if (!busy.Add(target.Key)) return new(false, SaveFailure.Cancelled, null, "busy");
        try
        {
            // The game saved after the files were made for it: stop, nothing written (the player tries again).
            if (plan.BaseIndex is { } before && XboxSaveWriter.IndexHash(destination) != before) { DiscardCross(plan); return new(false, SaveFailure.Changing, null, "xbox saves changed"); }
            // The game in the other store learns where its saves are, so the copy made before this restore can be put back
            // from its own page (and protection can be turned on there).
            var s = Get(target.Key);
            if (s.Root.Length == 0)
                Put(target.Key, s with { Root = destination, Source = target.Store == GameStores.Xbox ? SaveDiscovery.Xbox : "cross", CloudSynced = true, GameName = game.Name, Cover = s.Cover ?? game.CoverPath ?? Get(game.Key).Cover });
            var result = await Vault.RestoreAsync(target.Key, game.Name, plan.ConvertedId, destination, gameRunning, keepSafety: 3, token);
            DiscardCross(plan);
            return result;
        }
        catch (OperationCanceledException) { DiscardCross(plan); return new(false, SaveFailure.Cancelled); }
        catch (Exception ex) { log(ex); return new(false, SaveFailure.Unreadable); }
        finally { busy.Remove(target.Key); Changed?.Invoke(this, target.Key); Changed?.Invoke(this, game.Key); }
    }

    public bool RecoverInterrupted(GameEntry game)
    {
        try { return Vault.RecoverInterrupted(game.Key); }
        catch (Exception ex) { log(ex); return false; }
        finally { Changed?.Invoke(this, game.Key); }
    }

    // Games with a restore Lotus could not finish (checked once at start).
    public IEnumerable<string> InterruptedGames() => data.Games.Keys.Where(Vault.RestoreInterrupted).ToList();

    // For "Preparar e Jogar": a short note only when something needs the player's attention.
    public string? Warning(GameEntry game, ITextCatalog text)
    {
        var s = Get(game.Key);
        if (Vault.RestoreInterrupted(game.Key)) return text["SpWarnInterrupted"];
        if (!s.Enabled) return null;
        if (!Directory.Exists(s.Root)) return text["SpWarnMissing"];
        return s.LastFailure is null ? null : text["SpWarnFailed"];
    }
}
