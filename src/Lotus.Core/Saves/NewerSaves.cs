namespace Lotus.Core.Saves;

// Saves made after a backup that stay in the folder when it is restored: the game may open one of them ("Continue" takes
// the most recent) instead of the restored progress. Only files next to the restored ones, or in a new folder next to the
// restored save folders, count; the game's own backups, settings and other people's folders never do.
//   NewFolders = some are in folders the backup does not have: they may be another world or character
public sealed record NewerSaves(IReadOnlyList<string> Files, bool NewFolders)
{
    public static readonly NewerSaves None = new([], false);
    private static readonly string[] NotSaves = [".ini", ".cfg", ".vdf", ".log", ".txt", ".dmp", ".tmp"];

    public static NewerSaves Find(IReadOnlyCollection<string> restored, IEnumerable<(string Rel, FileInfo File)> extras, DateTimeOffset backup)
    {
        var saveDirs = restored.Select(Parent).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var besides = saveDirs.Where(d => d.Length > 0).Select(Parent).ToHashSet(StringComparer.OrdinalIgnoreCase); // where the save folders are
        var known = saveDirs.SelectMany(Up).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var files = new List<string>(); var folders = false;
        foreach (var (rel, file) in extras)
        {
            var dir = Parent(rel);
            if (file.LastWriteTimeUtc <= backup.UtcDateTime || NotSaves.Contains(Path.GetExtension(rel), StringComparer.OrdinalIgnoreCase)) continue;
            if (saveDirs.Contains(dir)) { files.Add(rel); continue; }
            if (Up(dir).LastOrDefault(d => !known.Contains(d)) is not { } made || !besides.Contains(Parent(made))) continue;
            if (dir.Split('/').Any(p => p.Contains("backup", StringComparison.OrdinalIgnoreCase)) || SaveIdMove.IsPlayerFolder(made, restored)) continue;
            files.Add(rel); folders = true;
        }
        return files.Count == 0 ? None : new(files, folders);
    }

    public static string Parent(string rel) => rel.LastIndexOf('/') is >= 0 and var i ? rel[..i] : "";
    // "a/b/c" → "a/b/c", "a/b", "a"
    public static IEnumerable<string> Up(string dir) { for (; dir.Length > 0; dir = Parent(dir)) yield return dir; }
}
