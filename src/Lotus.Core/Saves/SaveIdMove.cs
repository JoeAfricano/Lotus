using System.Globalization;

namespace Lotus.Core.Saves;

// Many games keep one save folder per player ("...\FFRS\Steam\7656119…\GameSaveData0.sav", "...\CD\save\1226666724\slot0").
// When that id changes (another account, PC formatted, the game's own login), a backup goes back to the old id's folder and
// the game still says "New game". This finds the folder the game is using now, so the player can choose to have the save there too.
//   Prefix  = where the id folder sits inside the save root ("" = directly under it), with a trailing slash
//   NewRoot = set when the save root itself is the id folder: the restore goes to its sibling instead
public sealed record SaveIdMove(string FromId, string ToId, string Prefix, string? NewRoot = null, bool Suggested = true)
{
    // "a/OLD/b.sav" → "a/NEW/b.sav"; null for files of anyone else.
    public string? Map(string rel) => NewRoot is null && rel.StartsWith(Prefix + FromId + "/", StringComparison.OrdinalIgnoreCase)
        ? Prefix + ToId + rel[(Prefix.Length + FromId.Length)..] : null;

    private const string CloudMarker = "steam_autocloud.vdf"; // written by Steam itself, says nothing about the game
    private static bool IsMarker(string rel) => rel.EndsWith(CloudMarker, StringComparison.OrdinalIgnoreCase);
    // SteamID64 of a person: 17 digits, always this beginning. Anything looser could match a save slot or a date.
    public static bool IsUserId(string name) => name.Length == 17 && name.StartsWith("7656119", StringComparison.Ordinal) && name.All(char.IsAsciiDigit);

    // A short account number: Steam's 32-bit account id or a publisher's own ("1226666724", "767624071"). On its own it could
    // be a world, a seed or a date, so it only counts against another folder of the same shape beside it, is never
    // pre-selected unless the folder in use is still empty, and plain dates are left out.
    public static bool IsShortId(string name) =>
        name.Length is >= 6 and <= 10 && name.All(char.IsAsciiDigit) && ulong.Parse(name, CultureInfo.InvariantCulture) <= uint.MaxValue && !LooksLikeDate(name);
    private static bool LooksLikeDate(string name) =>
        (name.Length == 8 && DateTime.TryParseExact(name, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d.Year is >= 1990 and <= 2100)
        || (name.Length == 6 && DateTime.TryParseExact(name, "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _));
    // Two folders of the same kind of id: both Steam ids, or both short numbers.
    public static bool SameKind(string a, string b) => IsUserId(a) ? IsUserId(b) : IsShortId(a) && IsShortId(b);

    // A folder made after a backup, beside the restored ones, that is another player's and not a new world: a Steam id, or a
    // short number when the backup's own player folder at that place is a short number too.
    public static bool IsPlayerFolder(string made, IEnumerable<string> restored)
    {
        var name = made[(made.LastIndexOf('/') + 1)..];
        if (IsUserId(name)) return true;
        if (!IsShortId(name)) return false;
        var prefix = made.Length > name.Length ? made[..(made.Length - name.Length)] : "";
        return restored.Any(r => r.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && r[prefix.Length..].Split('/') is [var first, _, ..] && IsShortId(first));
    }

    public static SaveIdMove? Find(SnapshotManifest snapshot, string root)
    {
        root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        var files = snapshot.Files.Where(f => !IsMarker(f.Path)).ToList();
        var rootName = Path.GetFileName(root);
        if (IsUserId(rootName) || IsShortId(rootName))
            return files.Count > 0 && Path.GetDirectoryName(root) is { } parent && InUse(parent, rootName) is { } now && now.Name != rootName
                ? new(rootName, now.Name, "", Path.Combine(parent, now.Name), Suggested: false) : null;

        // The player folders of the backup, the one with most data first.
        var owners = files.Select(f => (File: f, Owner: OwnerOf(f.Path))).Where(x => x.Owner is not null)
            .GroupBy(x => x.Owner!.Value, x => x.File).OrderByDescending(g => g.Sum(f => f.Size));
        foreach (var owner in owners)
        {
            var (prefix, id) = owner.Key;
            var folder = prefix.Length == 0 ? root : SaveVault.Inside(root, prefix.TrimEnd('/'));
            if (folder is null || InUse(folder, id) is not { } now || now.Name == id) continue;
            var there = files.Where(f => f.Path.StartsWith(prefix + now.Name + "/", StringComparison.OrdinalIgnoreCase))
                .Select(f => f.Path[(prefix.Length + now.Name.Length)..]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // The backup already has everything for the id in use: a normal restore is enough.
            if (owner.All(f => there.Contains(f.Path[(prefix.Length + id.Length)..]))) continue;
            // Both ids in the backup may be two people; a short number with saves in it may be another world: never pre-selected.
            return new(id, now.Name, prefix, Suggested: there.Count == 0 && (IsUserId(id) || now.Empty));
        }
        return null;
    }

    // The first player folder in the path (a folder, never the file's own name).
    private static (string Prefix, string Id)? OwnerOf(string rel)
    {
        var parts = rel.Split('/');
        for (var i = 0; i < parts.Length - 1; i++)
            if (IsUserId(parts[i]) || IsShortId(parts[i])) return (string.Concat(parts.Take(i).Select(p => p + "/")), parts[i]);
        return null;
    }

    // The player folder, of the same kind as `id`, with the most recent file. A folder the game just made for a new id is
    // still empty: its creation time counts. One holding only Steam's marker is not the game's. Nothing, or a tie: unknown.
    private static (string Name, bool Empty)? InUse(string folder, string id)
    {
        try
        {
            if (!Directory.Exists(folder)) return null;
            var list = new List<(string Name, DateTime Last, bool Empty)>();
            foreach (var d in new DirectoryInfo(folder).EnumerateDirectories())
            {
                if (!SameKind(id, d.Name) || SaveVault.IsLink(d)) continue;
                var all = SaveVault.Scan(d.FullName).Files;
                var mine = all.Where(f => !IsMarker(f.Rel)).ToList();
                if (mine.Count > 0) list.Add((d.Name, mine.Max(f => f.File.LastWriteTimeUtc), false));
                else if (all.Count == 0) list.Add((d.Name, d.CreationTimeUtc, true));
            }
            var top = list.OrderByDescending(x => x.Last).Take(2).ToList();
            return top.Count == 0 || (top.Count == 2 && top[0].Last == top[1].Last) ? null : (top[0].Name, top[0].Empty);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
