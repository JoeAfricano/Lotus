namespace Lotus.Core.Saves;

// Many games keep one save folder per Steam user ("...\FFRS\Steam\7656119…\GameSaveData0.sav"). When that id changes
// (another account, PC formatted), a backup goes back to the old id's folder and the game still says "New game".
// This finds the folder the game is using now, so the player can choose to have the save there too.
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

    public static SaveIdMove? Find(SnapshotManifest snapshot, string root)
    {
        root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        var files = snapshot.Files.Where(f => !IsMarker(f.Path)).ToList();
        var rootName = Path.GetFileName(root);
        if (IsUserId(rootName))
            return files.Count > 0 && Path.GetDirectoryName(root) is { } parent && InUse(parent) is { } now && now != rootName
                ? new(rootName, now, "", Path.Combine(parent, now), Suggested: false) : null;

        // The player folders of the backup, the one with most data first.
        var owners = files.Select(f => (File: f, Owner: OwnerOf(f.Path))).Where(x => x.Owner is not null)
            .GroupBy(x => x.Owner!.Value, x => x.File).OrderByDescending(g => g.Sum(f => f.Size));
        foreach (var owner in owners)
        {
            var (prefix, id) = owner.Key;
            var folder = prefix.Length == 0 ? root : SaveVault.Inside(root, prefix.TrimEnd('/'));
            if (folder is null || InUse(folder) is not { } now || now == id) continue;
            var there = files.Where(f => f.Path.StartsWith(prefix + now + "/", StringComparison.OrdinalIgnoreCase))
                .Select(f => f.Path[(prefix.Length + now.Length)..]).ToHashSet(StringComparer.OrdinalIgnoreCase);
            // The backup already has everything for the id in use: a normal restore is enough.
            if (owner.All(f => there.Contains(f.Path[(prefix.Length + id.Length)..]))) continue;
            return new(id, now, prefix, Suggested: there.Count == 0); // both ids in the backup may be two people: never pre-selected
        }
        return null;
    }

    private static (string Prefix, string Id)? OwnerOf(string rel)
    {
        var parts = rel.Split('/');
        for (var i = 0; i < parts.Length - 1; i++)
            if (IsUserId(parts[i])) return (string.Concat(parts.Take(i).Select(p => p + "/")), parts[i]);
        return null;
    }

    // The player folder with the most recent file. Nothing there, or a tie: unknown, so nothing is offered.
    private static string? InUse(string folder)
    {
        try
        {
            if (!Directory.Exists(folder)) return null;
            var list = new DirectoryInfo(folder).EnumerateDirectories().Where(d => IsUserId(d.Name) && !SaveVault.IsLink(d))
                .Select(d => (d.Name, Last: SaveVault.Scan(d.FullName).Files.Where(f => !IsMarker(f.Rel)).Select(f => f.File.LastWriteTimeUtc).DefaultIfEmpty(DateTime.MinValue).Max()))
                .Where(x => x.Last > DateTime.MinValue).OrderByDescending(x => x.Last).Take(2).ToList();
            return list.Count == 0 || (list.Count == 2 && list[0].Last == list[1].Last) ? null : list[0].Name;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
