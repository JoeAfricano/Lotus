using Lotus.Core.Games;

namespace Lotus.Core.Saves;

// Games whose PC versions on Steam and on the Xbox app write the same save files, only stored differently:
//   Steam: <SteamTemplate>\<SteamID64>\<save name><Suffix>         ("…\SaveGames\7656119…\HL-00-00.sav")
//   Xbox:  one container per save, named like the Steam file without the suffix, holding one file named XboxFile
// Only games checked file by file are listed: a save from one store is put in the other only when both formats are known.
//   Saves = the names that are progress (prefixes); settings and other files of each store stay where they are
public sealed record CrossSave(string Name, string SteamId, string XboxId, string SteamTemplate, string Suffix, string XboxFile, IReadOnlyList<string> Saves)
{
    public bool IsSave(string name) => Saves.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));
}

public static class CrossSaves
{
    public static readonly IReadOnlyList<CrossSave> Games =
    [
        // Checked on 29/12/2026: the Xbox containers (HL-00-00…, SaveGameList) hold one "Data" file each, the same Unreal
        // save (GVAS) the Steam version keeps as HL-00-00.sav, SaveGameList.sav… in its SteamID64 folder. SaveGameList says
        // which saves the menu shows, so it goes with them; the options (SavedUserOptions) and WBASDK stay with each store.
        new("Hogwarts Legacy", "990080", "WarnerBros.Interactive.PHX", @"{LOCALAPPDATA}\Hogwarts Legacy\Saved\SaveGames", ".sav", "Data", ["HL-", "SaveGameList"]),
    ];

    public static CrossSave? Find(GameEntry game) => game.Store switch
    {
        GameStores.Steam => Games.FirstOrDefault(g => g.SteamId == game.Id),
        GameStores.Xbox => Games.FirstOrDefault(g => string.Equals(g.XboxId, game.Id, StringComparison.OrdinalIgnoreCase)),
        _ => null,
    };
    public static string SteamKey(CrossSave g) => GameStores.Steam + ":" + g.SteamId;
    public static string XboxKey(CrossSave g) => GameStores.Xbox + ":" + g.XboxId;

    // The saves in a Steam backup: the files of the player folder with the most recent save (any Steam id), or the files
    // right in the folder when the backup is of one player's folder.
    public static IReadOnlyList<SaveSlot> SteamSlots(CrossSave game, string folder)
    {
        if (!Directory.Exists(folder)) return [];
        var scan = SaveVault.Scan(folder).Files.Where(f => f.Rel.EndsWith(game.Suffix, StringComparison.OrdinalIgnoreCase)).ToList();
        var groups = scan.GroupBy(f => f.Rel.Contains('/') ? f.Rel[..f.Rel.IndexOf('/')] : "")
            .Where(g => g.Key.Length == 0 || SaveIdMove.IsUserId(g.Key))
            .Select(g => g.Where(f => f.Rel.Count(c => c == '/') == (g.Key.Length == 0 ? 0 : 1)).ToList()) // no sub-folders
            .Where(g => g.Count > 0)
            .OrderByDescending(g => g.Max(f => f.File.LastWriteTimeUtc)).FirstOrDefault();
        return groups is null ? [] : [.. groups.Select(f => new SaveSlot(Path.GetFileName(f.Rel)[..^game.Suffix.Length], [(game.XboxFile, f.File.FullName)])).Where(s => game.IsSave(s.Name))];
    }

    // Xbox saves → Steam files, for one Steam id. A save made of more than one file has no Steam twin and is left out.
    public static IReadOnlyList<(string Rel, string Source)> ToSteam(CrossSave game, IReadOnlyList<SaveSlot> slots, string steamId) =>
        [.. slots.Where(s => s.Files.Count == 1 && game.IsSave(s.Name) && SaveVault.IsSafeRelative(s.Name + game.Suffix))
            .Select(s => (steamId + "/" + s.Name + game.Suffix, s.Files[0].Path))];

    // The Steam id whose folder the game uses now: the player folder with the newest file; with none yet, the account that
    // signed in to Steam last on this PC. Null when neither is known (the player opens the game on Steam once).
    public static string? SteamTarget(string root, string? steamPath)
    {
        try
        {
            if (Directory.Exists(root))
            {
                var best = new DirectoryInfo(root).EnumerateDirectories().Where(d => SaveIdMove.IsUserId(d.Name) && !SaveVault.IsLink(d))
                    .Select(d => (d.Name, Last: SaveVault.Scan(d.FullName).Files.Select(f => f.File.LastWriteTimeUtc).DefaultIfEmpty(d.CreationTimeUtc).Max()))
                    .OrderByDescending(x => x.Last).FirstOrDefault();
                if (best.Name is not null) return best.Name;
            }
            var users = steamPath is null ? null : Path.Combine(steamPath, "config", "loginusers.vdf");
            return users is not null && File.Exists(users) ? MostRecentUser(File.ReadAllLines(users)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }

    // loginusers.vdf: "users" { "7656119…" { … "MostRecent" "1" } … }. The one marked most recent, or the only one.
    public static string? MostRecentUser(IEnumerable<string> lines)
    {
        var users = new List<(string Id, bool Recent)>();
        string? current = null; var depth = 0;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line == "{") { depth++; continue; }
            if (line == "}") { depth--; if (depth <= 1) current = null; continue; }
            var parts = line.Split('"', StringSplitOptions.RemoveEmptyEntries).Where(p => p.Trim().Length > 0).ToArray();
            if (depth == 1 && parts.Length == 1 && SaveIdMove.IsUserId(parts[0])) { current = parts[0]; users.Add((current, false)); }
            else if (depth == 2 && current is not null && parts.Length == 2 && parts[0].Equals("MostRecent", StringComparison.OrdinalIgnoreCase) && parts[1] == "1")
                users[^1] = (current, true);
        }
        return users.FirstOrDefault(u => u.Recent).Id ?? (users.Count == 1 ? users[0].Id : null);
    }
}

// Where a backup can go back to: the game's own store and, for a game in CrossSaves, the other one.
//   Root   = the save folder the files go into (null when it cannot be found: Reason says why)
//   UserId = the Steam id folder used inside Root (Steam only)
public sealed record SaveTarget(string Store, string Key, string? Root, string? UserId = null, string? Reason = null)
{
    public bool Available => Root is not null;
}

// A restore into another place than the backup's own folder, ready to be confirmed: the converted files are already a
// verified backup (of the target game) and Plan lists what changes. BaseIndex = containers.index the Xbox files were made
// for; if the game saved since, the restore stops instead of writing over it.
public sealed record CrossPlan(SaveTarget Target, string ConvertedId, RestorePlan Plan, IReadOnlyList<string> Saves, string? BaseIndex);
